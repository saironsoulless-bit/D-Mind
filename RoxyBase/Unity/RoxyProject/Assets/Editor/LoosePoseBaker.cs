using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Собирает клип-позу для хвоста, волос, ушей, челюсти и глаз
/// переходом в МИРОВОМ пространстве.
///
/// Почему не копирование кривых: конвертация GLB→FBX в Blender поменяла
/// оси костей (primary_bone_axis='Y'). Поэтому локальные повороты GLB и
/// модели расходятся — при копировании как есть получался переворот на 180°.
///
/// Правильно переносить дельту мирового поворота:
///     delta = srcNow * inverse(srcRest)
///     tgtWorld = delta * tgtRest
/// Это не зависит от разницы осей костей.
///
/// Клип получается КОНСТАНТНЫМ — он задаёт адекватную позу покоя,
/// а движение хвоста и волос дальше сделает физика.
/// </summary>
public static class LoosePoseBaker
{
    const string GlbPath = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string ModelFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string SourceClipKey = "peptalk_idle";

    const string ClipOut = "Assets/Roxy/Animations/LOOSE_Pose.anim";
    const string MaskOut = "Assets/Roxy/LOOSE_Mask.mask";

    [MenuItem("Roxy/Собрать позу хвоста и волос")]
    public static void Run()
    {
        var srcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
        var tgtPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        if (srcPrefab == null || tgtPrefab == null) { Debug.LogError("[LoosePose] нет префабов"); return; }

        var src = (GameObject)PrefabUtility.InstantiatePrefab(srcPrefab);
        var tgt = (GameObject)PrefabUtility.InstantiatePrefab(tgtPrefab);

        try
        {
            src.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            tgt.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var srcMap = Index(src);
            var tgtMap = Index(tgt);

            // ---- пары по совпадающему имени кости ----
            var looseNames = new List<string>();
            foreach (var n in tgtMap.Keys)
                if (IsLoose(n) && srcMap.ContainsKey(n)) looseNames.Add(n);

            Debug.Log($"[LoosePose] свободных костей: {looseNames.Count}");

            if (looseNames.Count == 0) { Debug.LogError("[LoosePose] нет пар"); return; }

            // ---- rest (bind) мировые повороты ----
            var srcRest = new Dictionary<string, Quaternion>();
            var tgtRest = new Dictionary<string, Quaternion>();
            foreach (var n in looseNames)
            {
                srcRest[n] = srcMap[n].rotation;
                tgtRest[n] = tgtMap[n].rotation;
            }

            // ---- сэмплируем talk на источнике ----
            var talk = AssetDatabase.LoadAllAssetsAtPath(GlbPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview")
                                  && c.name.ToLowerInvariant().Contains(SourceClipKey));
            if (talk == null) { Debug.LogError("[LoosePose] нет talk-клипа"); return; }

            talk.SampleAnimation(src, 0f);
            Debug.Log($"[LoosePose] источник позы: {talk.name} t=0");

            // ---- переносим в мир ----
            var result = new Dictionary<string, Quaternion>();
            int applied = 0;
            foreach (var n in looseNames)
            {
                Quaternion delta = srcMap[n].rotation * Quaternion.Inverse(srcRest[n]);
                tgtMap[n].rotation = delta * tgtRest[n];
                result[n] = tgtMap[n].localRotation;
                applied++;
            }
            Physics.SyncTransforms();
            Debug.Log($"[LoosePose] перенесено костей: {applied}");

            // ---- проверка: сравнить мировые направления ----
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("--- ПРОВЕРКА (мир) ---");
            foreach (var n in looseNames.Take(8))
            {
                Vector3 dirSrc = Direction(srcMap[n]);
                Vector3 dirTgt = Direction(tgtMap[n]);
                float ang = Vector3.Angle(dirSrc, dirTgt);
                sb.AppendLine($"  {n,-30} расхождение={ang:F1}° " +
                              $"{(ang < 20f ? "OK" : "*** КРИВО ***")}");
            }
            Debug.Log(sb.ToString());

            // ---- клип: константная поза ----
            var clip = new AnimationClip { name = "LOOSE_Pose", frameRate = 30 };
            foreach (var kv in result)
            {
                string path = AnimationUtility.CalculateTransformPath(tgtMap[kv.Key], tgt.transform);
                var q = kv.Value;
                clip.SetCurve(path, typeof(Transform), "localRotation.x",
                    new AnimationCurve(new Keyframe(0f, q.x), new Keyframe(1f, q.x)));
                clip.SetCurve(path, typeof(Transform), "localRotation.y",
                    new AnimationCurve(new Keyframe(0f, q.y), new Keyframe(1f, q.y)));
                clip.SetCurve(path, typeof(Transform), "localRotation.z",
                    new AnimationCurve(new Keyframe(0f, q.z), new Keyframe(1f, q.z)));
                clip.SetCurve(path, typeof(Transform), "localRotation.w",
                    new AnimationCurve(new Keyframe(0f, q.w), new Keyframe(1f, q.w)));
            }

            AssetDatabase.DeleteAsset(ClipOut);
            AssetDatabase.CreateAsset(clip, ClipOut);

            // ---- маска ----
            var paths = looseNames
                .Select(n => AnimationUtility.CalculateTransformPath(tgtMap[n], tgt.transform))
                .Distinct().ToList();

            var mask = new AvatarMask { name = "LOOSE_Mask" };
            mask.transformCount = paths.Count;
            for (int i = 0; i < paths.Count; i++)
            {
                mask.SetTransformPath(i, paths[i]);
                mask.SetTransformActive(i, true);
            }
            AssetDatabase.DeleteAsset(MaskOut);
            AssetDatabase.CreateAsset(mask, MaskOut);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[LoosePose] готово: {ClipOut}, путей в маске={paths.Count}");
        }
        finally
        {
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(tgt);
        }
    }

    static Vector3 Direction(Transform t)
    {
        foreach (Transform c in t)
        {
            Vector3 d = c.position - t.position;
            if (d.sqrMagnitude > 1e-8f) return d.normalized;
        }
        return Vector3.up;
    }

    static bool IsLoose(string n)
    {
        string s = n.ToLowerInvariant();
        return s.Contains("tail") || s.Contains("hair") || s.Contains("ear")
            || s.Contains("jaw") || s.Contains("eye") || s.Contains("snout")
            || s.Contains("headmiddle");
    }

    static Dictionary<string, Transform> Index(GameObject g)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in g.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }
}
