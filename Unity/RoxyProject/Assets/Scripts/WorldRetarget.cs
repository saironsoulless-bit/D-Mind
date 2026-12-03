using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Ретаргет волчьих анимаций GLB -> FBX с ПРИЦЕЛИВАНИЕМ по мировым направлениям.
///
/// Обычный перенос поворотов (delta от rest) не гарантирует, что конечность
/// будет смотреть туда же, куда у источника: rest-позы скелетов разные,
/// из-за чего возникает систематическая ошибка (у Roxy ~9.4° в плечах,
/// которая накапливается вниз по цепочке и ломает руки).
///
/// Здесь два шага:
///   1. базовый перенос: R = Δworld · R_rest   (даёт правильный «скрут»)
///   2. ПРИЦЕЛИВАНИЕ: доворачиваем кость так, чтобы её дочерний сегмент
///      смотрел ровно туда же, куда соответствующий сегмент источника
///      (в мировых координатах).
///
/// Обработка идёт от корня к листьям, поэтому к моменту прицеливания
/// родитель уже стоит правильно.
/// </summary>
public class WorldRetarget : MonoBehaviour
{
    [Header("Мастер (FBX)")]
    public GameObject masterRig;

    [Header("Источник (GLB)")]
    public GameObject sourceRig;

    [Header("Настройки")]
    public bool active = true;
    public bool transferRootTranslation = true;
    public float rootVerticalLimit = 0.6f;
    public float rootHorizontalLimit = 0.3f;
    [Tooltip("Включить прицеливание сегментов (устраняет систематическую ошибку)")]
    public bool aimSegments = true;

    [Header("Диагностика")]
    public int pairCount;
    public float lastErrorDeg;
    public float lastRmsPercent;
    public float sourceMotionDeg;
    public float lastAimErrorDeg;

    class Link
    {
        public Transform src, tgt;
        public Quaternion srcRestWorld, tgtRestWorld;
        public Vector3 srcRestPos, tgtRestPos;
        public int depth;
        public Transform srcChild, tgtChild;  // для прицеливания
    }

    readonly List<Link> links = new List<Link>();
    readonly List<Link> ordered = new List<Link>();
    readonly List<Link> probes = new List<Link>();

    Quaternion tgtRootRotRest;
    Vector3 tgtRootPosRest;
    float srcHeight = 1f, tgtHeight = 1f;
    bool ready;

    public bool IsReady => ready;

    public void Build(float sourceHeight, float targetHeight)
    {
        links.Clear(); ordered.Clear(); probes.Clear();
        srcHeight = Mathf.Max(0.001f, sourceHeight);
        tgtHeight = Mathf.Max(0.001f, targetHeight);
        ready = false;

        if (masterRig == null || sourceRig == null)
        {
            Debug.LogError("[WorldRetarget] нужны masterRig и sourceRig");
            return;
        }

        var src = Index(sourceRig);
        var mst = Index(masterRig);

        tgtRootRotRest = masterRig.transform.rotation;
        tgtRootPosRest = masterRig.transform.position;

        // создаём связи
        foreach (var kv in RoxyBoneMap.FbxToGlb)
        {
            if (!mst.TryGetValue(kv.Key, out var tgt)) continue;
            if (!src.TryGetValue(kv.Value, out var srcT)) continue;

            links.Add(new Link
            {
                src = srcT, tgt = tgt,
                srcRestWorld = srcT.rotation,
                tgtRestWorld = tgt.rotation,
                srcRestPos = srcT.position,
                tgtRestPos = tgt.position,
                depth = Depth(srcT),
            });
        }

        // связываем сегменты: для каждой кости ищем её mapped-ребёнка
        var byName = new Dictionary<string, Link>();
        foreach (var l in links) byName[l.tgt.name] = l;

        foreach (var l in links)
        {
            // ближайший дочерний элемент в иерархии FBX, у которого есть пара
            Transform child = FindMappedChild(l.tgt, mst, byName);
            if (child == null) continue;

            var childLink = byName[child.name];
            l.tgtChild = childLink.tgt;
            l.srcChild = childLink.src;
        }

        ordered.AddRange(links.OrderBy(x => x.depth));
        probes.AddRange(links.Where(x => new[]
        {
            "Left Hand","Right Hand","Left Foot","Right Foot",
            "Head","Tail 5","Left Toe","Right Toe"
        }.Contains(x.tgt.name)));

        pairCount = links.Count;
        ready = true;
        Debug.Log($"[WorldRetarget] пар={pairCount} прицеливание={aimSegments} " +
                  $"пробников={probes.Count}");
    }

