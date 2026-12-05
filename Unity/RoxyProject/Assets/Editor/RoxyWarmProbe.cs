using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 28: сколько шагов прогрева нужно решателю.
/// </summary>
public static class RoxyWarmProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/warm_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест прогрева")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЕСТ ПРОГРЕВА  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        float Test(int warmSteps, bool relaxFirst)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = GameObject.Find("ROXY_MASTER");
            var rig = root.GetComponent<RagdollRig>();
            var mus = root.GetComponent<RoxyMuscles>();
            var bal = root.GetComponent<RoxyBalance>();
            rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
            var hips = Find(root, "Hips");

            rig.ResetPose();
            mus.PrepareForStance();
            bal.enabledBalance = true;
            bal.weightLeft = 0.5f;
            bal.ResetState();
            rig.SetFrozen(false);   // внутри есть WarmUpSolver(24)

            // дополнительный прогрев
            for (int i = 0; i < warmSteps; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            foreach (var rb in rig.bodies)
                if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            rig.ResetPose();
            rig.SetFrozen(false);
            bal.ResetState();
            Physics.SyncTransforms();

            float h0 = hips.position.y;
            for (int i = 0; i < 600; i++)
            {
                bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            return 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        }

        Line("");
        Line("=== ДОПОЛНИТЕЛЬНЫЙ ПРОГРЕВ (после SetFrozen) ===");
        foreach (int n in new[] { 0, 30, 60, 120, 240 })
        {
            float pct = Test(n, false);
            Line($"  прогрев {n,3} шагов: {pct,4:F0}%");
        }

        Line("");
        Line("=== С ПРЕДВАРИТЕЛЬНЫМ RelaxAll ===");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var r2 = GameObject.Find("ROXY_MASTER");
        var rig2 = r2.GetComponent<RagdollRig>();
        var mus2 = r2.GetComponent<RoxyMuscles>();
        var bal2 = r2.GetComponent<RoxyBalance>();
        rig2.EnsureInit(); mus2.EnsureInit(); bal2.EnsureInit();
        var h2 = Find(r2, "Hips");

        // «разогрев»: расслабить, дать упасть, потом восстановить
        rig2.SetFrozen(false);
        mus2.RelaxAll();
        for (int i = 0; i < 120; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Line($"  после расслабления: таз Y={h2.position.y:F3}");

        rig2.ResetPose();
        mus2.PrepareForStance();
        bal2.enabledBalance = true;
        bal2.weightLeft = 0.5f;
        bal2.ResetState();
        rig2.SetFrozen(false);

        float hh = h2.position.y;
        for (int i = 0; i < 600; i++)
        {
            bal2.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        Line($"  ИТОГ после «разогрева падением»: {100f * h2.position.y / hh:F0}%");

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