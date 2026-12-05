using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ЛОМАЕТСЯ НА 2-й СЕКУНДЕ.
///
/// Все ширины держатся ~100% до кадра 120, потом срыв. Значит стартовая
/// устойчивость есть, а регулятор постепенно раскачивает систему.
///
/// Смотрим команды и наклон покадрово в зоне срыва (кадры 60-200).
/// </summary>
public static class RoxyCollapseProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/collapse.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Момент срыва")]
    public static void Run()
    {
        R.Clear();
        Line($"# МОМЕНТ СРЫВА  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");

        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        float f0L = lf.position.y, f0R = rf.position.y;

        Line("");
        Line("кадр | таз% | накл | накл.скор | ЦМ.err | ЦМ.скор | голL | голR | момент | подъёмL | подъёмR");

        for (int i = 0; i < 240; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();

            if (i % 10 == 0)
                Line($"{i,4} | {100f * hips.position.y / h0,4:F0} | {bal.tiltFwdDeg,5:F1}° | " +
                     $"{bal.tiltRateDeg,7:F1}°/с | {bal.comError * 100,5:F1} | " +
                     $"{bal.comVelocity.magnitude * 100,6:F1} | {bal.ankleCmdL,5:F1}° | {bal.ankleCmdR,5:F1}° | " +
                     $"{bal.appliedTorque,6:F0} | {(lf.position.y - f0L) * 100,5:F1} | {(rf.position.y - f0R) * 100,5:F1}");
        }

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