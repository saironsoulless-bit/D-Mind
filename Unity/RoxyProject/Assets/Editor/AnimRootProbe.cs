using System.Text;
using UnityEditor;
using UnityEngine;
public static class AnimRootProbe {
    [MenuItem("Roxy/Где Animator")]
    public static void Probe() {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Model/Roxy_Game_Textured.fbx");
        if (prefab == null) { Debug.Log("нет prefab"); return; }
        var sb = new StringBuilder();
        sb.AppendLine("=== ИЕРАРХИЯ АНИМАТОРА ===");
        var anims = prefab.GetComponentsInChildren<Animator>(true);
        sb.AppendLine($"Animator'ов: {anims.Length}");
        foreach (var a in anims) {
            var path = AnimationUtility.CalculateTransformPath(a.transform, prefab.transform);
            sb.AppendLine($"  Animator на '{a.name}' путь='{path}'");
            var skin = a.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (skin != null && skin.rootBone != null)
                sb.AppendLine($"    rootBone='{skin.rootBone.name}' путь='{AnimationUtility.CalculateTransformPath(skin.rootBone, a.transform)}'");
        }
        sb.AppendLine($"корень prefab: '{prefab.name}'");
        Debug.Log(sb.ToString());
    }
}
