using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ +90° ДАЁТ ТОЛЬКО 32°.
///
/// ЗАМЕР (hip_step_range): при цели +90° угол доходит до 32.0° (36%).
/// Подъём maxForce 1200 -> 3000 Н НЕ ПОМОГ (32.1°). Значит не сила.
///
/// Проверяем: что мешает при большом угле?
///   1) свои коллайдеры (бедро/колено/стопа) — отключить и замерить
///   2) торс/таз
///   3) геометрия: возможно, нога физически не может подняться выше
///      из-за позы (таз кинематический, но конечность висит вниз)
///
/// ВАЖНО: таз держим kinematic — значит нога висит, и при +90° бедро
/// должно подняться горизонтально. Если не поднимается — контакт.
/// </summary>
public static class RoxyBigAngleDiag
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/big_angle_diag.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 150;

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Диагностика большого угла")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА БОЛЬШОГО УГЛА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        var ht = Find("Right leg"); var ft = Find("Right Foot");
        var j = ht.GetComponent<ConfigurableJoint>();

        Line($"лимит: {j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}, " +
             $"maxForce={j.slerpDrive.maximumForce:F0}");
        Line($"angularXMotion = {j.angularXMotion}");
        Line("");

        float baseAng = Measure(j, ht, ft, +90f);
        Line($"БАЗА (+90°): угол {baseAng:F1}°");
        Line("");

        // 1) свои коллайдеры
        Line("=== 1. СВОИ КОЛЛАЙДЕРЫ ОТКЛЮЧЕНЫ ===");
        var own = new List<Collider>();
        own.AddRange(Find("Right leg").GetComponents<Collider>());
        own.AddRange(Find("Right Knee").GetComponents<Collider>());
        own.AddRange(Find("Right Foot").GetComponents<Collider>());
        own.AddRange(Find("Right Toe").GetComponents<Collider>());
        var s1 = Disable(own); Physics.SyncTransforms();
        float a1 = Measure(j, ht, ft, +90f);
        Restore(own, s1); Physics.SyncTransforms();
        Line($"  угол {a1:F1}°  прирост {a1 - baseAng:+0.0;-0.0}°  (коллайдеров {own.Count})");
        Line("");

        // 2) торс
        Line("=== 2. КОЛЛАЙДЕРЫ ТОРСА ОТКЛЮЧЕНЫ ===");
        var torso = new List<Collider>();
        foreach (var n in new[] { "Spine", "Chest", "Hips" })
        {
            var t = Find(n);
            if (t != null) torso.AddRange(t.GetComponents<Collider>());
        }
        var s2 = Disable(torso); Physics.SyncTransforms();
        float a2 = Measure(j, ht, ft, +90f);
        Restore(torso, s2); Physics.SyncTransforms();
        Line($"  угол {a2:F1}°  прирост {a2 - baseAng:+0.0;-0.0}°  (коллайдеров {torso.Count})");
        Line("");

        // 3) ВСЁ вместе
        Line("=== 3. ВСЁ ВЫКЛЮЧЕНО (свои + торс) ===");
        var all = new List<Collider>(); all.AddRange(own); all.AddRange(torso);
        var s3 = Disable(all); Physics.SyncTransforms();
        float a3 = Measure(j, ht, ft, +90f);
        Restore(all, s3); Physics.SyncTransforms();
        Line($"  угол {a3:F1}°  прирост {a3 - baseAng:+0.0;-0.0}°  (коллайдеров {all.Count})");
        Line("");

        // 4) СВОБОДНАЯ НОГА: убрать привод и посмотреть геометрию
        Line("=== 4. ГЕОМЕТРИЯ: куда может уйти нога ===");
        Line("  Проверяем положение стопы при разных целевых углах:");
        Line($"  {"цель",6} | {"угол",7} | {"стопа Y",8} | {"стопа Z",8}");
        Line("---------|---------|-----------|----------");
        foreach (float tgt in new[] { 25f, 45f, 60f, 75f, 90f, 120f })
        {
            var r = ProbeFull(j, ht, ft, tgt);
            Line($"  {tgt,6:F0} | {r.angle,6:F1}° | {r.y,7:F3} | {r.z,7:F3}");
        }

        Line("");
        Line("=== ВЫВОД ===");
        if (a1 - baseAng > 10f) Line("  Мешают СВОИ коллайдеры.");
        else if (a2 - baseAng > 10f) Line("  Мешает ТОРС.");
        else if (a3 - baseAng > 10f) Line("  Мешает КОМБИНАЦИЯ.");
        else Line("  Коллайдеры ни при чём — дело в ГЕОМЕТРИИ или ЛИМИТАХ.");

        Finish();
    }

    struct FR { public float angle, y, z; }

    static FR ProbeFull(ConfigurableJoint j, Transform ht, Transform ft, float target)
    {
        var a = Measure(j, ht, ft, target, out float y, out float z);
        return new FR { angle = a, y = y, z = z };
    }

    static float Measure(ConfigurableJoint j, Transform ht, Transform ft, float target)
        => Measure(j, ht, ft, target, out _, out _);

    static float Measure(ConfigurableJoint j, Transform ht, Transform ft, float target,
                         out float footY, out float footZ)
    {
        mus.RelaxAll();
        j.targetRotation = Quaternion.identity;
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int s = 0; s < SETTLE; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic)
            { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        string group = RoxyMuscles.GroupOf(ht.name) ?? "hip";
        var d = j.slerpDrive;
        d.positionSpring = RoxyMuscles.SpringFor(group);
        d.positionDamper = RoxyMuscles.DamperFor(group);
        d.maximumForce = RoxyMuscles.ForceFor(group);
        j.slerpDrive = d;
        j.rotationDriveMode = RotationDriveMode.Slerp;
        Physics.SyncTransforms();

        Quaternion rest = ht.localRotation;
        j.targetRotation = Quaternion.AngleAxis(target, j.axis.normalized);
        Physics.SyncTransforms();
        for (int s = 0; s < DRIVE; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        Quaternion delta = ht.localRotation * Quaternion.Inverse(rest);
        float a = 2f * Mathf.Atan2(
            Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), j.axis.normalized),
            delta.w) * Mathf.Rad2Deg;
        if (a > 180f) a -= 360f;
        if (a < -180f) a += 360f;

        footY = ft.position.y;
        footZ = ft.position.z;
        return a;
    }

    static List<bool> Disable(List<Collider> cols)
    {
        var s = new List<bool>();
        foreach (var c in cols) { s.Add(c != null && c.enabled); if (c != null) c.enabled = false; }
        return s;
    }

    static void Restore(List<Collider> cols, List<bool> saved)
    {
        for (int i = 0; i < cols.Count && i < saved.Count; i++)
            if (cols[i] != null) cols[i].enabled = saved[i];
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