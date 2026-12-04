using System.Linq;
using UnityEditor;
using UnityEngine;
public static class WolfCoverage2 {
    public static void Run() {
        var g = AssetDatabase.FindAssets("t:AnimationClip", new[]{"Assets/Roxy/Animations/WolfOnMaster"});
        var list = g.Select(x => AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(x)))
                    .Where(c => c != null).ToList();
        Debug.Log($"[WC2] всего клипов: {list.Count}");
        var c = list.FirstOrDefault(x => x.name.ToLowerInvariant().Contains("idle_loop"))
             ?? list.FirstOrDefault(x => x.name.ToLowerInvariant().Contains("idle"))
             ?? list.First();
        var b = AnimationUtility.GetCurveBindings(c);
        int tail = b.Count(x => x.path.ToLowerInvariant().Contains("tail"));
        int hair = b.Count(x => x.path.ToLowerInvariant().Contains("hair"));
        int jaw  = b.Count(x => x.path.ToLowerInvariant().Contains("jaw"));
        int eye  = b.Count(x => x.path.ToLowerInvariant().Contains("eye"));
        Debug.Log($"[WC2] {c.name}: кривых {b.Length}, хвост={tail} волосы={hair} челюсть={jaw} глаза={eye}");
        foreach (var p in b.Select(x=>x.path).Distinct().Take(8)) Debug.Log("[WC2]   " + p);
    }
}
