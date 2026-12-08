using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ИМЕННО УПИРАЕТСЯ ПРИ БОЛЬШОМ УГЛЕ.
///
/// ЗАМЕР (big_angle_diag): при цели +90° угол 31.1°, а без своих
/// коллайдеров 61.4° (+30.4°). Значит 30° съедают СВОИ коллайдеры.
///
/// Игнор-пары стопа<->бедро и стопа<->колено РАБОТАЮТ (15 из 15).
/// Остаются пары:
///   бедро <-> колено   (Mesh <-> Mesh)
///   бедро <-> стопа_палец
///   колено <-> палец
///
/// Здесь: отключаем по одной части и смотрим, что даёт прирост.
/// Плюс печатаем, какие пары игнорируются, а какие нет.
/// </summary>
public static class RoxyBigAngleBisect
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/big_angle_bisect.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 150;

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Бисекция большого угла")]
    public static void Run()
    {
        R.Clear();
        Line($"# БИСЕКЦИЯ БОЛЬШОГО УГЛА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        // --- матрица игнор-пар между частями ноги ---
        Line("=== МАТРИЦА ИГНОР-ПАР (правая нога) ===");
        string[] parts = { "Right leg", "Right Knee", "Right Foot", "Right Toe" };
        var cols = new Dictionary<string, Collider[]>();
        foreach (var p in parts)
        {
            var t = Find(p);
            cols[p] = t != null ? t.GetComponents<Collider>() : new Collider[0];
        }
        Line($"{"пара",-30} | игнорируется | всего пар");
        Line("-------------------------------|--------------|-----------");
        for (int i = 0; i < parts.Length; i++)
        for (int k = i + 1; k < parts.Length; k++)
        {
            int ign = 0, tot = 0;
            foreach (var a in cols[parts[i]])
                foreach (var b in cols[parts[k]])
                { tot++; if (Physics.GetIgnoreCollision(a, b)) ign++; }
            string flag = ign == tot ? "ДА" : ign == 0 ? "НЕТ" : $"ЧАСТИЧНО {ign}/{tot}";
            Line($"  {parts[i] + " <-> " + parts[k],-30} | {flag,-12} | {tot}");
        }
        Line("");

        // --- бисекция ---
        float baseAng = Measure(j, ht, ft, +90f);
        Line($"БАЗА (+90°): {baseAng:F1}°");
        Line("");

        Line($"{"что отключено",-30} | {"угол",7} | {"прирост",8}");
        Line("-------------------------------|---------|----------");

        var results = new List<(string what, float ang)>();
        foreach (var part in parts)
        {
            var list = new List<Collider>(cols[part]);
            if (list.Count == 0) continue;
            var saved = Disable(list); Physics.SyncTransforms();
            float a = Measure(j, ht, ft, +90f);
            Restore(list, saved); Physics.SyncTransforms();
            results.Add((part, a));
            Line($"  {part,-30} | {a,6:F1}° | {a - baseAng,+7:F1}°");
        }

        // только бедро+колено вместе
        {
            var list = new List<Collider>();
            list.AddRange(cols["Right leg"]); list.AddRange(cols["Right Knee"]);
            var saved = Disable(list); Physics.SyncTransforms();
            float a = Measure(j, ht, ft, +90f);
            Restore(list, saved); Physics.SyncTransforms();
            results.Add(("бедро + колено", a));
            Line($"  {"бедро + колено",-30} | {a,6:F1}° | {a - baseAng,+7:F1}°");
        }

        // только стопа
        {
            var list = new List<Collider>(cols["Right Foot"]);
            var saved = Disable(list); Physics.SyncTransforms();
            float a = Measure(j, ht, ft, +90f);
            Restore(list, saved); Physics.SyncTransforms();
            results.Add(("стопа (15 сфер)", a));
            Line($"  {"стопа (15 сфер)",-30} | {a,6:F1}° | {a - baseAng,+7:F1}°");
        }

        Line("");
        Line("=== ВЫВОД ===");
        float best = 0f; string bestName = "—";
        foreach (var r in results)
            if (r.ang - baseAng > best) { best = r.ang - baseAng; bestName = r.what; }
        Line($"  наибольший прирост: {bestName} (+{best:F1}°)");
        Line($"  база {baseAng:F1}°, цель >80°");

        Finish();
    }

    static float Measure(ConfigurableJoint j, Transform ht, Transform ft, float target)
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