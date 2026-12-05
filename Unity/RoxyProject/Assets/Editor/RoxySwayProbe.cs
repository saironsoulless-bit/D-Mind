using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ИСТОЧНИК КОЛЕБАНИЯ.
///
/// Стойка держится 101% и ЦМ в 1.6 см, но колебание 70 мм/с при норме 3-15.
/// Кукла «дрожит» на месте. Ищем источник: регулятор, мышцы, или контакты.
///
/// Проверяем:
///   A. как есть
///   B. без прямого момента
///   C. без голеностопа (только мышцы)
///   D. только мышцы, баланс выключен
///   E. выше демпфер
/// </summary>
public static class RoxySwayProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/sway_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Источник колебания")]
    public static void Run()
    {
        R.Clear();
        Line($"# ИСТОЧНИК КОЛЕБАНИЯ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("вариант | таз% | ЦМ.err | колебание мм/с | макс наклон");

        Try("A. как есть", (bal) => { });

        Try("B. без прямого момента", (bal) => { bal.useDirectTorque = false; });

        Try("C. голеностоп 0", (bal) => { bal.ankleGain = 0f; });

        Try("D. баланс ВЫКЛ", (bal) => { bal.enabledBalance = false; });

        Try("E. kp/kd x3", (bal) => { bal.kp *= 3f; bal.kd *= 3f; });

        Try("F. tiltGain x0.3", (bal) => { bal.tiltGain *= 0.3f; });

        Try("G. maxAnkle 8°", (bal) => { bal.maxAnkleDeg = 8f; });

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Try(string label, Action<RoxyBalance> setup)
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
        bal.ResetState();
        mus.PrepareForStance();
        setup(bal);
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
                if (hasPrev)
                {
                    Vector3 d = bal.com - prev;
                    d.y = 0f;
                    path += d.magnitude;
                }
                prev = bal.com;
                hasPrev = true;
            }
            maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
        }

        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        float sway = path / 9f * 1000f;   // мм/с
        Line($"{label,-26} | {pct,5:F0} | {bal.comError * 100,5:F1} | {sway,7:F1} | {maxTilt,6:F1}°");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}