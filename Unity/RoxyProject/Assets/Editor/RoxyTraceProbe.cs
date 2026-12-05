using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 25: точная трассировка подготовки мышц.
/// </summary>
public static class RoxyTraceProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/trace_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Трассировка")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТРАССИРОВКА  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        void Dump(string label)
        {
            var m = mus.All.GetEnumerator();
            if (!m.MoveNext()) { Line($"  {label}: нет мышц"); return; }
            var j = m.Current.joint;
            var d = j.slerpDrive;
            Line($"  {label,-32}: mode={j.rotationDriveMode} spring={d.positionSpring:F0} " +
                 $"maxF={d.maximumForce:F0} target={j.targetRotation.eulerAngles}");
        }

        Line("");
        Line("=== ПОСЛЕДОВАТЕЛЬНОСТЬ КАК В ПРИЁМКЕ ===");
        Dump("начало");

        mus.RelaxAll();
        Dump("после RelaxAll (контроль)");

        // контроль падения 180 кадров
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        for (int i = 0; i < 180; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Dump("после падения 3 с");

        rig.ResetPose();
        Dump("после ResetPose");

        rig.SetFrozen(false);
        Dump("после SetFrozen(false)");

        bal.enabledBalance = true;
        bal.weightLeft = 0.5f;
        bal.ResetState();
        Dump("после ResetState");

        foreach (var mm in mus.All) mm.joint.targetRotation = Quaternion.identity;
        Dump("после SetTarget identity");

        // ---------- прогон ----------
        float h0 = hips.position.y;
        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i == 60 || i == 180 || i == 600)
                Line($"  кадр {i,4}: таз={100f * hips.position.y / h0:F0}% " +
                     $"наклон={bal.tiltFwdDeg:F1}° ЦМ.err={bal.comError * 100:F1} см");
        }
        Line($"  ИТОГ: {100f * hips.position.y / h0:F0}%");

        // ---------- теперь с явным PrepareForStance ПЕРЕД ----------
        Line("");
        Line("=== С ЯВНЫМ PrepareForStance ПЕРЕД ПРОГОНОМ ===");
        rig.ResetPose();
        rig.SetFrozen(false);
        mus.PrepareForStance();
        bal.enabledBalance = true;
        bal.ResetState();
        foreach (var mm in mus.All) mm.joint.targetRotation = Quaternion.identity;
        Dump("после PrepareForStance");

        float h1 = hips.position.y;
        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        Line($"  ИТОГ: {100f * hips.position.y / h1:F0}%");

        // ---------- E. точная копия приёмки с трассировкой ----------
        Line("");
        Line("=== E. ТОЧНАЯ КОПИЯ ПРИЁМКИ ===");
        // контроль
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        for (int i = 0; i < 180; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Line($"  после контроля: таз Y={hips.position.y:F3}");
        Dump("после контроля");

        // теперь «с мышцами» как в приёмке
        rig.ResetPose();
        Line($"  после ResetPose: таз Y={hips.position.y:F3}");
        Dump("после ResetPose");
        mus.PrepareForStance();
        bal.enabledBalance = true;
        bal.weightLeft = 0.5f;
        bal.ResetState();
        rig.SetFrozen(false);
        Line($"  после SetFrozen(false): таз Y={hips.position.y:F3}");
        Dump("после SetFrozen(false)");
        bal.ResetState();
        Physics.SyncTransforms();

        float h2 = hips.position.y;
        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i == 60) Line($"  кадр 60: таз={100f * hips.position.y / h2:F0}% наклон={bal.tiltFwdDeg:F1}°");
        }
        Line($"  ИТОГ: {100f * hips.position.y / h2:F0}%");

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