using System.Linq;
using UnityEditor;
using UnityEngine;
public static class ZeroList {
    public static void Run() {
        string glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
        var clips = AssetDatabase.LoadAllAssetsAtPath(glb).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview")).ToList();
        Debug.Log($"[Zero] всего клипов в GLB: {clips.Count}");
        Debug.Log("[Zero] --- содержат zero ---");
        foreach (var c in clips.Where(c => c.name.ToLowerInvariant().Contains("zero")))
            Debug.Log($"    LEN={c.length:F3}s  {c.name}");
        Debug.Log("[Zero] --- содержат tpose/t_pose/t-pose ---");
        foreach (var c in clips.Where(c => c.name.ToLowerInvariant().Contains("tpose")
                                        || c.name.ToLowerInvariant().Contains("t_pose")
                                        || c.name.ToLowerInvariant().Contains("t-pose")))
            Debug.Log($"    LEN={c.length:F3}s  {c.name}");
        Debug.Log("[Zero] --- первые 12 по алфавиту ---");
        foreach (var c in clips.OrderBy(c => c.name).Take(12))
            Debug.Log($"    LEN={c.length:F3}s  {c.name}");
    }
}
