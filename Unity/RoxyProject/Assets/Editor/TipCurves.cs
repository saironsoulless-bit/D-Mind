using System.Linq;
using UnityEditor;
using UnityEngine;
public static class TipCurves {
    public static void Run() {
        var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            "Assets/Roxy/Animations/WolfMaster/W_Roxy_Idle_LOOP.anim");
        if (c == null) { Debug.Log("[TP] нет клипа"); return; }
        var b = AnimationUtility.GetCurveBindings(c);
        Debug.Log($"[TP] всего кривых: {b.Length}");
        foreach (var p in b.Select(x=>x.path).Distinct().Where(p => p.ToLowerInvariant().Contains("tail")))
            Debug.Log("[TP]   " + p);
    }
}
