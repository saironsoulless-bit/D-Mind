using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyActionTruthProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\action_truth.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[ACT] " + s); }

    [MenuItem("Roxy/Доходит ли команда до суставов")]
    public static void Run()
    {
        R.Clear();
        L($"# ДОХОДИТ ЛИ КОМАНДА ДО СУСТАВОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        foreach (var jn in new[] { "Left Knee", "Right Knee", "Left leg", "Right leg", "Left Foot", "Right Foot" })
        {
            rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
            Physics.SyncTransforms();
            bal.SetStanceWidth(0.25f);
            foreach (var j in RoxyStanceAgent.AllJoints) mus.SetActivation(j, 0f);
            for (int k = 0; k < 6; k++) mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], 0f, 0f);
            Physics.SyncTransforms();
            float before = KneeFlex(root, jn);
            // команда 15° (как от сети при max knee 30 * 0.5)
            mus.SetTarget2D(jn, 15f, 0f);
            Physics.SyncTransforms();
            for (int i = 0; i < 60; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            float after = KneeFlex(root, jn);
            L($"{jn,-12}: угол до {before:F1}°, после команды 15° -> {after:F1}°, изменение {after - before:+0.0;-0.0}°");
        }
        Finish();
    }
    static float KneeFlex(GameObject root, string joint)
    {
        // угол между родителем и ребёнком по костям (для колена — между бедром и голенью)
        var tr = Find(root, joint);
        if (tr == null) return 0f;
        var parent = tr.parent;
        var child = tr.childCount > 0 ? tr.GetChild(0) : null;
        if (parent == null || child == null) return 0f;
        Vector3 a = tr.position - parent.position;
        Vector3 b = child.position - tr.position;
        return Vector3.Angle(a, b);
    }
    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
