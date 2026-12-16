using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyHoldPoseProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\hold_pose_test.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[HOLD] " + s); }

    [MenuItem("Roxy/Тест эталонной позы (мышцы держат)")]
    public static void Run()
    {
        R.Clear();
        L("# ТЕСТ ЭТАЛОННОЙ ПОЗЫ: мышцы напряжены (RestoreAll), без агента");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.228f);
        Physics.SyncTransforms();

        var hips = Find(root, "Hips");
        float y0 = hips.position.y;
        for (int i = 0; i < 900; i++)
        {
            // как в плеере: каждый кадр полные приводы + поза покоя
            foreach (var j in RoxyStanceAgent.AllJoints) mus.SetActivation(j, 1f);
            mus.RestoreAll();
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i % 120 == 119)
                L($"  t={(i + 1) / 60f:F1} с: таз {hips.position.y:F3} (было {y0:F3}), " +
                  $"наклон {Mathf.Acos(Mathf.Clamp(Vector3.Dot((Find(root,"Chest").position - hips.position).normalized, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg:F1}°");
            if (hips.position.y < y0 - 0.3f) { L($"  УПАЛА на t={(i + 1) / 60f:F2} с"); break; }
        }
        float footW = Mathf.Abs(Find(root, "Left Foot").position.x - Find(root, "Right Foot").position.x);
        L($"  ширина стоп: {footW:F3} м; итог таз {hips.position.y:F3}");
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
