using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ УЗКАЯ СТОЙКА ПАДАЕТ.
///
/// Приёмка: ширина 0.10 и 0.17 падают, 0.30 держится. Странно — узкая стойка
/// должна быть даже устойчивее в сагиттали, если стопы под ЦМ.
///
/// Смотрим, что реально происходит: двигаются ли стопы, как меняется ЦМ.
/// </summary>
public static class RoxyStanceWidthProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/stance_width.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Ширина стойки")]
    public static void Run()
    {
        R.Clear();
        Line($"# ШИРИНА СТОЙКИ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        foreach (float w in new[] { 0.10f, 0.17f, 0.30f })
            Trace(w);

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Trace(float targetWidth)
    {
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

        // свести стопы к нужной ширине ДО старта
        float curW = Mathf.Abs(rf.position.x - lf.position.x);
        float shift = (curW - targetWidth) * 0.5f;
        if (shift > 0.001f)
        {
            lf.position += Vector3.right * shift;
            rf.position += Vector3.right * -shift;
            Physics.SyncTransforms();
        }
        float actualW = Mathf.Abs(rf.position.x - lf.position.x);

        float h0 = hips.position.y;
        Line("");
        Line($"=== ширина {targetWidth:F2} м (факт {actualW:F3} м) ===");
        Line("кадр | таз% | ЦМ.err | наклон | стопаL X | стопаR X | ширина");

        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();

            if (i % 60 == 0 || i == 30)
                Line($"{i,4} | {100f * hips.position.y / h0,4:F0} | {bal.comError * 100,6:F1} | " +
                     $"{bal.tiltFwdDeg,6:F1}° | {lf.position.x,8:F3} | {rf.position.x,8:F3} | " +
                     $"{Mathf.Abs(rf.position.x - lf.position.x),6:F3}");
        }
        Line($"ИТОГ: таз {100f * hips.position.y / h0:F0}%");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}