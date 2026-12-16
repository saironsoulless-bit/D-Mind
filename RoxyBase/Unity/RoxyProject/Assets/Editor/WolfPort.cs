using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ПЕРЕНОС 122 ВОЛЧЬИХ КЛИПОВ НА МАСТЕР-СКЕЛЕТ.
///
/// Волчьи клипы — Generic и in-place, запекать нечего: это трансформы костей.
/// Перенос = переименование путей кривых.
///
///   GLB-кость -> (обратный маппинг FbxToGlb) -> FBX-кость -> путь в мастере
///   если пары нет — ищем кость с тем же именем (доп. кости сохранены)
/// </summary>
public static class WolfPort
{
    const string Glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string ModelFbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string OutDir = "Assets/Roxy/Animations/WolfOnMaster";

    [MenuItem("Roxy/Перенести волчьи на мастер")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);

        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Glb);
        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        if (glbPrefab == null || fbxPrefab == null) { Debug.LogError("[WP] нет префабов"); return; }

        var glb = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
        var fbx = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);

        // GLB: имя -> путь
        var glbByPath = new Dictionary<string, string>();
        var glbByName = new Dictionary<string, string>();
        foreach (var t in glb.GetComponentsInChildren<Transform>())
        {
            if (t == glb.transform) continue;
            string p = AnimationUtility.CalculateTransformPath(t, glb.transform);
            glbByPath[p] = p;
            if (!glbByName.ContainsKey(t.name)) glbByName[t.name] = p;
        }

        // мастер: имя -> путь
        var mByName = new Dictionary<string, string>();
        foreach (var t in fbx.GetComponentsInChildren<Transform>())
        {
            if (t == fbx.transform) continue;
            if (!mByName.ContainsKey(t.name))
                mByName[t.name] = AnimationUtility.CalculateTransformPath(t, fbx.transform);
        }

        // GLB-имя -> FBX-имя
        var glbToFbx = new Dictionary<string, string>();
        foreach (var kv in RoxyBoneMap.FbxToGlb)
            if (!glbToFbx.ContainsKey(kv.Value)) glbToFbx[kv.Value] = kv.Key;

        // карта путей
        var map = new Dictionary<string, string>();
        int byPair = 0, byName = 0, lost = 0;
        foreach (var kv in glbByName)
        {
            string glbName = kv.Key, glbPath = kv.Value;
            if (glbToFbx.TryGetValue(glbName, out var fbxName) && mByName.TryGetValue(fbxName, out var mp))
            { map[glbPath] = mp; byPair++; continue; }
            if (mByName.TryGetValue(glbName, out var mp2))
            { map[glbPath] = mp2; byName++; continue; }
            lost++;
        }
        Debug.Log($"[WP] путей: по паре={byPair}, по имени={byName}, без пары={lost}");

        Object.DestroyImmediate(glb);
        Object.DestroyImmediate(fbx);

        // перенос клипов
        var clips = AssetDatabase.LoadAllAssetsAtPath(Glb)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview"))
            .Where(c => c.length > 0.02f)
            .ToList();

        int done = 0, noPair = 0;
        foreach (var src in clips)
        {
            var binds = AnimationUtility.GetCurveBindings(src);
            var clip = new AnimationClip { name = "W_" + Short(src.name), frameRate = 30 };

            int copied = 0;
            foreach (var b in binds)
            {
                if (!map.TryGetValue(b.path, out var np)) { noPair++; continue; }
                var curve = AnimationUtility.GetEditorCurve(src, b);
                if (curve == null) continue;
                clip.SetCurve(np, b.type, b.propertyName, curve);
                copied++;
            }
            if (copied == 0) continue;

            string n = clip.name.ToLowerInvariant();
            bool loop = n.Contains("idle") || n.Contains("walk") || n.Contains("run") || n.Contains("loop");
            if (n.Contains("jump") || n.Contains("land")) loop = false;
            clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;

            string outPath = Path.Combine(OutDir, Sanitize(clip.name) + ".anim").Replace('\\', '/');
            AssetDatabase.DeleteAsset(outPath);
            AssetDatabase.CreateAsset(clip, outPath);
            done++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[WP] перенесено клипов: {done}, кривых без пары: {noPair}");
    }

    static string Short(string s)
    {
        var p = s.Split('|');
        return p[p.Length - 1];
    }

    static string Sanitize(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_').Replace('|', '_');
    }
}
