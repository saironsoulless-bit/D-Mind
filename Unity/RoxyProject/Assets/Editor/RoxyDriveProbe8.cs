using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 8: держит ли привод сустав ПОД НАГРУЗКОЙ (с гравитацией).
/// Проверяет каждую группу отдельно: насколько проседает под весом тела.
/// </summary>
public static class RoxyDriveProbe8
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe8.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 8")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 8 (нагрузка)  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        var hips = Find(root, "Hips");
        var lk = Find(root, "Left Knee");
        var lf = Find(root, "Left Foot");

        // ---------- A. только колено держит вес ----------
        Line("");
        Line("=== A. ПРОСЕДАНИЕ ПОД ВЕСОМ (все мышцы держат 0°) ===");
        rig.ResetPose();
        rig.SetFrozen(false);
        mus.RestoreAll();
        // цель = текущая поза (0° отклонения) — мышца просто держит
        foreach (var m in mus.All) mus.SetTarget(m.bone, 0f);
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        Quaternion k0 = lk.localRotation;
        Quaternion f0 = lf.localRotation;
        for (int i = 0; i < 120; i++)   // 2 с
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        Line($"  таз: {h0:F4} -> {hips.position.y:F4} (проседание {(h0 - hips.position.y) * 100:F2} см)");
        Line($"  колено отклонилось на {Quaternion.Angle(k0, lk.localRotation):F2}°");
        Line($"  стопа отклонилась на {Quaternion.Angle(f0, lf.localRotation):F2}°");

        // ---------- B. какая мышца проседает ----------
        Line("");
        Line("=== B. ОТКЛОНЕНИЕ ПО СУСТАВАМ (2 с под весом) ===");
        foreach (var bone in new[] { "Left Foot", "Left Knee", "Left leg", "Spine", "Chest", "Neck" })
        {
            var t = Find(root, bone);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            var d = j.slerpDrive;
            Line($"  {bone,-12}: spring={d.positionSpring:F0} maxF={d.maximumForce:F0} " +
                 $"motion X={j.angularXMotion} Y={j.angularYMotion} Z={j.angularZMotion}");
        }

        // ---------- C. только колено с ОГРОМНОЙ силой ----------
        Line("");
        Line("=== C. КОЛЕНО С ОГРОМНОЙ СИЛОЙ ===");
        rig.ResetPose();
        rig.SetFrozen(false);
        mus.RestoreAll();
        var kneeJ = lk.GetComponent<ConfigurableJoint>();
        var kd = kneeJ.slerpDrive;
        kd.positionSpring = 500000f;
        kd.positionDamper = 5000f;
        kd.maximumForce = 100000f;
        kneeJ.slerpDrive = kd;
        kneeJ.targetRotation = Quaternion.identity;
        Physics.SyncTransforms();
        h0 = hips.position.y;
        k0 = lk.localRotation;
        for (int i = 0; i < 120; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Line($"  колено: spring=500000 → отклонилось {Quaternion.Angle(k0, lk.localRotation):F2}°");
        Line($"  таз: {h0:F4} -> {hips.position.y:F4}");

        // ---------- D. заблокировать колено полностью ----------
        Line("");
        Line("=== D. КОЛЕНО ЗАБЛОКИРОВАНО (Locked) ===");
        rig.ResetPose();
        rig.SetFrozen(false);
        mus.RestoreAll();
        kneeJ.angularXMotion = ConfigurableJointMotion.Locked;
        kneeJ.angularYMotion = ConfigurableJointMotion.Locked;
        kneeJ.angularZMotion = ConfigurableJointMotion.Locked;
        Physics.SyncTransforms();
        h0 = hips.position.y;
        for (int i = 0; i < 120; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Line($"  таз: {h0:F4} -> {hips.position.y:F4} (проседание {(h0 - hips.position.y) * 100:F2} см)");

        // ---------- E. заблокировать всё: колени + бёдра + стопы ----------
        Line("");
        Line("=== E. НОГИ ПОЛНОСТЬЮ ЗАБЛОКИРОВАНЫ ===");
        rig.ResetPose();
        rig.SetFrozen(false);
        foreach (var bone in new[] { "Left Foot", "Right Foot", "Left Knee", "Right Knee", "Left leg", "Right leg" })
        {
            var t = Find(root, bone);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            j.angularXMotion = ConfigurableJointMotion.Locked;
            j.angularYMotion = ConfigurableJointMotion.Locked;
            j.angularZMotion = ConfigurableJointMotion.Locked;
        }
        Physics.SyncTransforms();
        h0 = hips.position.y;
        for (int i = 0; i < 120; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Line($"  таз: {h0:F4} -> {hips.position.y:F4} (проседание {(h0 - hips.position.y) * 100:F2} см)");
        Line($"  (если и тут падает — проблема не в мышцах, а в геометрии/опоре)");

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