using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ДЕЛАЕТ СТОЙКУ УСТОЙЧИВОЙ.
///
/// Разброс 20% / 98% при одном коде — физика на грани. Ищем параметр,
/// который делает результат стабильным, а не лотереей.
///
/// Гипотеза: 15 отдельных сфер подошвы дают 15 контактов, и решатель
/// «переливает» импульс между ними. Одна широкая опора стабильнее.
/// </summary>
public static class RoxyStabilityProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/stability_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Устойчивость стойки")]
    public static void Run()
    {
        R.Clear();
        Line($"# УСТОЙЧИВОСТЬ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("вариант | п1 | п2 | п3 | п4 | п5 | сред | мин | макс");

        Try("как есть", null);
        Try("angDamp 3", (rig, mus, bal) =>
        {
            foreach (var rb in rig.bodies) if (rb != null) rb.angularDamping = 3f;
        });
        Try("angDamp 3 + linDamp 0.5", (rig, mus, bal) =>
        {
            foreach (var rb in rig.bodies) if (rb != null) { rb.angularDamping = 3f; rb.linearDamping = 0.5f; }
        });
        Try("solverIter 24", (rig, mus, bal) =>
        {
            foreach (var rb in rig.bodies) if (rb != null) { rb.solverIterations = 24; rb.solverVelocityIterations = 8; }
        });
        Try("angDamp 3 + solver 24", (rig, mus, bal) =>
        {
            foreach (var rb in rig.bodies) if (rb != null)
            { rb.angularDamping = 3f; rb.solverIterations = 24; rb.solverVelocityIterations = 8; }
        });
        Try("fixedDeltaTime 1/120", (rig, mus, bal) =>
        {
            Time.fixedDeltaTime = 1f / 120f;
        });

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Try(string label, Action<RagdollRig, RoxyMuscles, RoxyBalance> setup)
    {
        var res = new float[5];
        for (int k = 0; k < 5; k++)
            res[k] = RunOnce(setup);

        float sum = 0f, mn = 999f, mx = -999f;
        foreach (var v in res) { sum += v; mn = Mathf.Min(mn, v); mx = Mathf.Max(mx, v); }
        Line($"{label,-26} | {res[0],3:F0} | {res[1],3:F0} | {res[2],3:F0} | {res[3],3:F0} | {res[4],3:F0} | " +
             $"{sum / 5f,4:F0} | {mn,4:F0} | {mx,4:F0}");
    }

    static float RunOnce(Action<RagdollRig, RoxyMuscles, RoxyBalance> setup)
    {
        Time.fixedDeltaTime = 1f / 60f;
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        setup?.Invoke(rig, mus, bal);

        rig.SetFrozen(true);
        bal.enabledBalance = false;
        bal.useDirectTorque = false;
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        for (int i = 0; i < 600; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            bal.Step(1f / 60f);
        }
        return 100f * hips.position.y / Mathf.Max(1e-4f, h0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}