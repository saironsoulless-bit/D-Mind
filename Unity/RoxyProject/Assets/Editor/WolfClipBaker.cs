using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ПЕРЕНОС ВОЛЧЬИХ КЛИПОВ НА ЧЕЛОВЕЧЕСКИЙ FBX-СКЕЛЕТ.
///
/// Почему так:
///   • FBX (T-Pose.fbx) — Humanoid-совместимый скелет со стандартными осями
///     суставов. На него нативно ложатся Mixamo-анимации.
///   • Волчьи клипы живут на GLB-риге с нестандартными осями (Armature X=270°).
///     Их переносим на FBX, чтобы один скелет играл и людское, и волчье.
///
/// Метод (стандартный ретаргет):
///   для каждой пары костей берём мировую ДЕЛЬТУ поворота источника
///   относительно его rest и прикладываем к rest цели:
///       delta = src.world * inverse(src.rest)
///       tgt.world = delta * tgt.rest
///   Затем прицеливаемся по дочерней кости, чтобы направление конечности
///   совпало с источником (иначе руки/ноги «складываются»).
///
/// Результат — клипы W_*.anim на путях FBX-скелета.
/// </summary>
public static class WolfClipBaker
{
    const string MasterFbx = "Assets/Roxy/Model/T-Pose.fbx";            // цель
    const string SourceFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx"; // источник (волчьи клипы)
    const string OutDir = "Assets/Roxy/Animations/WolfBaked";
    const int FrameRate = 30;

    class Link
    {
        public Transform src, tgt;
        public Quaternion srcRest, tgtRest;
        public int depth;
        public Transform srcChild, tgtChild;
    }

