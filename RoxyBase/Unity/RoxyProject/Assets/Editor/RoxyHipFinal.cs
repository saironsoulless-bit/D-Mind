using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ФИНАЛЬНЫЙ ЗАМЕР ПОСЛЕ ИСПРАВЛЕНИЯ ИГНОР-ПАР.
///
/// ЗАМЕР до: +25° давало 11.8° (47% цели), вбок 7.0 см.
/// ПРИЧИНА: BuildIgnorePairs брал только 1 коллайдер из 15 сфер стопы.
/// ИСПРАВЛЕНО: теперь все 15 игнорируют бедро и колено.
/// ЗАМЕР после: 26.1° (104% цели).
///
/// Здесь проверяем полные критерии заказчика:
///   +25°: угол > 20°, вбок < 5 см
///   −25°: назад > 10 см
///   для ОБЕИХ ног
/// </summary>
public static class RoxyHipFinal
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hip_final.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 120;

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Финал: критерии осей бёдер")]
    public static void Run()
    {
        R.Clear();
        Line($"# ФИНАЛ ОСЕЙ БЁДЕР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        Line($"{"нога",-11} | {"цель",5} | {"угол",7} | {"вперёд",7} | {"вбок",6} | {"назад",7} | вердикт");
        Line("------------|-------|---------|---------|--------|---------|--------");

        bool allOk = true;
        foreach (var (hip, foot) in new[] {
            ("Left leg", "Left Foot"), ("Right leg", "Right Foot") })
        {
            var plus = Probe(hip, foot, +25f);
            string vPlus = (plus.angle > 20f && Mathf.Abs(plus.dx) < 5f) ? "ОК" : "БЛОКЕР";
            if (vPlus != "ОК") allOk = false;
            Line($"  {hip,-11} | {"+25°",5} | {plus.angle,6:F1}° | {plus.dz,6:F1} | {plus.dx,6:F1} | " +
                 $"{"—",7} | {vPlus}");

            var minus = Probe(hip, foot, -25f);
            string vMinus = Mathf.Abs(minus.dz) > 10f ? "ОК" : "БЛОКЕР";
            if (vMinus != "ОК") allOk = false;
            Line($"  {"",-11} | {"-25°",5} | {minus.angle,6:F1}° | {"—",6} | {minus.dx,6:F1} | " +
                 $"{Mathf.Abs(minus.dz),6:F1} | {vMinus}");
        }

        Line("");
        Line("=== ИТОГ ===");
        Line($"  все критерии: {(allOk ? "ПРОЙДЕНЫ" : "ЕСТЬ БЛОКЕРЫ")}");
        Line("");
        Line("  Критерии: +25° -> угол >20°, вбок <5 см; -25° -> назад >10 см.");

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