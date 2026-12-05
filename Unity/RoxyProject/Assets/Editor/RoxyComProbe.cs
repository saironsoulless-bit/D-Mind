using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 27: почему ЦМ смещён на 29 см, хотя кукла стоит.
/// Смотрим траекторию и куда именно уходит ЦМ.
/// </summary>
public static class RoxyComProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/com_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест ЦМ")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЕСТ ЦМ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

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
        rig.SetFrozen(false);

        float h0 = hips.position.y;
        Line("");
        Line("  t | таз Y | таз X | таз Z | ЦМ X | ЦМ Z | опора X | опора Z | наклон вп | наклон вб | ЦМ.err");

        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();

            if (i % 60 == 0)
                Line($"{i / 60f,4:F1} | {hips.position.y:F3} | {hips.position.x:F3} | {hips.position.z:F3} | " +
                     $"{bal.com.x:F3} | {bal.com.z:F3} | {bal.supportCenter.x:F3} | {bal.supportCenter.z:F3} | " +
                     $"{bal.tiltFwdDeg,6:F1}° | {bal.tiltSideDeg,6:F1}° | {bal.comError * 100,5:F1} см");
        }

        Line("");
        Line($"ИТОГ: таз={100f * hips.position.y / h0:F0}% ЦМ.err={bal.comError * 100:F1} см");

        // ---------- куда уходит ЦМ: вперёд или вбок? ----------
        Line("");
        Line("=== РАЗЛОЖЕНИЕ ОШИБКИ ===");
        float dx = bal.com.x - bal.supportCenter.x;
        float dz = bal.com.z - bal.supportCenter.z;
        Line($"  ЦМ - опора: X={dx * 100:F1} см, Z={dz * 100:F1} см");
        Line($"  |X|={Mathf.Abs(dx) * 100:F1} см (вбок), |Z|={Mathf.Abs(dz) * 100:F1} см (вперёд/назад)");
        if (Mathf.Abs(dx) > Mathf.Abs(dz))
            Line("  => проблема ВБОК (боковое равновесие)");
        else
            Line("  => проблема ВПЕРЁД/НАЗАД (сагиттальное равновесие)");

        // ---------- где стопы ----------
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        Line($"  стопа L: X={lf.position.x:F3} Z={lf.position.z:F3} Y={lf.position.y:F3}");
        Line($"  стопа R: X={rf.position.x:F3} Z={rf.position.z:F3} Y={rf.position.y:F3}");
        Line($"  ширина стойки факт: {Mathf.Abs(rf.position.x - lf.position.x) * 100:F1} см");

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