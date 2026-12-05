using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ КУКЛА ПАДАЕТ БЕЗ УПРАВЛЕНИЯ.
///
/// При нулевом моменте и выключенном регуляторе кукла всё равно падает
/// (25% за 5 с). Значит причина в самой позе или мышцах, а не в балансе.
///
/// Сравниваем:
///   A. мышцы включены (цель = поза) — должна держаться
///   B. мышцы выключены — должна падать
///   C. все суставы Locked — должна держаться идеально
/// </summary>
public static class RoxyNoControlProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/no_control.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Без управления")]
    public static void Run()
    {
        R.Clear();
        Line($"# БЕЗ УПРАВЛЕНИЯ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        RunCase("A. мышцы включены, баланс ВЫКЛ", false, false);
        RunCase("B. мышцы ВЫКЛ", true, false);
        RunCase("C. все суставы Locked", false, true);

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void RunCase(string label, bool relax, bool lockAll)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        rig.SetFrozen(true);
        mus.PrepareForStance();
        bal.enabledBalance = false;
        bal.useDirectTorque = false;
        bal.ResetState();

        if (relax) mus.RelaxAll();
        if (lockAll)
        {
            foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
            {
                j.angularXMotion = ConfigurableJointMotion.Locked;
                j.angularYMotion = ConfigurableJointMotion.Locked;
                j.angularZMotion = ConfigurableJointMotion.Locked;
            }
        }

        rig.SetFrozen(false);
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        float maxTilt = 0f;
        Line("");
        Line($"=== {label} ===");
        Line($"  старт: таз Y={h0:F4}");

        for (int i = 0; i < 600; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            bal.Step(1f / 60f);
            maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
            if (i == 30 || i == 60 || i == 120 || i == 300 || i == 600)
                Line($"  кадр {i,4}: таз={100f * hips.position.y / h0:F0}% " +
                     $"наклон={bal.tiltFwdDeg,6:F1}° ЦМ.err={bal.comError * 100,5:F1} см");
        }
        Line($"  ИТОГ: {100f * hips.position.y / Mathf.Max(1e-4f, h0):F0}%, макс наклон {maxTilt:F1}°");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}