using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
public static class TailDump {
    public static void Run() {
        var sb = new StringBuilder();
        var src = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb"));
        var tgt = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Model/T-Pose.fbx"));
        var sc = AssetDatabase.LoadAllAssetsAtPath("Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb")
            .OfType<AnimationClip>().FirstOrDefault(c => c.name.ToLowerInvariant().Contains("roxy_idle_loop"));
        var tc = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Roxy/Animations/WolfMaster/W_Roxy_Idle_LOOP.anim");
        if (sc != null) sc.SampleAnimation(src, 0f);
        if (tc != null) tc.SampleAnimation(tgt, 0f);
        Physics.SyncTransforms();

        sb.AppendLine("=== ОРИГИНАЛ GLB: кости хвоста ===");
        foreach (var t in src.GetComponentsInChildren<Transform>()
                     .Where(x => x.name.ToLowerInvariant().Contains("tail")).OrderBy(x => x.name))
            sb.AppendLine($"  {t.name,-34} ({t.position.x:F3},{t.position.y:F3},{t.position.z:F3})");

        sb.AppendLine();
        sb.AppendLine("=== НАШ МАСТЕР: кости хвоста ===");
        foreach (var t in tgt.GetComponentsInChildren<Transform>()
                     .Where(x => x.name.ToLowerInvariant().Contains("tail")).OrderBy(x => x.name))
            sb.AppendLine($"  {t.name,-34} ({t.position.x:F3},{t.position.y:F3},{t.position.z:F3})");
        Debug.Log(sb.ToString());
    }
}
