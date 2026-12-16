using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
public static class TailHierarchy {
    public static void Run() {
        var sb = new StringBuilder();
        // ОРИГИНАЛ
        var src = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb"));
        var sc = AssetDatabase.LoadAllAssetsAtPath("Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb")
            .OfType<AnimationClip>().FirstOrDefault(c => c.name.ToLowerInvariant().Contains("roxy_idle_loop"));
        if (sc != null) sc.SampleAnimation(src, 0f);
        Physics.SyncTransforms();
        sb.AppendLine("=== ОРИГИНАЛ: кость <- родитель ===");
        foreach (var t in src.GetComponentsInChildren<Transform>()
                     .Where(x => x.name.ToLowerInvariant().Contains("tail"))
                     .OrderBy(x => Depth(x)))
            sb.AppendLine($"  {t.name,-32} <- {(t.parent != null ? t.parent.name : "нет"),-24} ({t.position.x:F2},{t.position.y:F2},{t.position.z:F2})");
        Object.DestroyImmediate(src);

        // НАШ (T-Pose без порта — базовая иерархия)
        var tgt = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Model/T-Pose.fbx"));
        foreach (var a in tgt.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController=null; a.Rebind(); a.enabled=false; }
        Physics.SyncTransforms();
        sb.AppendLine();
        sb.AppendLine("=== НАШ T-Pose: кость <- родитель ===");
        foreach (var t in tgt.GetComponentsInChildren<Transform>()
                     .Where(x => x.name.ToLowerInvariant().Contains("tail"))
                     .OrderBy(x => Depth(x)))
            sb.AppendLine($"  {t.name,-32} <- {(t.parent != null ? t.parent.name : "нет"),-24} ({t.position.x:F2},{t.position.y:F2},{t.position.z:F2})");
        Object.DestroyImmediate(tgt);
        Debug.Log(sb.ToString());
    }
    static int Depth(Transform t) { int d=0; while(t.parent!=null){t=t.parent;d++;} return d; }
}
