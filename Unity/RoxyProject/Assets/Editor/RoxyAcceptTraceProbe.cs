using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТОЧНАЯ КОПИЯ ПРИЁМКИ, НО С ТРАССИРОВКОЙ.
///
/// Приёмка даёт 33.6%, а RoxySingleProbe 99.8% при тех же параметрах.
/// Здесь повторяем приёмку ШАГ В ШАГ и печатаем, где расходится.
/// </summary>
public static class RoxyAcceptTraceProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/accept_trace.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Трассировка приёмки")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТРАССИРОВКА ПРИЁМКИ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        // === ШАГ 1: контроль падения (как в приёмке) ===
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        float h0 = hips.position.y;
        for (int i = 0; i < 180; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Line($"после контроля: таз упал на {h0 - hips.position.y:F3} м");

        // === ШАГ 2: перезагрузка сцены (как в приёмке) ===
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        hips = Find(root, "Hips");

        // === ШАГ 3: настройка (как в приёмке) ===
        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.weightLeft = 0.5f;
        bal.hipSideGain = -1.6f;
        bal.hipSideDamping = -0.35f;
        bal.SetStanceWidth(0.17f);
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);

        Line($"параметры: hipSide={bal.hipSideGain} hipSideDamp={bal.hipSideDamping} " +
             $"tiltGain={bal.tiltGain} maxAnkle={bal.maxAnkleDeg} maxTq={bal.maxTorque}");

        // === ШАГ 4: прогон с трассировкой ===
        float hs = hips.position.y;
        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i % 30 == 0)
                Line($"  к{i,3}: таз={100f * hips.position.y / hs:F0}% накл={bal.tiltFwdDeg,6:F1}° " +
                     $"вбок={bal.tiltSideDeg,6:F1}° ЦМ.err={bal.comError * 100,5:F1}");
        }
        Line($"ИТОГ приёмки: {100f * hips.position.y / hs:F0}%");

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