    static int Depth(Transform t)
    {
        int d = 0;
        while (t.parent != null) { t = t.parent; d++; }
        return d;
    }

    Transform FindMappedChild(Transform tgt, Dictionary<string, Transform> mst,
                              Dictionary<string, Link> byName)
    {
        foreach (var kv in RoxyBoneMap.FbxToGlb)
        {
            if (!mst.TryGetValue(kv.Key, out var t)) continue;
            if (t.parent != tgt) continue;
            return byName.ContainsKey(t.name) ? t : null;
        }
        return null;
    }

    static Dictionary<string, Transform> Index(GameObject root)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }

    public void Apply()
    {
        if (!ready || !active) return;

        int aimed = 0;
        float aimSum = 0f;

        foreach (var l in ordered)
        {
            if (l.src == null || l.tgt == null) continue;

            // шаг 1: базовый перенос мировой дельты
            Quaternion delta = l.src.rotation * Quaternion.Inverse(l.srcRestWorld);
            l.tgt.rotation = delta * l.tgtRestWorld;

            // шаг 2: прицеливание по мировому направлению сегмента
            if (aimSegments && l.srcChild != null && l.tgtChild != null)
            {
                Vector3 srcDir = l.srcChild.position - l.src.position;
                Vector3 tgtDir = l.tgtChild.position - l.tgt.position;

                if (srcDir.sqrMagnitude > 1e-8f && tgtDir.sqrMagnitude > 1e-8f)
                {
                    srcDir.Normalize(); tgtDir.Normalize();
                    Quaternion fix = Quaternion.FromToRotation(tgtDir, srcDir);
                    l.tgt.rotation = fix * l.tgt.rotation;

                    aimSum += Vector3.Angle(srcDir, tgtDir);
                    aimed++;
                }
            }
        }

        lastAimErrorDeg = aimed > 0 ? aimSum / aimed : 0f;

        if (transferRootTranslation)
        {
            var hips = links.Find(x => x.tgt.name == "Hips");
            if (hips != null)
            {
                Vector3 deltaW = hips.src.position - hips.srcRestPos;
                float s = tgtHeight / srcHeight;
                float dx = Mathf.Clamp(deltaW.x * s, -rootHorizontalLimit, rootHorizontalLimit);
                float dy = Mathf.Clamp(deltaW.y * s, -rootVerticalLimit, rootVerticalLimit);
                float dz = Mathf.Clamp(deltaW.z * s, -rootHorizontalLimit, rootHorizontalLimit);
                masterRig.transform.position = tgtRootPosRest + new Vector3(dx, dy, dz);
            }
        }
    }

    public void Measure(out float avgAngleDeg, out float rmsPercent)
    {
        avgAngleDeg = 0f; rmsPercent = 0f;
        if (!ready || !active) return;

        float sumAng = 0f; int n = 0; float maxMotion = 0f;

        foreach (var l in links)
        {
            if (l.src == null || l.tgt == null) continue;
            Quaternion dSrc = l.src.rotation * Quaternion.Inverse(l.srcRestWorld);
            Quaternion dTgt = l.tgt.rotation * Quaternion.Inverse(l.tgtRestWorld);
            sumAng += Quaternion.Angle(dSrc, dTgt); n++;
            maxMotion = Mathf.Max(maxMotion, Quaternion.Angle(Quaternion.identity, dSrc));
        }

        avgAngleDeg = n > 0 ? sumAng / n : 0f;
        sourceMotionDeg = maxMotion;

        if (probes.Count > 0)
        {
            var hips = links.Find(x => x.tgt.name == "Hips");
            Vector3 srcHips = hips?.src.position ?? Vector3.zero;
            Vector3 tgtHips = hips?.tgt.position ?? Vector3.zero;

            float sumSq = 0f; int m = 0;
            foreach (var p in probes)
            {
                if (p.src == null || p.tgt == null) continue;
                Vector3 vs = (p.src.position - srcHips) / srcHeight;
                Vector3 vt = (p.tgt.position - tgtHips) / tgtHeight;
                sumSq += (vs - vt).sqrMagnitude; m++;
            }
            rmsPercent = m > 0 ? Mathf.Sqrt(sumSq / m) * 100f : 0f;
        }

        lastErrorDeg = avgAngleDeg;
        lastRmsPercent = rmsPercent;
    }
}
