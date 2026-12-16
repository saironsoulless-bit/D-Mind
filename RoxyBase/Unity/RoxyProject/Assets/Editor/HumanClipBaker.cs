using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ЗАПЕКАНИЕ людских FBX-анимаций в кости сконвертированного скелета.
///
/// ВЕРСИЯ ДО ЭКСПЕРИМЕНТОВ: простое и предсказуемое поведение.
///  • перенос мировых поворотов + прицеливание сегментов (для ВСЕХ костей)
///  • позиция таза не переносится
///  • волосы не запекаются (остаются в rest, двигаются с головой)
///  • кости без пары фиксируются в rest
///  • циклические клипы помечаются как зацикленные
///  • лицо и пальцы переносятся обычным путём, как и остальное тело
/// </summary>
public static class HumanClipBaker
{
    const string SourceFbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string TargetFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string AnimDir = "Assets/Roxy/Animations/FBX";
    const string OutDir = "Assets/Roxy/Animations/Baked";
    const int FrameRate = 30;

    class Link
    {
        public string srcName, tgtName;
        public Transform src, tgt;
        public Quaternion srcRest, tgtRest;
        public int depth;
        public Transform srcChild, tgtChild;
    }

    [MenuItem("Roxy/Запечь людские клипы в игровой скелет")]
    public static void Bake()
    {
        AssetDatabase.Refresh();
        Directory.CreateDirectory(OutDir);

        var srcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SourceFbx);
        var tgtPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TargetFbx);
        if (srcPrefab == null || tgtPrefab == null) { Debug.LogError("[Baker] нет префабов"); return; }

        var src = (GameObject)PrefabUtility.InstantiatePrefab(srcPrefab);
        var tgt = (GameObject)PrefabUtility.InstantiatePrefab(tgtPrefab);

        try
        {
            src.transform.position = Vector3.zero; src.transform.rotation = Quaternion.identity;
            tgt.transform.position = Vector3.zero; tgt.transform.rotation = Quaternion.identity;

            Debug.Log($"[Baker] рост источника={HeightOf(src):F3}, цели={HeightOf(tgt):F3}");

            // чистая rest-поза цели (снимаем ДО любых сэмплов)
            var bindRot = new Dictionary<string, Quaternion>();
            foreach (var t in tgt.GetComponentsInChildren<Transform>())
                if (!bindRot.ContainsKey(t.name)) bindRot[t.name] = t.localRotation;

            var srcIdx = Index(src);
            var tgtIdx = Index(tgt);

            var links = new List<Link>();
            foreach (var kv in RoxyBoneMap.FbxToGlb)
            {
                if (!srcIdx.TryGetValue(kv.Key, out var s)) continue;
                if (!tgtIdx.TryGetValue(kv.Value, out var t)) continue;

                // волосы не трогаем: иначе они заламываются вместе со спиной
                if (kv.Value.ToLowerInvariant().Contains("hair")) continue;

                links.Add(new Link
                {
                    srcName = kv.Key, tgtName = kv.Value,
                    src = s, tgt = t,
                    srcRest = s.rotation, tgtRest = t.rotation,
                    depth = Depth(s),
                });
            }

            // одна связь на каждую кость цели (у Ring/Middle общий адресат)
            var seen = new HashSet<string>();
            links = links.Where(l => seen.Add(l.tgtName)).ToList();

            foreach (var l in links)
            {
                foreach (var cand in links)
                {
                    if (cand.src.parent != l.src) continue;
                    l.srcChild = cand.src;
                    l.tgtChild = cand.tgt;
                    break;
                }
            }

            var ordered = links.OrderBy(l => l.depth).ToList();
            Debug.Log($"[Baker] пар={links.Count}, с сегментами={links.Count(l => l.tgtChild != null)}");

            int made = 0;

            // talk-клип: мимика + сброс позы скелета перед каждым кадром
            var talkClip = AssetDatabase.LoadAllAssetsAtPath(TargetFbx)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview")
                                  && c.name.ToLowerInvariant().Contains("peptalk_idle"));
            Debug.Log($"[Baker] talk-клип: {(talkClip != null ? talkClip.name : "НЕ НАЙДЕН")}");

            foreach (var (clip, label) in LoadHumanClips())
            {
                var baked = BakeOne(clip, label, src, tgt, ordered, bindRot, talkClip);
                if (baked == null) continue;

                string path = Path.Combine(OutDir, "H_" + Sanitize(label) + ".anim");
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(baked, path);
                made++;
                Debug.Log($"  запечён: {label} ({baked.length:F2}s)");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Baker] готово: {made}");
        }
        finally
        {
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(tgt);
        }
    }

    static AnimationClip BakeOne(AnimationClip clip, string label, GameObject srcGo,
                                 GameObject tgtGo, List<Link> ordered,
                                 Dictionary<string, Quaternion> bindRot, AnimationClip talkClip)
    {
        if (clip.length < 0.02f) return null;

        int frames = Mathf.Clamp(Mathf.CeilToInt(clip.length * FrameRate), 2, 900);
        var newClip = new AnimationClip { name = "H_" + label, frameRate = FrameRate };
        if (IsLooping(label)) newClip.wrapMode = WrapMode.Loop;

        var rotCurves = new Dictionary<string, List<(int f, Quaternion q)>>();
        foreach (var l in ordered) rotCurves[l.tgtName] = new List<(int, Quaternion)>();

        // лицо берём из talk-клипа (он же служит сбросом позы каждый кадр)
        var faceNames = ordered.Where(l => IsFaceBone(l.tgtName)).Select(l => l.tgtName).ToList();
        foreach (var fn in faceNames) rotCurves[fn] = new List<(int, Quaternion)>();

        var bodyLinks = ordered.Where(l => !IsFaceBone(l.tgtName)).ToList();

        for (int f = 0; f < frames; f++)
        {
            float t = clip.length * f / (frames - 1f);

            // САМПЛ TALK ПЕРЕД ТЕЛОМ: он приводит скелет в осмысленную позу
            // и служит сбросом. Без него корпус заваливается на 90°.
            if (talkClip != null && faceNames.Count > 0)
            {
                float tt = talkClip.length > 0.001f ? (t % talkClip.length) : 0f;
                talkClip.SampleAnimation(tgtGo, tt);
                foreach (var fn in faceNames)
                {
                    var tr = FindByName(tgtGo.transform, fn);
                    if (tr != null) rotCurves[fn].Add((f, tr.localRotation));
                }
            }

            clip.SampleAnimation(srcGo, t);

            foreach (var l in bodyLinks)
            {
                Quaternion delta = l.src.rotation * Quaternion.Inverse(l.srcRest);
                l.tgt.rotation = delta * l.tgtRest;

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
                rotCurves[l.tgtName].Add((f, l.tgt.localRotation));
            }
        }

        // ---- запись поворотов ----
        foreach (var (tgtName, list) in rotCurves)
        {
            if (list.Count == 0) continue;
            var t = FindByName(tgtGo.transform, tgtName);
            if (t == null) continue;
            string path = AnimationUtility.CalculateTransformPath(t, tgtGo.transform);

            var xs = new AnimationCurve(); var ys = new AnimationCurve();
            var zs = new AnimationCurve(); var ws = new AnimationCurve();
            foreach (var (frame, q) in list)
            {
                float time = frame / (float)FrameRate;
                xs.AddKey(time, q.x); ys.AddKey(time, q.y);
                zs.AddKey(time, q.z); ws.AddKey(time, q.w);
            }
            Smooth(xs); Smooth(ys); Smooth(zs); Smooth(ws);
            newClip.SetCurve(path, typeof(Transform), "localRotation.x", xs);
            newClip.SetCurve(path, typeof(Transform), "localRotation.y", ys);
            newClip.SetCurve(path, typeof(Transform), "localRotation.z", zs);
            newClip.SetCurve(path, typeof(Transform), "localRotation.w", ws);
        }

        // ---- кости без пары: держим в bind-позе ----
        foreach (var kv in bindRot)
        {
            if (rotCurves.ContainsKey(kv.Key)) continue;
            var t = FindByName(tgtGo.transform, kv.Key);
            if (t == null || t == tgtGo.transform) continue;

            string path = AnimationUtility.CalculateTransformPath(t, tgtGo.transform);
            var q = kv.Value;

            newClip.SetCurve(path, typeof(Transform), "localRotation.x",
                new AnimationCurve(new Keyframe(0f, q.x), new Keyframe(clip.length, q.x)));
            newClip.SetCurve(path, typeof(Transform), "localRotation.y",
                new AnimationCurve(new Keyframe(0f, q.y), new Keyframe(clip.length, q.y)));
            newClip.SetCurve(path, typeof(Transform), "localRotation.z",
                new AnimationCurve(new Keyframe(0f, q.z), new Keyframe(clip.length, q.z)));
            newClip.SetCurve(path, typeof(Transform), "localRotation.w",
                new AnimationCurve(new Keyframe(0f, q.w), new Keyframe(clip.length, q.w)));
        }

        newClip.EnsureQuaternionContinuity();
        return newClip;
    }

    /// <summary>
    /// Осевые кости. Прицеливание для них НЕЛЬЗЯ: FBX приходит в Y-up,
    /// модель в Unity — Z-up, поэтому доворот по направлению позвоночника
    /// заваливает корпус на 90°.
    /// </summary>
    static bool IsAxialBone(string glbName)
    {
        string n = glbName.ToLowerInvariant();
        return n.StartsWith("root_jnt") || n.Contains("spine") || n.Contains("neck")
            || n.Contains("head_jnt") || n.Contains("c_world");
    }

    static bool IsFaceBone(string glbName)
    {
        string n = glbName.ToLowerInvariant();
        return n.Contains("jaw") || n.Contains("eye") || n.Contains("eyelid")
            || n.Contains("snout") || n.Contains("headmiddle") || n.Contains("ear");
    }

    static bool IsLooping(string name)
    {
        string n = name.ToLowerInvariant();
        return n.Contains("idle") || n.Contains("walk") || n.Contains("run") || n.Contains("loop");
    }

    static Transform FindByName(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (t.name == name) return t;
        return null;
    }

    static float HeightOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 1f;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return Mathf.Max(0.01f, b.size.y);
    }

    static void Smooth(AnimationCurve c)
    {
        for (int i = 0; i < c.keys.Length; i++) c.SmoothTangents(i, 0f);
    }

    static int Depth(Transform t) { int d = 0; while (t.parent != null) { t = t.parent; d++; } return d; }

    /// <summary>
    /// Только ИСХОДНЫЕ людские клипы, снятые с эталонного скелета T-Pose.
    /// Новые Mixamo-файлы (jump, strafe, turn) имеют ДРУГОЙ скелет —
    /// их сэмплирование на T-Pose даёт мусор и ломает позу.
    /// </summary>
    static readonly string[] OriginalFiles =
    {
        "T-Pose@Dwarf Idle.fbx",
        "T-Pose@Walking.fbx",
        "T-Pose@Fast Run.fbx",
        "T-Pose@Jumping.fbx",
        "T-Pose@runJump.fbx",
        "T-Pose@Left Turn.fbx",
        "T-Pose@Right Turn.fbx",
    };

    static List<(AnimationClip clip, string label)> LoadHumanClips()
    {
        var list = new List<(AnimationClip, string)>();
        var seen = new HashSet<string>();

        foreach (var g in AssetDatabase.FindAssets("t:AnimationClip", new[] { AnimDir }))
        {
            var path = AssetDatabase.GUIDToAssetPath(g);
            string fileBase = Path.GetFileNameWithoutExtension(path);

            // берём ТОЛЬКО исходные файлы на эталонном скелете
            if (!OriginalFiles.Contains(Path.GetFileName(path), System.StringComparer.OrdinalIgnoreCase))
                continue;

            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(o is AnimationClip c) || c.name.StartsWith("__preview")) continue;

                bool generic = c.name.ToLowerInvariant().Contains("mixamo");
                string label = generic ? fileBase : c.name;

                if (!seen.Add(label)) continue;
                list.Add((c, label));
            }
        }

        return list.OrderBy(x => x.Item2).ToList();
    }

    static string Sanitize(string s)
    {
        foreach (var ch in Path.GetInvalidFileNameChars()) s = s.Replace(ch, '_');
        return s.Replace(' ', '_');
    }

    static Dictionary<string, Transform> Index(GameObject go)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in go.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }
}
