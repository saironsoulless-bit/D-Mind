using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПЕРВЫЕ КАДРЫ СТОЙКИ: где именно начинается падение.
/// </summary>
public static class RoxyFirstFramesProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/first_frames.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Первые кадры стойки")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПЕРВЫЕ КАДРЫ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        var hips = Find(root, "Hips");
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        var head = Find(root, "Head");

        rig.SetFrozen(true);
        mus.PrepareForStance();
        bal.enabledBalance = true;
        bal.weightLeft = 0.5f;
        bal.ResetState();
        rig.SetFrozen(false);
        bal.ResetState();
        Physics.SyncTransforms();

        Line("");
        Line("кадр | таз Y | таз Z | стопаL Y | стопаL Z | голова Y | наклон | ЦМ.z | гол.ком | бедро");
        float h0 = hips.position.y;

        for (int i = 0; i <= 60; i++)
        {
            if (i > 0)
            {
                bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            if (i < 20 || i % 10 == 0)
                Line($"{i,4} | {hips.position.y:F3} | {hips.position.z:F3} | " +
                     $"{lf.position.y:F4} | {lf.position.z:F3} | {head.position.y:F3} | " +
                     $"{bal.tiltFwdDeg,6:F1}° | {bal.com.z,6:F3} | {bal.ankleCmdL,6:F1}° | {bal.hipCmdL,5:F1}°");
        }

        Line("");
        Line($"за 1 с: таз {100f * hips.position.y / h0:F0}%, наклон {bal.tiltFwdDeg:F1}°");

        // ---------- проверить: не двигается ли САМ пол/стопа ----------
        Line("");
        Line("=== ГЕОМЕТРИЯ СТОПЫ ===");
        Line($"  стопа L: ({lf.position.x:F3},{lf.position.y:F3},{lf.position.z:F3})");
        var plates = new[] { "Foot_HeelPlate", "Toe_ToePlate", "Left Foot_HeelPlate", "Left Toe_ToePlate" };
        foreach (var nm in plates)
        {
            var t = Find(root, nm);
            if (t == null) continue;
            var c = t.GetComponent<Collider>();
            if (c == null) continue;
            Line($"  {nm}: pos=({t.position.x:F3},{t.position.y:F3},{t.position.z:F3}) " +
                 $"minY={c.bounds.min.y:F4}");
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