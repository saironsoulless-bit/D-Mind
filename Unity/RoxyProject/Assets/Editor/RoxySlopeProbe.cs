using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТОЙКА НА НАКЛОНЕ (с контролем).
///
/// Прошлый замер показал падение даже при 0° — значит тест был неверным.
/// Здесь сначала идёт КОНТРОЛЬ на ровном полу с точной копией рабочей
/// настройки из приёмки (она даёт 100%). Если контроль не держится —
/// виноват тест, а не наклон.
/// </summary>
public static class RoxySlopeProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/slope_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Наклон")]
    public static void Run()
    {
        R.Clear();
        Line($"# СТОЙКА НА НАКЛОНЕ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("угол | ось | таз% | ЦМ.err | наклон | съезд см | держится");

        // КОНТРОЛЬ: ровный пол, точная копия рабочей настройки
        RunOne(0f, 0, "ровно");

        foreach (float deg in new[] { 5f, 10f, 15f, 20f })
        {
            RunOne(deg, 0, "вперёд");
            RunOne(deg, 2, "вбок");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void RunOne(float deg, int axis, string name)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        // наклонить пол
        var floor = GameObject.Find("Floor");
        if (floor != null)
        {
            Vector3 e = axis == 0 ? new Vector3(deg, 0f, 0f) : new Vector3(0f, 0f, deg);
            floor.transform.rotation = Quaternion.Euler(e);
            Physics.SyncTransforms();
        }

        // точная копия рабочей настройки из приёмки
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

        Vector3 p0 = hips.position;
        float h0 = p0.y;
        float maxTilt = 0f;

        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
        }

        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        float slide = new Vector2(hips.position.x - p0.x, hips.position.z - p0.z).magnitude;
        bool ok = pct > 85f && bal.comError < 0.06f;

        Line($"{deg,4:F0}° | {name,-6} | {pct,4:F0} | {bal.comError * 100,5:F1} | " +
             $"{maxTilt,5:F1}° | {slide * 100,6:F1} | {(ok ? "ДА" : "нет")}");

        if (floor != null) floor.transform.rotation = Quaternion.identity;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}