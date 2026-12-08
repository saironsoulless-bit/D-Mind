using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАМЕР ПОСЛЕ РАСШИРЕНИЯ ЛИМИТОВ (-30..120).
///
/// Критерии заказчика:
///   цель +90° -> угол > 80°, вперёд > 40 см
///   цель -25° -> назад > 15 см
///   для обеих ног
///
/// Если угол < 50% цели — поднять maxForce и повторить.
/// </summary>
public static class RoxyHipStepRange
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hip_step_range.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 150;

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Замер шагового диапазона")]
    public static void Run()
    {
        R.Clear();
        Line($"# ШАГОВЫЙ ДИАПАЗОН  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();
        foreach (var d in UnityEngine.Object.FindObjectsByType<RoxyDriver>(FindObjectsSortMode.None))
            d.enabled = false;
        rig.SetFrozen(false);
        mus.RestoreAll();
        Physics.SyncTransforms();

        var prb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        if (prb != null) prb.isKinematic = true;

        // лимиты
        Line("=== ЛИМИТЫ ===");
        foreach (var (hip, _) in new[] { ("Left leg", 0), ("Right leg", 0) })
        {
            var t = Find(hip);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            Line($"  {hip}: {j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}  " +
                 $"maxForce={j.slerpDrive.maximumForce:F0}");
        }
        Line("");

        Line($"{"нога",-11} | {"цель",6} | {"угол",8} | {"% цели",7} | {"вперёд",8} | {"вбок",7} | вердикт");
        Line("------------|--------|----------|---------|---------|--------|--------");

        bool ok = true;

        foreach (var (hip, foot) in new[] {
            ("Left leg", "Left Foot"), ("Right leg", "Right Foot") })
        {
            var big = Probe(hip, foot, +90f);
            float pct = 100f * big.angle / 90f;
            string v1 = (big.angle > 80f && big.dz > 40f) ? "ОК" : "БЛОКЕР";
            if (v1 != "ОК") ok = false;
            Line($"  {hip,-11} | {"+90°",6} | {big.angle,7:F1}° | {pct,6:F0}% | {big.dz,7:F1} | {big.dx,6:F1} | {v1}");

            var back = Probe(hip, foot, -25f);
            string v2 = Mathf.Abs(back.dz) > 15f ? "ОК" : "БЛОКЕР";
            if (v2 != "ОК") ok = false;
            Line($"  {"",-11} | {"-25°",6} | {back.angle,7:F1}° | {"",7} | {Mathf.Abs(back.dz),7:F1} | {back.dx,6:F1} | {v2} (назад)");
        }

        Line("");
        Line("=== ИТОГ ===");
        Line($"  критерии: {(ok ? "ПРОЙДЕНЫ" : "ЕСТЬ БЛОКЕРЫ")}");
        Line("  Требовалось: +90° -> угол >80°, вперёд >40 см; -25° -> назад >15 см.");

        Finish();
    }

    struct PR { public float angle, dx, dz; }

    static PR Probe(string hip, string foot, float target)
    {
        var ht = Find(hip); var ft = Find(foot);
        if (ht == null || ft == null) return default;
        var j = ht.GetComponent<ConfigurableJoint>();

        mus.RelaxAll();
        j.targetRotation = Quaternion.identity;
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int s = 0; s < SETTLE; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic)
            { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        string group = RoxyMuscles.GroupOf(hip) ?? "hip";
        var d = j.slerpDrive;
        d.positionSpring = RoxyMuscles.SpringFor(group);
        d.positionDamper = RoxyMuscles.DamperFor(group);
        d.maximumForce = RoxyMuscles.ForceFor(group);
        j.slerpDrive = d;
        j.rotationDriveMode = RotationDriveMode.Slerp;
        Physics.SyncTransforms();

        Quaternion rest = ht.localRotation;
        Vector3 p0 = ft.position;

        j.targetRotation = Quaternion.AngleAxis(target, j.axis.normalized);
        Physics.SyncTransforms();
        for (int s = 0; s < DRIVE; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        Quaternion delta = ht.localRotation * Quaternion.Inverse(rest);
        float a = 2f * Mathf.Atan2(
            Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), j.axis.normalized),
            delta.w) * Mathf.Rad2Deg;
        if (a > 180f) a -= 360f;
        if (a < -180f) a += 360f;

        Vector3 dd = ft.position - p0;
        return new PR { angle = a, dx = dd.x * 100f, dz = dd.z * 100f };
    }

    static Transform Find(string name)
    {
        foreach (var b in rig.bones) if (b != null && b.name == name) return b;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}