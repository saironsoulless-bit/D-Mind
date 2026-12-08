using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ УГОЛ НАСЫЩАЕТСЯ НА ~31°.
///
/// ЗАМЕР (floor_block):
///   цель 25° -> достигнуто 25.5° (стопа поднялась 0.09 -> 0.185 м)
///   цель 45° -> достигнуто 30.5°
///   цель 60° -> достигнуто 31.1°
///   цель 90° -> достигнуто 30.6°
///
/// Насыщение на ~31°. Гравитация ни при чём, maxForce 3000 не помог.
/// Значит упирается в ЛИМИТ или в ОСЬ.
///
/// ПРОВЕРЯЕМ:
///   1) какая именно ось ConfigurableJoint ограничивает (twist X / swing Y / swing Z)
///   2) что будет, если снять ЛИМИТЫ (Locked->Free)
///   3) как реально двигается колено в мире
/// </summary>
public static class RoxyLimitSatDiag
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/limit_sat.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 200;

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Почему насыщается угол")]
    public static void Run()
    {
        R.Clear();
        Line($"# НАСЫЩЕНИЕ УГЛА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        var ht = Find("Left leg");
        var j = ht.GetComponent<ConfigurableJoint>();

        Line("=== ЛИМИТЫ СУСТАВА ===");
        Line($"  angularXMotion = {j.angularXMotion}  предел {j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}");
        Line($"  angularYMotion = {j.angularYMotion}  предел ±{j.angularYLimit.limit:F0}");
        Line($"  angularZMotion = {j.angularZMotion}  предел ±{j.angularZLimit.limit:F0}");
        Line($"  axis = ({j.axis.x:F3},{j.axis.y:F3},{j.axis.z:F3})");
        Line($"  secondaryAxis = ({j.secondaryAxis.x:F3},{j.secondaryAxis.y:F3},{j.secondaryAxis.z:F3})");
        Line("");

        // базовый замер
        float baseAng = Measure(+90f, out Vector3 knee, out Vector3 foot);
        Line($"БАЗА (+90°): угол {baseAng:F1}°");
        Line($"  колено мир ({knee.x:F3},{knee.y:F3},{knee.z:F3})");
        Line($"  стопа  мир ({foot.x:F3},{foot.y:F3},{foot.z:F3})");
        Line("");

        // 1) освободить swing полностью
        Line("=== 1. SWING ОСВОБОЖДЁН (Y и Z -> Free) ===");
        var sY = j.angularYMotion; var sZ = j.angularZMotion;
        var lY = j.angularYLimit; var lZ = j.angularZLimit;
        j.angularYMotion = ConfigurableJointMotion.Free;
        j.angularZMotion = ConfigurableJointMotion.Free;
        Physics.SyncTransforms();
        float a1 = Measure(+90f, out _, out _);
        j.angularYMotion = sY; j.angularZMotion = sZ;
        Physics.SyncTransforms();
        Line($"  угол {a1:F1}°  прирост {a1 - baseAng:+0.0;-0.0}°");
        Line("");

        // 2) расширить twist до ±180
        Line("=== 2. TWIST РАСШИРЕН (-180..180) ===");
        var sLow = j.lowAngularXLimit; var sHigh = j.highAngularXLimit;
        var nl = sLow; nl.limit = -180f;
        var nh = sHigh; nh.limit = 180f;
        j.lowAngularXLimit = nl; j.highAngularXLimit = nh;
        Physics.SyncTransforms();
        float a2 = Measure(+90f, out _, out _);
        j.lowAngularXLimit = sLow; j.highAngularXLimit = sHigh;
        Physics.SyncTransforms();
        Line($"  угол {a2:F1}°  прирост {a2 - baseAng:+0.0;-0.0}°");
        Line("");

        // 3) всё свободно
        Line("=== 3. ВСЁ СВОБОДНО (X,Y,Z = Free) ===");
        var sx = j.angularXMotion;
        j.angularXMotion = ConfigurableJointMotion.Free;
        j.angularYMotion = ConfigurableJointMotion.Free;
        j.angularZMotion = ConfigurableJointMotion.Free;
        Physics.SyncTransforms();
        float a3 = Measure(+90f, out Vector3 k3, out Vector3 f3);
        j.angularXMotion = sx;
        j.angularYMotion = sY;
        j.angularZMotion = sZ;
        Physics.SyncTransforms();
        Line($"  угол {a3:F1}°  прирост {a3 - baseAng:+0.0;-0.0}°");
        Line($"  колено мир ({k3.x:F3},{k3.y:F3},{k3.z:F3})");
        Line($"  стопа  мир ({f3.x:F3},{f3.y:F3},{f3.z:F3})");
        Line("");

        // 4) БЕЗ КОЛЛАЙДЕРОВ + всё свободно
        Line("=== 4. БЕЗ КОЛЛАЙДЕРОВ НОГИ + ВСЁ СВОБОДНО ===");
        var cols = new List<Collider>();
        foreach (var n in new[] { "Left leg", "Left Knee", "Left Foot", "Left Toe" })
        {
            var t = Find(n);
            if (t != null) cols.AddRange(t.GetComponents<Collider>());
        }
        var saved = Disable(cols);
        j.angularXMotion = ConfigurableJointMotion.Free;
        j.angularYMotion = ConfigurableJointMotion.Free;
        j.angularZMotion = ConfigurableJointMotion.Free;
        Physics.SyncTransforms();
        float a4 = Measure(+90f, out Vector3 k4, out Vector3 f4);
        Restore(cols, saved);
        j.angularXMotion = sx; j.angularYMotion = sY; j.angularZMotion = sZ;
        Physics.SyncTransforms();
        Line($"  угол {a4:F1}°");
        Line($"  стопа  мир ({f4.x:F3},{f4.y:F3},{f4.z:F3})");
        Line("");

        Line("=== ВЫВОД ===");
        if (a2 - baseAng > 20f) Line("  ОГРАНИЧИВАЕТ лимит TWIST (X).");
        else if (a1 - baseAng > 20f) Line("  ОГРАНИЧИВАЕТ лимит SWING (Y/Z).");
        else if (a4 > 80f) Line("  ОГРАНИЧИВАЮТ КОЛЛАЙДЕРЫ + лимиты вместе.");
        else Line($"  Даже всё свободно только {a4:F1}° — ограничение ФИЗИЧЕСКОЕ (шарнир/масса).");

        Finish();
    }

    static float Measure(float target, out Vector3 kneePos, out Vector3 footPos)
    {
        var ht = Find("Left leg"); var kt = Find("Left Knee"); var ft = Find("Left Foot");
        kneePos = Vector3.zero; footPos = Vector3.zero;
        if (ht == null || ft == null) return 0f;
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

        string group = RoxyMuscles.GroupOf("Left leg") ?? "hip";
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

        if (kt != null) kneePos = kt.position;
        footPos = ft.position;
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