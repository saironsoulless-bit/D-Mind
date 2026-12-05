using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ИМЕННО В РЕГУЛЯТОРЕ ЛОМАЕТ СТОЙКУ.
///
/// Замер (spring_probe): только мышцы (баланс ВЫКЛ) дают стабильно 101%.
/// Приёмка с балансом ВКЛ — 24%. Значит регулятор вредит.
///
/// Отключаем его части по одной и находим виновника.
/// </summary>
public static class RoxyControllerProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/controller_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Части регулятора")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЧАСТИ РЕГУЛЯТОРА  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("вариант | п1 | п2 | п3 | сред | наклон");

        Try("баланс ВЫКЛ (эталон)", (bal) =>
        {
            bal.enabledBalance = false;
            bal.useDirectTorque = false;
        });

        Try("баланс ВКЛ, момент ВЫКЛ, голеностоп 0", (bal) =>
        {
            bal.enabledBalance = true;
            bal.useDirectTorque = false;
            bal.ankleGain = 0f;
            bal.hipGain = 0f;
        });

        Try("баланс ВКЛ, момент ВЫКЛ, голеностоп 1", (bal) =>
        {
            bal.enabledBalance = true;
            bal.useDirectTorque = false;
            bal.ankleGain = 1f;
            bal.hipGain = 0f;
        });

        Try("баланс ВКЛ, момент ВКЛ, голеностоп 0", (bal) =>
        {
            bal.enabledBalance = true;
            bal.useDirectTorque = true;
            bal.ankleGain = 0f;
            bal.hipGain = 0f;
        });

        Try("баланс ВКЛ, всё ВКЛ", (bal) =>
        {
            bal.enabledBalance = true;
            bal.useDirectTorque = true;
            bal.ankleGain = 1f;
            bal.hipGain = 1f;
        });

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Try(string label, Action<RoxyBalance> setup)
    {
        var res = new float[3];
        float tilt = 0f;
        for (int k = 0; k < 3; k++)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = GameObject.Find("ROXY_MASTER");
            var rig = root.GetComponent<RagdollRig>();
            var mus = root.GetComponent<RoxyMuscles>();
            var bal = root.GetComponent<RoxyBalance>();
            rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
            var hips = Find(root, "Hips");

            rig.SetFrozen(true);
            setup(bal);
            bal.ResetState();
            mus.PrepareForStance();
            rig.SetFrozen(false);
            Physics.SyncTransforms();

            float h0 = hips.position.y;
            for (int i = 0; i < 600; i++)
            {
                bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            res[k] = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
            tilt = bal.tiltFwdDeg;
        }
        Line($"{label,-42} | {res[0],3:F0} | {res[1],3:F0} | {res[2],3:F0} | " +
             $"{(res[0] + res[1] + res[2]) / 3f,4:F0} | {tilt,6:F1}°");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}