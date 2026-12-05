using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗНАК БОКОВОГО НАКЛОНА БЕДРА.
///
/// hip_axis: бедро может наклоняться вбок ±45°, но привод управлял только
/// сагитталью. Добавили SetTarget2D с боковой осью — стойка всё равно
/// падает. Значит знак может быть неверным (регулятор валит сам).
///
/// Перебираем знак и величину, ищем работающий вариант.
/// </summary>
public static class RoxyHipSideSignProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hip_side_sign.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Знак бокового наклона")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЗНАК БОКОВОГО НАКЛОНА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("gain | damp | таз% | наклон вбок | дрейф X");

        foreach (var (g, d) in new[] {
            (1.6f, 0.35f),      // текущий
            (-1.6f, -0.35f),    // инвертированный
            (3.0f, 0.5f),
            (-3.0f, -0.5f),
            (6.0f, 1.0f),
            (-6.0f, -1.0f),
            (0f, 0f) })
        {
            var (pct, side, drift) = RunOne(g, d);
            Line($"{g,5:F1} | {d,5:F2} | {pct,4:F0} | {side,11:F1}° | {drift,7:F1}");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static (float pct, float side, float drift) RunOne(float gain, float damp)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.weightLeft = 0.5f;
        bal.hipSideGain = gain;
        bal.hipSideDamping = damp;
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        Vector3 p0 = hips.position;
        float h0 = p0.y;
        float maxSide = 0f;

        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            maxSide = Mathf.Max(maxSide, Mathf.Abs(bal.tiltSideDeg));
        }

        return (100f * hips.position.y / Mathf.Max(1e-4f, h0),
                maxSide, (hips.position.x - p0.x) * 100f);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}