    [MenuItem("Roxy/Запечь волчьи клипы на FBX")]
    public static void Bake()
    {
        AssetDatabase.Refresh();
        Directory.CreateDirectory(OutDir);

        var masterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MasterFbx);
        var sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SourceFbx);
        if (masterPrefab == null) { Debug.LogError($"[WolfBaker] нет {MasterFbx}"); return; }
        if (sourcePrefab == null) { Debug.LogError($"[WolfBaker] нет {SourceFbx}"); return; }

        var master = (GameObject)PrefabUtility.InstantiatePrefab(masterPrefab);
        var source = (GameObject)PrefabUtility.InstantiatePrefab(sourcePrefab);

        try
        {
            master.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            source.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // ---- КРИТИЧНО: порт 59 недостающих костей в FBX-скелет ----
            // Без этого в мастере нет jiggle-цепочек и доп. костей, за которые
            // цепляется прицеливание — конечности выворачиваются.
            // В рабочей 4-й стадии это делал BonePorter: 102 → 161 трансформ.
            var porterGo = new GameObject("Porter");
            var porter = porterGo.AddComponent<BonePorter>();
            porter.masterRig = master;
            porter.sourceRig = source;
            porter.Port();
            Debug.Log($"[WolfBaker] порт: перенесено={porter.portedCount}, " +
                      $"уже было={porter.skippedCount}, проблем={porter.missingParents.Count}");
            Debug.Log($"[WolfBaker] костей в мастере после порта: " +
                      $"{master.GetComponentsInChildren<Transform>().Length}");
            Object.DestroyImmediate(porterGo);

            var masterIndex = Index(master);
            var sourceIndex = Index(source);

            // ---- связи FBX-кость ↔ GLB-кость ----
            var links = new List<Link>();
            foreach (var kv in RoxyBoneMap.FbxToGlb)
            {
                // kv.Key = имя в FBX, kv.Value = имя в GLB
                if (!masterIndex.TryGetValue(kv.Key, out var t)) continue;
                if (!sourceIndex.TryGetValue(kv.Value, out var s)) continue;

                links.Add(new Link
                {
                    src = s, tgt = t,
                    srcRest = s.rotation,
                    tgtRest = t.rotation,
                    depth = Depth(t),
                });
            }

            // одна связь на кость цели
            var usedTargets = new HashSet<Transform>();
            links = links.Where(l => usedTargets.Add(l.tgt)).ToList();

            // дочерние пары для прицеливания
            foreach (var l in links)
                foreach (var cand in links)
                {
                    if (cand.tgt.parent != l.tgt) continue;
                    l.tgtChild = cand.tgt;
                    l.srcChild = cand.src;
                    break;
                }

            links = links.OrderBy(l => l.depth).ToList();
            Debug.Log($"[WolfBaker] связей={links.Count}, с прицеливанием={links.Count(l => l.tgtChild != null)}");

            // ---- клипы источника ----
            var clips = AssetDatabase.LoadAllAssetsAtPath(SourceFbx)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview"))
                .Where(c => c.length > 0.02f)
                .Where(c => !c.name.ToLowerInvariant().Contains("_add"))
                .OrderBy(c => c.name)
                .ToList();

            Debug.Log($"[WolfBaker] волчьих клипов: {clips.Count}");

            int done = 0;
            foreach (var clip in clips)
            {
                var baked = BakeOne(clip, master, source, links);
                if (baked == null) continue;

                string label = ShortName(clip.name);
                string path = Path.Combine(OutDir, "W_" + Clean(label) + ".anim");
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(baked, path);
                done++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[WolfBaker] готово клипов: {done}");
        }
        finally
        {
            Object.DestroyImmediate(master);
            Object.DestroyImmediate(source);
        }
    }

    // =====================================================================

    static AnimationClip BakeOne(AnimationClip clip, GameObject masterGo,
                                 GameObject sourceGo, List<Link> links)
    {
        int frames = Mathf.Clamp(Mathf.CeilToInt(clip.length * FrameRate), 2, 1200);

        string label = ShortName(clip.name);
        var result = new AnimationClip { name = "W_" + label, frameRate = FrameRate };
        if (ShouldLoop(label)) result.wrapMode = WrapMode.Loop;

        var curves = new Dictionary<Transform, List<(int f, Quaternion q)>>();
        foreach (var l in links) curves[l.tgt] = new List<(int, Quaternion)>();

        for (int f = 0; f < frames; f++)
        {
            float t = clip.length * f / (frames - 1f);
            clip.SampleAnimation(sourceGo, t);

            foreach (var l in links)
            {
                // мировая дельта поворота
                Quaternion delta = l.src.rotation * Quaternion.Inverse(l.srcRest);
                l.tgt.rotation = delta * l.tgtRest;

                // прицеливание по дочерней кости
                if (l.srcChild != null && l.tgtChild != null)
                {
                    Vector3 sd = l.srcChild.position - l.src.position;
                    Vector3 td = l.tgtChild.position - l.tgt.position;
                    if (sd.sqrMagnitude > 1e-8f && td.sqrMagnitude > 1e-8f)
                    {
                        sd.Normalize(); td.Normalize();
                        l.tgt.rotation = Quaternion.FromToRotation(td, sd) * l.tgt.rotation;
                    }
                }

                curves[l.tgt].Add((f, l.tgt.localRotation));
            }
        }

        foreach (var pair in curves)
        {
            var bone = pair.Key;
            var samples = pair.Value;
            if (bone == null || samples.Count == 0) continue;

            string path = AnimationUtility.CalculateTransformPath(bone, masterGo.transform);

            var cx = new AnimationCurve();
            var cy = new AnimationCurve();
            var cz = new AnimationCurve();
            var cw = new AnimationCurve();

            foreach (var (frame, q) in samples)
            {
                float time = frame / (float)FrameRate;
                cx.AddKey(time, q.x); cy.AddKey(time, q.y);
                cz.AddKey(time, q.z); cw.AddKey(time, q.w);
            }

            Smooth(cx); Smooth(cy); Smooth(cz); Smooth(cw);

            result.SetCurve(path, typeof(Transform), "localRotation.x", cx);
            result.SetCurve(path, typeof(Transform), "localRotation.y", cy);
            result.SetCurve(path, typeof(Transform), "localRotation.z", cz);
            result.SetCurve(path, typeof(Transform), "localRotation.w", cw);
        }

        result.EnsureQuaternionContinuity();
        return result;
    }

    // =====================================================================

    static bool ShouldLoop(string label)
    {
        string n = label.ToLowerInvariant();
        if (n.Contains("jump") && !n.Contains("loop")) return false;
        if (n.Contains("land")) return false;
        return n.Contains("idle") || n.Contains("walk") || n.Contains("run")
            || n.Contains("loop");
    }

    static string ShortName(string full)
    {
        var parts = full.Split('|');
        string s = parts[parts.Length - 1];
        s = s.Replace("_RIG_Glamrock_Roxy_GLTF_created_0", "");
        s = s.Replace("_RIG_Glamrock_Roxy_GLTF_created", "");
        s = s.Replace("_RIG_Glamrock_Roxy", "");
        return s;
    }

    static string Clean(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_');
    }

    static Dictionary<string, Transform> Index(GameObject go)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in go.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }

    static int Depth(Transform t)
    {
        int d = 0;
        while (t.parent != null) { t = t.parent; d++; }
        return d;
    }

    static void Smooth(AnimationCurve c)
    {
        for (int i = 0; i < c.keys.Length; i++) c.SmoothTangents(i, 0f);
    }
}
