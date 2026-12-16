using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyHoldTest2
{
    const string ScenePath = "Assets/Scenes/StageStance_Measure.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\ref_pose_player_test.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[HT] " + s); }

    [MenuItem("Roxy/Тест плеера эталонной позы (из сцены)")]
    public static void Run()
    {
        R.Clear();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var live = GameObject.Find("ROXY_MASTER");
        var rig = live.GetComponent<RagdollRig>();
        var mus = live.GetComponent<RoxyMuscles>();
        var bal = live.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        foreach (var a in UnityEngine.Object.FindObjectsByType<RoxyStanceAgent>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(a);
        foreach (var d in UnityEngine.Object.FindObjectsByType<Unity.MLAgents.DecisionRequester>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(d);
        // эмулируем RoxyHoldPose.Update(): заморозка + поза
        rig.SetFrozen(true);
        bal.SetStanceWidth(0.228f);
        var agentExists = live.GetComponent<RoxyStanceAgent>() != null;
        var holdExists = live.GetComponent<RoxyHoldPose>() != null;
        L($"агент в сцене: {agentExists}; RoxyHoldPose: {holdExists}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        var hips = Find(live, "Hips"); float y0 = hips.position.y;
        L($"старт: таз {y0:F3}, ширина стоп {Mathf.Abs(Find(live,"Left Foot").position.x - Find(live,"Right Foot").position.x):F3}, заморозка {rig.bodies[0].isKinematic}");
        for (int i = 0; i < 600; i++)
        {
            if (holdExists) { foreach (var j in RoxyStanceAgent.AllJoints) mus.SetActivation(j, 1f); }
            Physics.Simulate(1f / 60f); Physics.SyncTransforms();
            if (i % 120 == 119)
                L($"  t={(i+1)/60f:F1} с: таз {hips.position.y:F3}, наклон {Mathf.Acos(Mathf.Clamp(Vector3.Dot((Find(live,"Chest").position - hips.position).normalized, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg:F1}°");
        }
        L($"итог: таз {hips.position.y:F3} (старт {y0:F3})");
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
