using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 24: восстанавливается ли привод после RelaxAll.
/// Приёмка сначала расслабляет мышцы (контроль падения), потом RestoreAll.
/// Если драйв не восстанавливается полностью — стойка ломается.
/// </summary>
public static class RoxyRelaxProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/relax_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест RelaxAll")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЕСТ RelaxAll  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        float Run(string label, int frames)
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            Physics.SyncTransforms();
            float h0 = hips.position.y;
            for (int i = 0; i < frames; i++)
            {
                bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
            Line($"  {label,-48}: {pct,4:F0}%");
            return pct;
        }

        // ---- A. чистый старт ----
        Line("");
        Line("=== A. БЕЗ RelaxAll ===");
        mus.RestoreAll();
        bal.enabledBalance = true;
        bal.ResetState();
        foreach (var m in mus.All) m.joint.targetRotation = Quaternion.identity;
        Run("чистый старт", 600);

        // ---- B. после RelaxAll + RestoreAll ----
        Line("");
        Line("=== B. ПОСЛЕ RelaxAll + RestoreAll ===");
        mus.RelaxAll();
        Line($"  после RelaxAll: spring={mus.All.GetEnumerator().Current}");
        foreach (var m in mus.All)
        {
            var d = m.joint.slerpDrive;
            Line($"    {m.bone,-12}: spring={d.positionSpring:F0} maxF={d.maximumForce:F0}");
            break;
        }
        mus.RestoreAll();
        foreach (var m in mus.All)
        {
            var d = m.joint.slerpDrive;
            Line($"    после Restore {m.bone,-12}: spring={d.positionSpring:F0} maxF={d.maximumForce:F0}");
            break;
        }
        bal.enabledBalance = true;
        bal.ResetState();
        foreach (var m in mus.All) m.joint.targetRotation = Quaternion.identity;
        Run("после RelaxAll+RestoreAll", 600);

        // ---- C. проверить все приводы ----
        Line("");
        Line("=== C. ВСЕ ПРИВОДЫ ПОСЛЕ RestoreAll ===");
        int zero = 0;
        foreach (var m in mus.All)
        {
            var d = m.joint.slerpDrive;
            if (d.positionSpring < 1f || d.maximumForce < 1f) zero++;
        }
        Line($"  приводов с нулевой силой: {zero} из {mus.Count}");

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