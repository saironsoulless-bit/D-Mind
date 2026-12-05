using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 23: что именно делает Step при выключенном регуляторе.
/// </summary>
public static class RoxyStepProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/step_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест Step")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЕСТ Step  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        float Run(string label, int frames)
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            Physics.SyncTransforms();
            float h0 = hips.position.y;
            for (int i = 0; i < frames; i++)
            {
                bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
            Line($"  {label,-50}: {pct,4:F0}%");
            return pct;
        }

        Line("");
        Line("=== СРАВНЕНИЕ ===");
        bal.enabledBalance = false;
        Run("bal выключен, Step зовём", 600);

        bal.enabledBalance = true;
        Run("bal включён, Step зовём", 600);

        // ---------- Step с включённым регулятором, но команды = 0 ----------
        Line("");
        Line("=== ЧТО ДЕЛАЕТ РЕГУЛЯТОР ===");
        rig.ResetPose();
        rig.SetFrozen(false);
        mus.RestoreAll();
        bal.enabledBalance = true;
        Physics.SyncTransforms();
        for (int i = 0; i < 12; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i < 6)
                Line($"  кадр {i}: наклон={bal.tiltFwdDeg,6:F2}° вбок={bal.tiltSideDeg,6:F2}° " +
                     $"голL={bal.ankleCmdL,6:F2}° голR={bal.ankleCmdR,6:F2}° бедро={bal.hipCmdL,6:F2}°");
        }

        // ---------- проверить: а меняются ли targetRotation ----------
        Line("");
        Line("=== TARGETROTATION ПОСЛЕ Step ===");
        foreach (var m in mus.All)
        {
            if (m.group != "ankle" && m.group != "knee" && m.group != "hip") continue;
            var tr = m.joint.targetRotation;
            Line($"  {m.bone,-12}: target={tr.eulerAngles} " +
                 $"угол от identity={Quaternion.Angle(tr, Quaternion.identity):F2}°");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}