using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 22: почему base_probe даёт 91%, а standing_check 18%.
/// Один и тот же сценарий, разные порядки вызовов.
/// </summary>
public static class RoxyOrderProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/order_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест порядка вызовов")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОРЯДОК ВЫЗОВОВ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        float Run(string label, bool callStep, bool enableBal, int frames)
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = enableBal;
            foreach (var m in mus.All) mus.SetTarget(m.bone, 0f);
            Physics.SyncTransforms();

            float h0 = hips.position.y;
            for (int i = 0; i < frames; i++)
            {
                if (callStep) bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
            Line($"  {label,-46}: {pct,4:F0}%  наклон={bal.tiltFwdDeg,7:F1}°");
            return pct;
        }

        Line("");
        Line("=== 2 СЕКУНДЫ ===");
        Run("без Step вообще", false, false, 120);
        Run("Step, bal выключен", true, false, 120);
        Run("Step, bal включён", true, true, 120);

        Line("");
        Line("=== 10 СЕКУНД ===");
        Run("без Step вообще", false, false, 600);
        Run("Step, bal выключен", true, false, 600);
        Run("Step, bal включён", true, true, 600);

        Line("");
        Line("=== ПРОВЕРКА: портит ли Step сам по себе ===");
        // Step только читает, но меняет _prevCom. Проверим без SetTarget.
        rig.ResetPose();
        rig.SetFrozen(false);
        mus.RestoreAll();
        bal.enabledBalance = false;
        Physics.SyncTransforms();
        float hh = hips.position.y;
        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        Line($"  без SetTarget, со Step: {100f * hips.position.y / hh:F0}%");

        Physics.simulationMode = SimulationMode.FixedUpdate;

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}