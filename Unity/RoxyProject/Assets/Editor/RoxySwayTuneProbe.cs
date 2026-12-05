using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТОЧНЫЙ ПОДБОР ПРОТИВ КОЛЕБАНИЯ.
///
/// sway_probe: снижение tiltGain втрое даёт 100% стойки и колебание
/// 22.6 мм/с вместо 70.9. maxAnkleDeg=8° даёт 23.1 мм/с при ЦМ 1.1 см.
///
/// Перебираем сетку вокруг этих значений, ищем одновременно:
///   • стойка 100%
///   • ЦМ < 4 см
///   • колебание 3..15 мм/с (человеческая норма)
/// </summary>
public static class RoxySwayTuneProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/sway_tune.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Точный подбор колебания")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТОЧНЫЙ ПОДБОР  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("tiltGain | ankle° | maxTq | таз% | ЦМ.err | колеб | наклон");

        foreach (var (tg, ankle, tq) in new[] {
            (180f, 14f, 500f),
            (180f, 8f, 500f),
            (120f, 8f, 500f),
            (120f, 6f, 500f),
            (80f, 8f, 500f),
            (80f, 6f, 400f),
            (60f, 6f, 400f),
            (60f, 5f, 300f),
            (40f, 5f, 300f),
            (180f, 10f, 500f) })
        {
            var (pct, comErr, sway, tilt) = RunOne(tg, ankle, tq);
            Line($"{tg,8:F0} | {ankle,6:F0} | {tq,5:F0} | {pct,5:F0} | {comErr * 100,5:F1} | " +
                 $"{sway,6:F1} | {tilt,5:F1}°");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static (float pct, float comErr, float sway, float tilt) RunOne(
        float tiltGain, float maxAnkle, float maxTq)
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
        bal.tiltGain = tiltGain;
        bal.maxAnkleDeg = maxAnkle;
        bal.maxTorque = maxTq;
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        float path = 0f, maxTilt = 0f;
        Vector3 prev = Vector3.zero;
        bool hasPrev = false;

        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();

            if (i > 60)
            {
                if (hasPrev) { Vector3 d = bal.com - prev; d.y = 0f; path += d.magnitude; }
                prev = bal.com; hasPrev = true;
            }
            maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
        }

        return (100f * hips.position.y / Mathf.Max(1e-4f, h0),
                bal.comError, path / 9f * 1000f, maxTilt);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}