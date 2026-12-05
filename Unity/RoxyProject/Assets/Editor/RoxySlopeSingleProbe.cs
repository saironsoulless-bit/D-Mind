using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ОДИН ЗАМЕР НАКЛОНА — ОДИН ПРОЦЕСС.
///
/// Стойка на ровном полу воспроизводится только в чистом процессе
/// (RoxySingleProbe: 4/4 прогона = 99.8%). В одной сессии состояние физики
/// накапливается, и результаты скачут.
///
/// Поэтому наклон тоже меряем отдельными процессами: угол задаётся
/// аргументом командной строки.
/// </summary>
public static class RoxySlopeSingleProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";

    [MenuItem("Roxy/Наклон (один процесс)")]
    public static void Run()
    {
        float deg = ArgF("-deg", 0f);
        int axis = (int)ArgF("-axis", 0f);

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        // наклонить пол
        var floor = GameObject.Find("Floor");
        if (floor != null && deg > 0.01f)
        {
            Vector3 e = axis == 0 ? new Vector3(deg, 0f, 0f) : new Vector3(0f, 0f, deg);
            floor.transform.rotation = Quaternion.Euler(e);
            Physics.SyncTransforms();
        }

        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.weightLeft = 0.5f;
        bal.hipSideGain = -1.6f;
        bal.hipSideDamping = -0.35f;
        bal.SetStanceWidth(0.17f);
        bal.MeasureGroundTilt();
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        Vector3 p0 = hips.position;
        float h0 = p0.y;
        float maxTilt = 0f, maxSide = 0f;

        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
            maxSide = Mathf.Max(maxSide, Mathf.Abs(bal.tiltSideDeg));
        }

        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        float slide = new Vector2(hips.position.x - p0.x, hips.position.z - p0.z).magnitude * 100f;
        string ax = axis == 0 ? "вперёд" : "вбок";

        string line = $"угол={deg:F0}° ({ax}) | таз={pct:F1}% ЦМ={bal.comError * 100:F1}см " +
                      $"накл={maxTilt:F1}° вбок={maxSide:F1}° съезд={slide:F1}см";
        Debug.Log("[SLOPE] " + line);

        Directory.CreateDirectory("C:/SAIRON/Roxy/Docs");
        File.AppendAllText("C:/SAIRON/Roxy/Docs/slope_single.log", line + "\n");

        Physics.simulationMode = SimulationMode.FixedUpdate;
        EditorApplication.Exit(0);
    }

    static float ArgF(string name, float def)
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++)
            if (a[i] == name && float.TryParse(a[i + 1],
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var v)) return v;
        return def;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}