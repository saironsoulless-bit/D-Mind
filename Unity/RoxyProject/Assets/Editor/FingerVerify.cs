using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Числовая проверка пальцев: сравнивает rest-повороты костей с тем,
/// что записано в запечённом людском клипе.
/// Если разница ~0 — перенос не работает.
/// </summary>
public static class FingerVerify
{
    const string Fbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string Baked = "Assets/Roxy/Animations/Baked/H_Dwarf_Idle.anim";

    [MenuItem("Roxy/Проверить пальцы численно")]
    public static void Run()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Baked);
        if (prefab == null || clip == null) { Debug.LogError("нет ассетов"); return; }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        try
        {
            // rest
            var rest = new Dictionary<string, Quaternion>();
            foreach (var t in go.GetComponentsInChildren<Transform>())
                if (!rest.ContainsKey(t.name)) rest[t.name] = t.localRotation;

            var fingerNames = rest.Keys.Where(IsFinger).ToList();
            Debug.Log($"=== ПАЛЬЦЫ: найдено костей {fingerNames.Count} ===");

            // пробуем разные моменты клипа
            foreach (float frac in new[] { 0f, 0.25f, 0.5f, 0.75f })
            {
                clip.SampleAnimation(go, clip.length * frac);
                int changed = 0;
                float maxAng = 0f;
                string worst = "";

                foreach (var n in fingerNames)
                {
                    var t = Find(go.transform, n);
                    if (t == null) continue;
                    float a = Quaternion.Angle(rest[n], t.localRotation);
                    if (a > 1f) changed++;
                    if (a > maxAng) { maxAng = a; worst = n; }
                }

                Debug.Log($"[FingerVerify] t={clip.length * frac:F2}s " +
                          $"изменено костей={changed}/{fingerNames.Count} " +
                          $"макс={maxAng:F1}° ({worst})");
            }

            // есть ли вообще кривые для пальцев в клипе
            var bindings = AnimationUtility.GetCurveBindings(clip);
            var fingerPaths = bindings
                .Where(b => IsFinger(b.path))
                .Select(b => b.path)
                .Distinct().ToList();

            Debug.Log($"[FingerVerify] путей с пальцами в клипе: {fingerPaths.Count}");
            foreach (var p in fingerPaths.Take(8)) Debug.Log($"    {p}");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    static bool IsFinger(string s)
    {
        string n = s.ToLowerInvariant();
        return n.Contains("pinky") || n.Contains("middle") || n.Contains("index")
            || n.Contains("thumb") || n.Contains("ring");
    }

    static Transform Find(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (t.name == name) return t;
        return null;
    }
}
