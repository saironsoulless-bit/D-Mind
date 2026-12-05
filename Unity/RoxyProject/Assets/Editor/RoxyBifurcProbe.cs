using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ОТЛИЧАЕТ УСПЕШНЫЙ ПРОГОН ОТ НЕУДАЧНОГО.
///
/// Результат бистабилен: либо ~21%, либо ~98%. Записываем траекторию
/// обоих случаев и сравниваем первые кадры, чтобы найти расхождение.
/// </summary>
public static class RoxyBifurcProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/bifurc.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Бифуркация")]
    public static void Run()
    {
        R.Clear();
        Line($"# БИФУРКАЦИЯ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var traces = new List<(float pct, List<string> lines)>();

        for (int k = 0; k < 8; k++)
        {
            var lines = new List<string>();
            float pct = RunOnce(lines);
            traces.Add((pct, lines));
        }

        // найти успешный и неудачный
        (float pct, List<string> lines) ok = (0f, null), bad = (0f, null);
        foreach (var t in traces)
        {
            if (t.pct > 80f && ok.lines == null) ok = t;
            if (t.pct < 40f && bad.lines == null) bad = t;
        }

        Line("");
        Line($"успешных: {traces.FindAll(t => t.pct > 80f).Count} из {traces.Count}");

        if (ok.lines != null)
        {
            Line("");
            Line("=== УСПЕШНЫЙ ПРОГОН (" + ok.pct.ToString("F0") + "%) ===");
            foreach (var s in ok.lines) Line(s);
        }
        if (bad.lines != null)
        {
            Line("");
            Line("=== НЕУДАЧНЫЙ ПРОГОН (" + bad.pct.ToString("F0") + "%) ===");
            foreach (var s in bad.lines) Line(s);
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float RunOnce(List<string> trace)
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

            if (i < 40 || i % 60 == 0)
                trace.Add($"  к{i,3}: таз={hips.position.y:F4} " +
                          $"L=({lf.position.x:F4},{lf.position.y:F4},{lf.position.z:F4}) " +
                          $"R=({rf.position.x:F4},{rf.position.y:F4},{rf.position.z:F4}) " +
                          $"накл={bal.tiltFwdDeg,6:F2}° ЦМ.z={bal.com.z,6:F4}");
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