using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
public static class TailCheck2 {
    public static void Run() {
        var src = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb"));
        var tgt = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Model/T-Pose.fbx"));
        var sc = AssetDatabase.LoadAllAssetsAtPath("Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb")
            .OfType<AnimationClip>().FirstOrDefault(c => c.name.ToLowerInvariant().Contains("roxy_idle_loop"));
        var tc = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Roxy/Animations/WolfMaster/W_Roxy_Idle_LOOP.anim");
        if (sc != null) sc.SampleAnimation(src, 0.5f);
        if (tc != null) tc.SampleAnimation(tgt, 0.5f);
        Physics.SyncTransforms();

        var sA = src.GetComponentsInChildren<Transform>();
        var tA = tgt.GetComponentsInChildren<Transform>();
        var pairs = new (string s, string t)[] {
            ("TailBase_jnt","Tail 1"), ("TailB_jnt","Tail 2"), ("TailC_jnt","Tail 3"),
            ("TailD_jnt","Tail 4"), ("TailE_jnt","Tail 5"),
            ("TailF_jnt","TailF_jnt_084_127"), ("TailEND_jnt","TailEND_jnt_085_128")
        };
        var sb = new StringBuilder();
        sb.AppendLine("=== сегменты хвоста ===");
        for (int i = 0; i < pairs.Length - 1; i++) {
            var a = sA.FirstOrDefault(x => x.name.StartsWith(pairs[i].s));
            var b = sA.FirstOrDefault(x => x.name.StartsWith(pairs[i+1].s));
            var c = tA.FirstOrDefault(x => x.name.StartsWith(pairs[i].t));
            var d = tA.FirstOrDefault(x => x.name.StartsWith(pairs[i+1].t));
            if (a==null||b==null||c==null||d==null) { sb.AppendLine($"  {pairs[i].s}: нет ({a!=null},{b!=null},{c!=null},{d!=null})"); continue; }
            float ls = Vector3.Distance(a.position, b.position);
            float lt = Vector3.Distance(c.position, d.position);
            float ang = Vector3.Angle((b.position-a.position).normalized, (d.position-c.position).normalized);
            sb.AppendLine($"  {pairs[i].t,-12} len src={ls:F3} tgt={lt:F3}  угол={ang:F1}°");
        }
        // кончик хвоста в мире
        var tipS = sA.FirstOrDefault(x => x.name.StartsWith("TailEND_jnt"));
        var tipT = tA.FirstOrDefault(x => x.name.StartsWith("TailEND_jnt"));
        if (tipS != null && tipT != null) {
            Vector3 ls = src.transform.InverseTransformPoint(tipS.position);
            Vector3 lt = tgt.transform.InverseTransformPoint(tipT.position);
            sb.AppendLine($"  кончик src=({ls.x:F3},{ls.y:F3},{ls.z:F3}) tgt=({lt.x:F3},{lt.y:F3},{lt.z:F3})");
        }
        Debug.Log(sb.ToString());
    }
}
