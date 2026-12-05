using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 26: минимальная разница между 84% и 13%.
/// </summary>
public static class RoxyDiffProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/diff_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Поиск разницы")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОИСК РАЗНИЦЫ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        float Test(string label, Action<GameObject, RagdollRig, RoxyMuscles, RoxyBalance, Transform> prep)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = GameObject.Find("ROXY_MASTER");
            var rig = root.GetComponent<RagdollRig>();
            var mus = root.GetComponent<RoxyMuscles>();
            var bal = root.GetComponent<RoxyBalance>();
            rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
            var hips = Find(root, "Hips");

            prep(root, rig, mus, bal, hips);

            float h0 = hips.position.y;
            for (int i = 0; i < 600; i++)
            {
                bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
            Line($"  {label,-56}: {pct,4:F0}%  наклон={bal.tiltFwdDeg,7:F1}°");
            return pct;
        }

        Line("");
        Line("=== ВАРИАНТЫ ПОДГОТОВКИ ===");

        // 1. как tune_probe (работает, 84%)
        Test("ResetPose -> SetFrozen(false) -> RestoreAll -> ResetState", (r, rig, mus, bal, h) =>
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = true;
            bal.ResetState();
            Physics.SyncTransforms();
        });

        // 2. как приёмка (13%)
        Test("ResetPose -> SetFrozen(false) -> PrepareForStance", (r, rig, mus, bal, h) =>
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.PrepareForStance();
            bal.enabledBalance = true;
            bal.ResetState();
            Physics.SyncTransforms();
        });

        // 3. PrepareForStance ДО снятия
        Test("ResetPose -> PrepareForStance -> SetFrozen(false)", (r, rig, mus, bal, h) =>
        {
            rig.ResetPose();
            mus.PrepareForStance();
            rig.SetFrozen(false);
            bal.enabledBalance = true;
            bal.ResetState();
            Physics.SyncTransforms();
        });

        // 4. без ResetPose вовсе
        Test("SetFrozen(false) -> RestoreAll -> ResetState (без ResetPose)", (r, rig, mus, bal, h) =>
        {
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = true;
            bal.ResetState();
            Physics.SyncTransforms();
        });

        // 5. ResetState ДВАЖДЫ
        Test("ResetPose -> SetFrozen(false) -> RestoreAll -> ResetState x2", (r, rig, mus, bal, h) =>
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = true;
            bal.ResetState();
            bal.ResetState();
            Physics.SyncTransforms();
        });

        // 6. с явным targetRotation = identity
        Test("... + SetTarget identity", (r, rig, mus, bal, h) =>
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = true;
            bal.ResetState();
            foreach (var m in mus.All) m.joint.targetRotation = Quaternion.identity;
            Physics.SyncTransforms();
        });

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