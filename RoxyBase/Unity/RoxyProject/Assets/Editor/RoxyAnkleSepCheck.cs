using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyAnkleSepCheck
{
    const string Out = @"C:\SAIRON\RoxyBase\Docs\ankle_sep.log";
    static readonly StringBuilder R = new StringBuilder();
    [MenuItem("Roxy/Замер лодыжек в сценах")]
    public static void Run()
    {
        R.Clear();
        foreach (var sc in new[] { "Assets/Scenes/Stage15_Ragdoll.unity", "Assets/Scenes/StageStance_Measure.unity", "Assets/Scenes/StageStance_Train.unity" })
        {
            if (!File.Exists(sc)) { R.AppendLine(sc + " нет"); continue; }
            EditorSceneManager.OpenScene(sc, OpenSceneMode.Single);
            var root = GameObject.Find("ROXY_MASTER");
            if (root == null) { R.AppendLine(sc + ": нет ROXY_MASTER"); continue; }
            var rig = root.GetComponent<RagdollRig>(); rig.EnsureInit();
            var lf = Find(root, "Left Foot"); var rf = Find(root, "Right Foot");
            var lk = Find(root, "Left Knee"); var rk = Find(root, "Right Knee");
            var ll = Find(root, "Left leg"); var rl = Find(root, "Right leg");
            R.AppendLine($"{Path.GetFileName(sc)}:");
            R.AppendLine($"  лодыжки {Vector3.Distance(lf.position, rf.position):F3} м; колени {Vector3.Distance(lk.position, rk.position):F3} м; бёдра {Vector3.Distance(ll.position, rl.position):F3} м");
            R.AppendLine($"  голень L {Vector3.Distance(lk.position, lf.position):F3}, бедро L {Vector3.Distance(ll.position, lk.position):F3}");
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Out));
        File.WriteAllText(Out, R.ToString());
        EditorApplication.Exit(0);
    }
    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
