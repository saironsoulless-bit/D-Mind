using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyDriveAudit
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\drive_audit.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[AUDIT] " + s); }

    [MenuItem("Roxy/Аудит приводов: таргеты, силы, демпфер, пассив, спина")]
    public static void Run()
    {
        R.Clear();
        L($"# АУДИТ ПРИВОДОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        // 1) таблицы
        L("=== 1. ТАБЛИЦЫ ПРИВОДОВ (spring / damper / force) ===");
        foreach (var g in new[] { "hip", "knee", "ankle", "torso", "toe" })
            L($"  {g,-6}: spring {RoxyMuscles.SpringFor(g),7:F0}  damper {RoxyMuscles.DamperFor(g),5:F1}  force {RoxyMuscles.ForceFor(g),5:F0} Н·м");

        // 2) passive: RelaxAll -> момент?
        L("");
        L("=== 2. PASSIVE (все приводы расслаблены): момент и падение ===");
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms(); bal.SetStanceWidth(0.25f);
        mus.RelaxAll();
        Physics.SyncTransforms();
        float maxSpring = 0f, maxForce = 0f, maxTorque = 0f;
        foreach (var m in mus.All)
        {
            var j = m.joint; if (j == null) continue;
            maxSpring = Mathf.Max(maxSpring, j.slerpDrive.positionSpring);
            maxForce = Mathf.Max(maxForce, j.slerpDrive.maximumForce);
        }
        var hips = Find(root, "Hips");
        float y0 = hips.position.y, t = 0f;
        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f); Physics.SyncTransforms(); t += 1f / 60f;
            foreach (var m in mus.All)
            {
                var j = m.joint; if (j == null) continue;
                maxTorque = Mathf.Max(maxTorque, j.currentTorque.magnitude);
            }
        }
        L($"  max spring {maxSpring:F1}, max force {maxForce:F1}, max torque за 2 с {maxTorque:F1} Н·м");
        L($"  таз {y0:F3} -> {hips.position.y:F3} за {t:F2} с");

        // 3) hold-pose (RestoreAll): во что встает и сколько держит
        L("");
        L("=== 3. HOLD-POSE (RestoreAll, targetRotation=identity) ===");
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms(); bal.SetStanceWidth(0.25f);
        mus.RestoreAll(); Physics.SyncTransforms();
        float fold0 = KneeFlex(root);
        L($"  колено после RestoreAll: {fold0:F1}° (стойка = {fold0:F1}°)");
        L($"  targetRotation колена: {Find(root, "Left Knee").GetComponent<ConfigurableJoint>().targetRotation.eulerAngles}");

        // 4) спина: цель +35 и -35
        L("");
        L("=== 4. СПИНА: цель +-35° ===");
        foreach (float tgt in new[] { 35f, -35f })
        {
            rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
            Physics.SyncTransforms(); bal.SetStanceWidth(0.25f);
            foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
            for (int k = 0; k < 6; k++) mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], 0f, 0f);
            mus.SetActivation("Spine", 1f);
            mus.SetTarget2D("Spine", tgt, 0f);
            Physics.SyncTransforms();
            var sp = Find(root, "Spine"); var ch = Find(root, "Chest");
            Vector3 restDir = (ch.position - sp.position).normalized;
            for (int i = 0; i < 60; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            Vector3 dir = (ch.position - sp.position).normalized;
            L($"  цель {tgt,5:F0}°: отклонение Spine->Chest от исходного {Vector3.Angle(restDir, dir):F1}°");
        }
        Finish();
    }
    static float KneeFlex(GameObject root)
    {
        var th = Find(root, "Left leg"); var kn = Find(root, "Left Knee"); var ft = Find(root, "Left Foot");
        if (th == null || kn == null || ft == null) return 0f;
        return Vector3.Angle(kn.position - th.position, ft.position - kn.position);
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
