using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
public static class TailMulti {
    public static void Run() {
        var clipNames = new[]{"W_Roxy_Idle_LOOP","W_Roxy_Walk_LOOP","W_Roxy_Run_LOOP"};
        var sb = new StringBuilder();
        foreach (var cn in clipNames) {
            var tc = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Roxy/Animations/WolfMaster/" + cn + ".anim");
            if (tc == null) { sb.AppendLine($"[TM] нет {cn}"); continue; }
            var tgt = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Model/T-Pose.fbx"));
            tc.SampleAnimation(tgt, tc.length * 0.5f);
            Physics.SyncTransforms();
            var a = tgt.GetComponentsInChildren<Transform>();
            var p1 = a.FirstOrDefault(x => x.name.StartsWith("Tail 5"));
            var p2 = a.FirstOrDefault(x => x.name.StartsWith("TailF_jnt"));
            var p3 = a.FirstOrDefault(x => x.name.StartsWith("TailEND_jnt"));
            if (p1!=null && p2!=null && p3!=null) {
                float a1 = Vector3.Angle((p2.position-p1.position).normalized, Vector3.up);
                float a2 = Vector3.Angle((p3.position-p2.position).normalized, Vector3.up);
                sb.AppendLine($"[TM] {cn}: Tail5->F угол от вертикали={a1:F0}°, F->END={a2:F0}°, длина F-END={Vector3.Distance(p2.position,p3.position):F3}");
            } else sb.AppendLine($"[TM] {cn}: кости не найдены");
            Object.DestroyImmediate(tgt);
        }
        Debug.Log(sb.ToString());
    }
}
