using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ПЕРЕНОС ВСЕХ КЛИПОВ СТАРОГО GLB НА НОВУЮ МОДЕЛЬ.
///
/// Замер показал: Idle старого и нового GLB совпадают на 101/101 костей
/// с точностью 0.0°. Риги идентичны, различаются только индексы в именах
/// (_jnt_079_122 против _jnt_079_127).
///
/// Поэтому перенос — это замена путей кривых по базовому имени кости.
/// Никакого ретаргета, никаких поворотов — данные те же.
/// </summary>
public static class PortOldClips
{
    const string OldGlb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string NewGlb = "Assets/Roxy/Model/talking_roxy.glb";
    const string OutDir = "Assets/Roxy/Animations/OldOnNew";

    [MenuItem("Roxy/Перенести клипы старого GLB на новую модель")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ПЕРЕНОС 122 КЛИПОВ СТАРОГО GLB ===");

        Directory.CreateDirectory(OutDir);

        var oldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OldGlb);
        var newPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NewGlb);
        if (oldPrefab == null || newPrefab == null) { sb.AppendLine("нет префабов"); Debug.Log(sb.ToString()); return; }

        // ---- карта старый путь -> новый путь ----
        var pathMap = new Dictionary<string, string>();
        var oldGo = (GameObject)PrefabUtility.InstantiatePrefab(oldPrefab);
        var newGo = (GameObject)PrefabUtility.InstantiatePrefab(newPrefab);
        try
        {
            var oldByBase = new Dictionary<string, string>();
            foreach (var t in oldGo.GetComponentsInChildren<Transform>())
            {
                if (t == oldGo.transform) continue;
                string b = Base(t.name);
                if (!oldByBase.ContainsKey(b))
                    oldByBase[b] = AnimationUtility.CalculateTransformPath(t, oldGo.transform);
            }

            var newByBase = new Dictionary<string, string>();
            foreach (var t in newGo.GetComponentsInChildren<Transform>())
            {
                if (t == newGo.transform) continue;
                string b = Base(t.name);
                if (!newByBase.ContainsKey(b))
                    newByBase[b] = AnimationUtility.CalculateTransformPath(t, newGo.transform);
            }

            foreach (var kv in oldByBase)
                if (newByBase.TryGetValue(kv.Key, out var np))
                    pathMap[kv.Value] = np;

            sb.AppendLine($"общих путей: {pathMap.Count} (старых {oldByBase.Count}, новых {newByBase.Count})");
        }
        finally
        {
            Object.DestroyImmediate(oldGo);
            Object.DestroyImmediate(newGo);
        }

        // ---- перенос клипов ----
        var clips = AssetDatabase.LoadAllAssetsAtPath(OldGlb)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview"))
            .ToList();

        int done = 0, skippedCurves = 0;
        foreach (var src in clips)
        {
            var binds = AnimationUtility.GetCurveBindings(src);
            var clip = new AnimationClip { name = "O_" + Short(src.name), frameRate = 30 };

            int copied = 0;
            foreach (var b in binds)
            {
                string np = pathMap.TryGetValue(b.path, out var mapped) ? mapped : null;
                if (np == null)
                {
                    np = MatchByBase(b.path, pathMap);
                    if (np == null) { skippedCurves++; continue; }
                }

                var curve = AnimationUtility.GetEditorCurve(src, b);
                if (curve == null) continue;
                clip.SetCurve(np, b.type, b.propertyName, curve);
                copied++;
            }

            if (copied == 0) continue;

            string outPath = Path.Combine(OutDir, "O_" + Sanitize(Short(src.name)) + ".anim");
            AssetDatabase.DeleteAsset(outPath);
            AssetDatabase.CreateAsset(clip, outPath);
            done++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        sb.AppendLine($"перенесено клипов: {done}");
        sb.AppendLine($"кривых без пары: {skippedCurves}");
        Debug.Log(sb.ToString());
    }

    static string MatchByBase(string oldPath, Dictionary<string, string> map)
    {
        // путь не нашёлся напрямую — пробуем найти по имени последнего узла
        string name = oldPath.Contains("/") ? oldPath.Substring(oldPath.LastIndexOf('/') + 1) : oldPath;
        string b = Base(name);
        foreach (var kv in map)
        {
            string on = kv.Key.Contains("/") ? kv.Key.Substring(kv.Key.LastIndexOf('/') + 1) : kv.Key;
            if (Base(on) == b) return kv.Value;
        }
        return null;
    }

    static string Base(string n)
    {
        int i = n.IndexOf("_jnt", System.StringComparison.Ordinal);
        return i >= 0 ? n.Substring(0, i + 4) : n;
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
