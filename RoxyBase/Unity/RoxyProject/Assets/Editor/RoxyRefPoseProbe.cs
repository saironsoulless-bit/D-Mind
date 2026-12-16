using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyRefPoseProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\ref_pose.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[REF] " + s); }

    [MenuItem("Roxy/Эталонная поза: ширина плеч + заморозка")]
    public static void Run()
    {
        R.Clear();
        L("# ЭТАЛОННАЯ ПОЗА (REF_A) " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        var ls = Find(root, "Left Shoulder"); var rs = Find(root, "Right Shoulder");
        float shoulderW = (ls != null && rs != null) ? Vector3.Distance(ls.position, rs.position) : 0f;
        var lh = Find(root, "Left leg"); var rh = Find(root, "Right leg");
        float hipW = (lh != null && rh != null) ? Mathf.Abs(lh.position.x - rh.position.x) : 0f;
        var lf = Find(root, "Left Foot"); var rf = Find(root, "Right Foot");
        float footW = (lf != null && rf != null) ? Mathf.Abs(lf.position.x - rf.position.x) : 0f;
        L($"ширина плеч (Left Shoulder - Right Shoulder): {shoulderW:F3} м");
        L($"ширина бёдер (Left leg - Right leg): {hipW:F3} м");
        L($"ширина стоп в позе покоя: {footW:F3} м");

        // Замороженная поза покоя с раздвинутыми до ширины плеч ногами
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        var bal = root.GetComponent<RoxyBalance>();
        bal.EnsureInit();
        bal.SetStanceWidth(Mathf.Max(0.25f, shoulderW));
        Physics.SyncTransforms();
        float footW2 = (lf != null && rf != null) ? Mathf.Abs(lf.position.x - rf.position.x) : 0f;
        L($"после SetStanceWidth({shoulderW:F3}): ширина стоп {footW2:F3} м");
        L($"таз высота {Find(root,"Hips").position.y:F3} м");

        L("");
        L("УГЛЫ СУСТАВОВ В ЭТАЛОННОЙ СТОЙКЕ (град, локальные от позы покоя):");
        foreach (var j in new[] { "Chest", "Neck", "Head", "Spine", "Hips" })
        {
            var t = Find(root, j);
            if (t == null) continue;
            Vector3 e = t.localRotation.eulerAngles;
            if (e.x > 180f) e.x -= 360f; if (e.y > 180f) e.y -= 360f; if (e.z > 180f) e.z -= 360f;
            L($"  {j,-6}: ({e.x:F1}, {e.y:F1}, {e.z:F1})");
        }
        L("");
        L("НЕЙТРАЛЬНАЯ СТОЙКА (REF_A = поза с раздвинутыми ногами, мышцы в позе покоя):");
        L("  Внимание: для стойки REF_A = нулевые локальные углы корпуса,");
        L("  меняется только ширина стойки (ноги), а ноги в трекинг НЕ входят.");

        // Проверка ragdoll: без сети (RelaxAll) тело должно осесть
        L("");
        L("=== ПРОВЕРКА RAGDOLL: мышцы RelaxAll (без сети) ===");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        bal.SetStanceWidth(0.25f);
        mus.RelaxAll();
        Physics.SyncTransforms();
        float y0 = Find(root,"Hips").position.y, tt = 0f;
        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f); Physics.SyncTransforms(); tt += 1f / 60f;
            if (Find(root,"Hips").position.y < y0 - 0.30f) break;
        }
        L($"  таз {y0:F3} -> {Find(root,"Hips").position.y:F3} за {tt:F2} с " +
          $"({(tt < 1.5f ? "OK: обмякает (рэгдолл)" : "FAIL: держится")})");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
