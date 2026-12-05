using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СРАВНЕНИЕ ДВУХ СЦЕНАРИЕВ В ОДНОМ ПРОЦЕССЕ.
///
/// RoxyStandCheck даёт 25%, RoxySingleProbe 21.9% — оба падают.
/// Но раньше приёмка давала 101%. Значит сломано что-то в СЦЕНЕ.
///
/// Проверяем состояние сцены: итерации решателя, приводы, коллайдеры.
/// </summary>
public static class RoxySceneStateProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/scene_state.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Состояние сцены")]
    public static void Run()
    {
        R.Clear();
        Line($"# СОСТОЯНИЕ СЦЕНЫ  {DateTime.Now:HH:mm:ss}");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        Line("");
        Line("=== РЕШАТЕЛЬ ===");
        Line($"  default solverIterations = {Physics.defaultSolverIterations}");
        Line($"  default velocityIterations = {Physics.defaultSolverVelocityIterations}");
        int it50 = 0, other = 0;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            if (rb.solverIterations >= 50) it50++; else other++;
        }
        Line($"  тел с iter>=50: {it50}, остальные: {other}");

        Line("");
        Line("=== ПРИВОДЫ (первые 6) ===");
        int n = 0;
        foreach (var m in mus.All)
        {
            var d = m.joint.slerpDrive;
            Line($"  {m.bone,-12} spring={d.positionSpring,8:F0} damper={d.positionDamper,6:F0} " +
                 $"maxF={d.maximumForce,7:F0} mode={m.joint.rotationDriveMode}");
            if (++n >= 6) break;
        }

        Line("");
        Line("=== КОЛЛАЙДЕРЫ СТОП ===");
        foreach (var nm in new[] { "Left Foot", "Right Foot" })
        {
            var t = Find(root, nm);
            if (t == null) continue;
            var cols = t.GetComponents<Collider>();
            int en = 0;
            foreach (var c in cols) if (c.enabled) en++;
            Line($"  {nm}: всего {cols.Length}, включено {en}");
        }

        Line("");
        Line("=== ДРАЙВЕР ===");
        var drv = root.GetComponent<RoxyDriver>();
        Line($"  RoxyDriver: {(drv == null ? "НЕТ" : (drv.enabled ? "есть, включён" : "есть, ВЫКЛЮЧЕН"))}");
        Line($"  Application.isBatchMode = {Application.isBatchMode}");

        Line("");
        Line("=== ПРОГОН: Step -> Simulate ===");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.weightLeft = 0.5f;
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        var hips = Find(root, "Hips");
        float h0 = hips.position.y;
        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i % 20 == 0)
                Line($"  кадр {i,3}: таз={100f * hips.position.y / h0:F0}% " +
                     $"наклон={bal.tiltFwdDeg,6:F1}° ЦМ.err={bal.comError * 100:F1} " +
                     $"вбок={bal.tiltSideDeg,6:F1}° дрейф={bal.driftX * 100,6:F1}см голL={bal.ankleCmdL,5:F1}° голR={bal.ankleCmdR,5:F1}°");
        }
        Line($"  ИТОГ: {100f * hips.position.y / h0:F0}%");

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