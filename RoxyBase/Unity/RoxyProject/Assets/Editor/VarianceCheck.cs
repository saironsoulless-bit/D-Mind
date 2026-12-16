using System.Linq;
using UnityEditor;
using UnityEngine;
public static class VarianceCheck {
    public static void Run() {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            "Assets/Roxy/Animations/RuntimeBaked/R_Walking.anim");
        if (clip == null) { Debug.Log("[VC] нет клипа"); return; }
        var binds = AnimationUtility.GetCurveBindings(clip);
        Debug.Log($"[VC] кривых: {binds.Length}");
        int varying = 0, constant = 0;
        foreach (var b in binds) {
            var c = AnimationUtility.GetEditorCurve(clip, b);
            if (c == null || c.keys.Length < 2) continue;
            float min = c.keys.Min(k => k.value);
            float max = c.keys.Max(k => k.value);
            if (max - min > 0.001f) varying++; else constant++;
        }
        Debug.Log($"[VC] меняются: {varying}, постоянные: {constant}");
        // пример по тазу
        var hips = binds.FirstOrDefault(b => b.path.EndsWith("Hips") && b.propertyName == "localRotation.y");
        if (hips.path != null) {
            var c = AnimationUtility.GetEditorCurve(clip, hips);
            Debug.Log($"[VC] Hips.y: ключей={c.keys.Length}, " +
                      $"первый={c.keys[0].value:F4}, последний={c.keys[c.keys.Length-1].value:F4}");
        }
    }
}
