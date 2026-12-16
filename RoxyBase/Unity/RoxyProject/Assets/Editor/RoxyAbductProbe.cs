using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyAbductProbe
{
    const string Scene = "Assets/Scenes/StageStance_Measure.unity";
    const string Out = @"C:\SAIRON\RoxyBase\Docs\abduct_probe.log";
    static readonly StringBuilder R = new StringBuilder();

    [MenuItem("Roxy/Проверка раздвига (устоится 0.5 с)")]
    public static void Run()
    {
        R.Clear();
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        foreach (var ag in UnityEngine.Object.FindObjectsByType<RoxyStanceAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(ag);
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        mus.RestoreAll();
        bal.SetStanceWidth(0.25f);
        Physics.simulationMode = SimulationMode.Script;
        Physics.SyncTransforms();

        var lf = Find(root, "Left Foot"); var rf = Find(root, "Right Foot");
        var lk = Find(root, "Left Knee"); var rk = Find(root, "Right Knee");
        var ll = Find(root, "Left leg"); var rl = Find(root, "Right leg");
        var chest = Find(root, "Chest"); var hips = Find(root, "Hips");
        float shin0 = Vector3.Distance(lk.position, lf.position);
        float thigh0 = Vector3.Distance(ll.position, lk.position);

        foreach (var j in RoxyStanceAgent.AllJoints) mus.SetActivation(j, 1f);
        for (int i = 0; i < 30; i++) { mus.RestoreAll(); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        rig.SetFrozen(true); Physics.SyncTransforms();

        float shin1 = Vector3.Distance(lk.position, lf.position);
        float thigh1 = Vector3.Distance(ll.position, lk.position);
        Vector3 up = (chest.position - hips.position).normalized;
        float tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
        R.AppendLine("# REF-поза после 0.5 с устоивания (как в BC-плеере)");
        R.AppendLine($"  лодыжки (Foot): {Vector3.Distance(lf.position, rf.position):F3} м (в BC-плеере было ~0.309)");
        R.AppendLine($"  колени: {Mathf.Abs(lk.position.x - rk.position.x):F3} м");
        R.AppendLine($"  подошвы (Toe-Foot середина): {Mathf.Abs(((lf.position + Find(root,"Left Toe").position) * 0.5f).x - ((rf.position + Find(root,"Right Toe").position) * 0.5f).x):F3} м");
        R.AppendLine($"  голень L: {shin1:F3} (было {shin0:F3}), бедро L: {thigh1:F3} (было {thigh0:F3})");
        R.AppendLine($"  суставы целы: {((Mathf.Abs(shin1 - shin0) < 0.01f && Mathf.Abs(thigh1 - thigh0) < 0.01f ? "ДА" : "НЕТ"))}");
        R.AppendLine($"  наклон корпуса {tilt:F2}°, таз {hips.position.y:F3} м");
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
