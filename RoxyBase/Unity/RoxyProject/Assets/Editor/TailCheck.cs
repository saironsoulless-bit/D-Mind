using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
public static class TailCheck {
    public static void Run() {
        var src = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb"));
        var tgt = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Model/T-Pose.fbx"));
        var srcClip = AssetDatabase.LoadAllAssetsAtPath("Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb")
            .OfType<AnimationClip>().FirstOrDefault(c => c.name.ToLowerInvariant().Contains("roxy_idle_loop"));
        var tgtClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            "Assets/Roxy/Animations/WolfMaster/W_Roxy_Idle_LOOP.anim");
        Debug.Log($"[TC] src={(srcClip!=null)} tgt={(tgtClip!=null)}");

        if (srcClip != null) srcClip.SampleAnimation(src, 0.5f);
        if (tgtClip != null) tgtClip.SampleAnimation(tgt, 0.5f);
        Physics.SyncTransforms();

        var sAll = src.GetComponentsInChildren<Transform>();
        var tAll = tgt.GetComponentsInChildren<Transform>();
        string[] names = { "TailBase_jnt","TailB_jnt","TailC_jnt","TailD_jnt","TailE_jnt","TailF_jnt","TailEND_jnt" };
        var sb = new StringBuilder();
        sb.AppendLine("=== ХВОСТ: направление сегмента ===");
        for (int i = 0; i < names.Length - 1; i++) {
            var a = sAll.FirstOrDefault(x => x.name.StartsWith(names[i]));
            var b = sAll.FirstOrDefault(x => x.name.StartsWith(names[i+1]));
            var c = tAll.FirstOrDefault(x => x.name.StartsWith(names[i]));
            var d = tAll.FirstOrDefault(x => x.name.StartsWith(names[i+1]));
            if (a==null||b==null||c==null||d==null) { sb.AppendLine($"  {names[i]}: нет костей"); continue; }
            Vector3 ds = (b.position - a.position).normalized;
            Vector3 dt = (d.position - c.position).normalized;
            sb.AppendLine($"  {names[i],-14} угол={Vector3.Angle(ds,dt),6:F1}°  src=({ds.x:F2},{ds.y:F2},{ds.z:F2}) tgt=({dt.x:F2},{dt.y:F2},{dt.z:F2})");
        }
        Debug.Log(sb.ToString());
    }
}
