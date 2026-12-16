using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ПЕРЕНОС ВОЛЧЬИХ КЛИПОВ ЧЕРЕЗ ДЕЛЬТУ МИРОВОГО ПОВОРОТА.
///
/// Прошлая версия копировала localRotation как есть — тело разлеталось,
/// потому что rest-ориентации костей у GLB-рига и мастера разные.
///
/// Здесь для каждого кадра каждой кости:
///     delta  = srcWorld * inverse(srcRestWorld)
///     tgtWorld = delta * tgtRestWorld
/// Обход строго корень -> кончик, иначе родитель считается по старой позе.
/// </summary>
public static class WolfRetarget
{
    const string Glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string ModelFbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string OutDir = "Assets/Roxy/Animations/WolfMaster";
    const int FPS = 30;

    class Link
    {
        public Transform src, tgt;
        public Quaternion srcRest, tgtRest;
        public int depth;
        public Link child;
        public Vector3 childOffset;
    }

    [MenuItem("Roxy/Перенести волчьи через дельту")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);

        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Glb);
        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        if (glbPrefab == null || fbxPrefab == null) { Debug.LogError("[WR] нет префабов"); return; }

        var src = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
        var tgt = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
        src.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        tgt.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        foreach (var a in src.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.enabled = false; }
        foreach (var a in tgt.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }
        Physics.SyncTransforms();

        // порт доп. костей в мастер
        var glbMap = Index(src);
        var fbxMap = Index(tgt);
        PortExtras(tgt, src, fbxMap, glbMap);
        fbxMap = Index(tgt);
        Physics.SyncTransforms();

        // ВЫРАВНИВАНИЕ ДЛИНЫ ХВОСТА под пропорции GLB.
        // Кости Tail 1..5 из FBX короче оригинала (0.129 против 0.200),
        // из-за чего кончик ломается и изгиб не совпадает.
        // пары GLB -> мастер
        var glbToFbx = new Dictionary<string, string>();
        foreach (var kv in RoxyBoneMap.FbxToGlb)
            if (!glbToFbx.ContainsKey(kv.Value)) glbToFbx[kv.Value] = kv.Key;

        var links = new List<Link>();
        foreach (var kv in glbMap)
        {
            Transform t = null;
            if (glbToFbx.TryGetValue(kv.Key, out var fbxName) && fbxMap.TryGetValue(fbxName, out var ft)) t = ft;
            else if (fbxMap.TryGetValue(kv.Key, out var ft2)) t = ft2;
            if (t == null) continue;

            links.Add(new Link
            {
                src = kv.Value,
                tgt = t,
                srcRest = kv.Value.rotation,
                tgtRest = t.rotation,
                depth = Depth(t)
            });
        }

        // одна связь на цель
        var used = new HashSet<Transform>();
        links = links.Where(l => used.Add(l.tgt)).OrderBy(l => l.depth).ToList();

        // Tail 5_end НЕ анимируем: он остаётся дочерним к TailEND с нулевым
        // локальным поворотом и жёстко продолжает цепочку.
        links = links.Where(l => l.tgt == null || l.tgt.name != "Tail 5_end").ToList();
        // ПЕРЕВЕС КОНЧИКА: в мастере Tail 5_end висит под Tail 5,
        // а в GLB конец хвоста идёт под TailEND. Без этого кончик смотрит вперёд.
        {
            var tailEndT = fbxMap.TryGetValue("TailEND_jnt_085_128", out var te) ? te : null;
            var tail5EndT = fbxMap.TryGetValue("Tail 5_end", out var t5) ? t5 : null;
            if (tailEndT != null && tail5EndT != null && tail5EndT.parent != tailEndT)
            {
                Vector3 wp = tail5EndT.position;
                tail5EndT.SetParent(tailEndT, true);
                tail5EndT.position = wp;
                // обнуляем локальный поворот: кончик должен продолжать
                // цепочку ровно, а не смотреть вперёд
                tail5EndT.localRotation = Quaternion.identity;
                Physics.SyncTransforms();
                Debug.Log("[WR] Tail 5_end перевешен под TailEND");
            }
            else Debug.Log("[WR] Tail 5_end уже под нужным родителем или костей нет");
        }
        // КОНЧИК ХВОСТА: Tail 5_end в мастере не имеет пары автоматически,
        // хотя в GLB ему соответствует TailEND_jnt_end. Включаем принудительно.
        var gTip = glbMap.FirstOrDefault(x => x.Key.StartsWith("TailEND_jnt_end")).Value;
        var fTip = fbxMap.TryGetValue("Tail 5_end", out var t5e) ? t5e : null;
        Debug.Log($"[WR] кончик: master={(fTip != null ? "есть" : "НЕТ")} glb={(gTip != null)} inLinks={links.Any(l => l.tgt == fTip)}");
        if (gTip != null && fTip != null && !links.Any(l => l.tgt == fTip))
        {
            links.Add(new Link
            {
                src = gTip, tgt = fTip,
                srcRest = gTip.rotation, tgtRest = fTip.rotation,
                depth = Depth(fTip)
            });
            links = links.OrderBy(l => l.depth).ToList();
                Debug.Log("[WR] кончик добавлен принудительно");
            {
                // переносим Tail 5_end под TailEND, как в GLB
                var tailEnd = fbxMap.TryGetValue("TailEND_jnt_085_128", out var te) ? te : null;
                var tail5End = fbxMap.TryGetValue("Tail 5_end", out var t5) ? t5 : null;
                if (tailEnd != null && tail5End != null && tail5End.parent != tailEnd)
                {
                    Vector3 wp = tail5End.position;
                    tail5End.SetParent(tailEnd, true);
                    tail5End.position = wp;
                    Physics.SyncTransforms();
                    Debug.Log("[WR] Tail 5_end перевешен под TailEND");
                }
            }
        }
        foreach (var l in links)
            foreach (var m in links)
                if (m.tgt.parent == l.tgt) { l.child = m; l.childOffset = m.tgt.localPosition; break; }
        Debug.Log($"[WR] связей: {links.Count}");

        // клипы
        var clips = AssetDatabase.LoadAllAssetsAtPath(Glb)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview"))
            .Where(c => c.length > 0.02f)
            .ToList();
        Debug.Log($"[WR] клипов: {clips.Count}");

        int made = 0;
        foreach (var clip in clips)
        {
            var baked = BakeOne(clip, src, tgt, links);
            if (baked == null) continue;

            string outPath = Path.Combine(OutDir, Sanitize(baked.name) + ".anim").Replace('\\', '/');
            AssetDatabase.DeleteAsset(outPath);
            AssetDatabase.CreateAsset(baked, outPath);
            made++;
        }

        Object.DestroyImmediate(src);
        Object.DestroyImmediate(tgt);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[WR] готово клипов: {made}");
    }

    static AnimationClip BakeOne(AnimationClip clip, GameObject srcGo,
                                 GameObject tgtGo, List<Link> links)
    {
        int frames = Mathf.Clamp(Mathf.CeilToInt(clip.length * FPS), 2, 1200);
        var result = new AnimationClip { name = "W_" + Short(clip.name), frameRate = FPS };

        bool isIdle = clip.name.ToLowerInvariant().Contains("idle");
        var acc = links.ToDictionary(l => l.tgt, l => new List<Quaternion>());

        for (int f = 0; f < frames; f++)
        {
            float t = clip.length * f / (frames - 1f);
            clip.SampleAnimation(srcGo, t);
            Physics.SyncTransforms();

            foreach (var l in links)          // уже отсортированы по глубине
            {                Quaternion delta = l.src.rotation * Quaternion.Inverse(l.srcRest);
                l.tgt.rotation = delta * l.tgtRest;

                if ((l.tgt.name.StartsWith("Tail ") || l.tgt.name.StartsWith("TailF_jnt")) && l.child != null)
                {
                    // желаемое направление — из источника
                    Vector3 want = l.child.src.position - l.src.position;
                    // текущее — через ЛОКАЛЬНОЕ смещение дочерней кости,
                    // а не через её мировую позицию (она ещё не пересчитана)
                    Vector3 have = l.tgt.rotation * l.childOffset;

                    if (want.sqrMagnitude > 1e-8f && have.sqrMagnitude > 1e-8f)
                        l.tgt.rotation = Quaternion.FromToRotation(have.normalized, want.normalized) * l.tgt.rotation;
                }
                acc[l.tgt].Add(l.tgt.localRotation);
            }
            Physics.SyncTransforms();
        }

        foreach (var kv in acc)
        {
            if (kv.Value.Count < 2) continue;
            string path = AnimationUtility.CalculateTransformPath(kv.Key, tgtGo.transform);

            var cx = new AnimationCurve(); var cy = new AnimationCurve();
            var cz = new AnimationCurve(); var cw = new AnimationCurve();
            for (int f = 0; f < kv.Value.Count; f++)
            {
                float tt = f / (float)FPS;
                var q = kv.Value[f];
                cx.AddKey(tt, q.x); cy.AddKey(tt, q.y);
                cz.AddKey(tt, q.z); cw.AddKey(tt, q.w);
            }
            Smooth(cx); Smooth(cy); Smooth(cz); Smooth(cw);
            result.SetCurve(path, typeof(Transform), "localRotation.x", cx);
            result.SetCurve(path, typeof(Transform), "localRotation.y", cy);
            result.SetCurve(path, typeof(Transform), "localRotation.z", cz);
            result.SetCurve(path, typeof(Transform), "localRotation.w", cw);
        }

        result.EnsureQuaternionContinuity();

        string n = result.name.ToLowerInvariant();
        bool loop = n.Contains("idle") || n.Contains("walk") || n.Contains("run") || n.Contains("loop");
        if (n.Contains("jump") || n.Contains("land")) loop = false;
        result.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
        return result;
    }

    /// <summary>Растягивает цепочку хвоста мастера до длин GLB.</summary>
    static void ScaleTail(GameObject tgt, GameObject src,
                          Dictionary<string, Transform> fbxMap,
                          Dictionary<string, Transform> glbMap)
    {
        float hF = H(tgt), hG = H(src);
        float k = (hF > 0.01f && hG > 0.01f) ? hF / hG : 1f;

        var fbxChain = new[] { "Tail 1", "Tail 2", "Tail 3", "Tail 4", "Tail 5" };
        var glbChain = new[] { "TailBase_jnt", "TailB_jnt", "TailC_jnt", "TailD_jnt", "TailE_jnt" };

        for (int i = 0; i < fbxChain.Length - 1; i++)
        {
            var fa = fbxMap.TryGetValue(fbxChain[i], out var f1) ? f1 : null;
            var fb = fbxMap.TryGetValue(fbxChain[i + 1], out var f2) ? f2 : null;
            var ga = glbMap.FirstOrDefault(x => x.Key.StartsWith(glbChain[i])).Value;
            var gb = glbMap.FirstOrDefault(x => x.Key.StartsWith(glbChain[i + 1])).Value;
            if (fa == null || fb == null || ga == null || gb == null) continue;

            float need = Vector3.Distance(ga.position, gb.position) * k;
            Vector3 dir = (fb.position - fa.position).normalized;
            if (dir.sqrMagnitude < 1e-6f) continue;

            fb.position = fa.position + dir * need;
            Physics.SyncTransforms();
        }
        Debug.Log($"[WR] хвост выровнен по длинам GLB (k={k:F3})");
    }
    static void PortExtras(GameObject fbx, GameObject glb,
                           Dictionary<string, Transform> fbxMap,
                           Dictionary<string, Transform> glbMap)
    {
        float hF = H(fbx), hG = H(glb);
        float scale = (hF > 0.01f && hG > 0.01f) ? hF / hG : 1f;

        var fbxToGlb = new Dictionary<Transform, Transform>();
        foreach (var kv in RoxyBoneMap.FbxToGlb)
            if (fbxMap.TryGetValue(kv.Key, out var f) && glbMap.TryGetValue(kv.Value, out var g))
                fbxToGlb[f] = g;
        var glbToFbx = new Dictionary<Transform, Transform>();
        foreach (var kv in fbxToGlb)
            if (!glbToFbx.ContainsKey(kv.Value)) glbToFbx[kv.Value] = kv.Key;

        var created = new Dictionary<string, Transform>();


        foreach (var kv in RoxyBoneMap.GlbExtraBones)
        {
            if (!glbMap.TryGetValue(kv.Key, out var g)) continue;
            Transform aG = g.parent, aF = null;
            while (aG != null)
            {
                if (created.TryGetValue(aG.name, out var cr)) { aF = cr; break; }
                if (glbToFbx.TryGetValue(aG, out var found)) { aF = found; break; }
                aG = aG.parent;
            }
            if (aF == null) continue;
            Vector3 off = (g.position - aG.position) * scale;
            var bone = new GameObject(kv.Key);
            bone.transform.SetParent(aF, false);
            bone.transform.position = aF.position + off;
            bone.transform.rotation = aF.rotation;
            created[kv.Key] = bone.transform;
        }
        Physics.SyncTransforms();
    }

    static int Depth(Transform t)
    {
        int d = 0;
        while (t.parent != null) { t = t.parent; d++; }
        return d;
    }

    static float H(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 0f;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b.size.y;
    }

    static string Short(string s)
    {
        var p = s.Split('|');
        return p[p.Length - 1].Replace("_RIG_Glamrock_Roxy", "");
    }

    static string Sanitize(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_').Replace('|', '_');
    }

    static Dictionary<string, Transform> Index(GameObject g)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in g.GetComponentsInChildren<Transform>())
            if (t != g.transform && !d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }

    static void Smooth(AnimationCurve c)
    {
        for (int i = 0; i < c.keys.Length; i++) c.SmoothTangents(i, 0f);
    }
}
