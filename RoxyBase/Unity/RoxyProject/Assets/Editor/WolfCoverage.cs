using System.Linq;
using UnityEditor;
using UnityEngine;
public static class WolfCoverage {
    public static void Run() {
        var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            "Assets/Roxy/Animations/WolfOnMaster/W_Roxy_Idle_LOOP.anim");
        if (c == null) {
            foreach (var g in AssetDatabase.FindAssets("t:AnimationClip", new[]{"Assets/Roxy/Animations/WolfOnMaster"}))
                Debug.Log("[WC] " + AssetDatabase.GUIDToAssetPath(g));
            return;
        }
        var b = AnimationUtility.GetCurveBindings(c);
        Debug.Log($"[WC] {c.name}: кривых {b.Length}");
        int tail = b.Count(x => x.path.ToLowerInvariant().Contains("tail"));
        int hair = b.Count(x => x.path.ToLowerInvariant().Contains("hair"));
        int jaw  = b.Count(x => x.path.ToLowerInvariant().Contains("jaw"));
        int eye  = b.Count(x => x.path.ToLowerInvariant().Contains("eye"));
        int body = b.Count(x => !x.path.ToLowerInvariant().Contains("tail")
                             && !x.path.ToLowerInvariant().Contains("hair")
                             && !x.path.ToLowerInvariant().Contains("jaw")
                             && !x.path.ToLowerInvariant().Contains("eye"));
        Debug.Log($"[WC] хвост={tail} волосы={hair} челюсть={jaw} глаза={eye} прочее={body}");
        foreach (var p in b.Select(x=>x.path).Distinct().Take(12))
            Debug.Log("[WC]   " + p);
    }
}
