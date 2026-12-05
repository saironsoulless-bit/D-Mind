using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РУЧНОЙ ШАГ ПРОТИВ FixedUpdate.
///
/// В тесте стойка держится 101% при Physics.simulationMode = Script и
/// ручном Physics.Simulate. В плеере режим FixedUpdate — и кукла падает.
///
/// Проверяем: дело в режиме, в порядке вызовов Step, или в том, что
/// FixedUpdate самого RoxyBalance добавляет второй вызов Step за шаг.
/// </summary>
public static class RoxyStepOrderProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/step_order.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Порядок Step")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОРЯДОК STEP  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("вариант | таз % | наклон | ЦМ.err");

        // A: Step ДО Simulate (как в тестах)
        RunCase("A: Step -> Simulate", true);

        // B: Simulate -> Step (как в FixedUpdate: физика уже прошла)
        RunCase("B: Simulate -> Step", false);

        // C: два Step за шаг (имитация двойного вызова)
        RunCase("C: два Step за шаг", true, 2);

        // D: Step только раз в 2 кадра
        RunCase("D: Step раз в 2 кадра", true, 1, 2);

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void RunCase(string label, bool stepFirst, int stepsPerFrame = 1, int frameSkip = 1)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        // отключить автоматический FixedUpdate контроллера
        bal.enabled = false;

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
        for (int i = 0; i < 600; i++)
        {
            if (stepFirst)
            {
                if (i % frameSkip == 0)
                    for (int s = 0; s < stepsPerFrame; s++) bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            else
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                if (i % frameSkip == 0)
                    for (int s = 0; s < stepsPerFrame; s++) bal.Step(1f / 60f);
            }
        }
        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        Line($"{label,-26} | {pct,5:F0} | {bal.tiltFwdDeg,7:F1}° | {bal.comError * 100,5:F1} см");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}