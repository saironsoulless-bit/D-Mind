using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// БОКОВАЯ УСТОЙЧИВОСТЬ ПРОТИВ ШИРИНЫ СТОЙКИ.
///
/// Кукла заваливается ВБОК (tiltSide 0 -> 56°), потому что в скелете нет
/// сустава, который качает ногу вбок: голеностоп вращается вокруг
/// сагиттальной оси, и команда aSide на него не влияет.
///
/// Проверяем, при какой ширине стойки боковая устойчивость появляется
/// пассивно — тогда достаточно держать такую ширину.
/// </summary>
public static class RoxyLateralProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/lateral.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Боковая устойчивость")]
    public static void Run()
    {
        R.Clear();
        Line($"# БОКОВАЯ УСТОЙЧИВОСТЬ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("ширина | таз% | наклон вбок макс | дрейф X | держится");

        foreach (float w in new[] { 0.17f, 0.25f, 0.30f, 0.35f, 0.40f })
            RunOne(w);

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void RunOne(float width)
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

        // поставить стопы на нужную ширину ДО снятия фиксатора
        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.weightLeft = 0.5f;
        bal.ResetState();
        mus.PrepareForStance();

        float half = width * 0.5f;
        var lp = lf.position; lp.x = -half; lf.position = lp;
        var rp = rf.position; rp.x = half; rf.position = rp;
        Physics.SyncTransforms();

        rig.SetFrozen(false);
        bal.ResetState();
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

        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        float drift = (hips.position.x - p0.x) * 100f;
        bool ok = pct > 85f;

        Line($"{width,6:F2} | {pct,4:F0} | {maxSide,16:F1}° | {drift,7:F1} | {(ok ? "ДА" : "нет")}");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}