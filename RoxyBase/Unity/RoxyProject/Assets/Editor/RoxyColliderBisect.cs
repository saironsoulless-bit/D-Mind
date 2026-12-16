using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТРИ ТОЧЕЧНЫХ ЗАМЕРА: какая группа коллайдеров блокирует ПРАВУЮ ногу.
///
/// ЗАМЕР (right_leg_diag): все коллайдеры правой ноги отключены -> 48.9°,
/// с ними 8.6°. Значит блокируют СВОИ коллайдеры или пол.
///
/// Замер 1: только Right Foot (15 сфер).
/// Замер 2: только Right leg + Right Knee (Mesh).
/// Замер 3: только Floor.
///
/// Порядок строгий: если замер 1 дал прирост >20°, остальные не делаем.
/// Всё отключается ВРЕМЕННО и включается обратно.
/// </summary>
public static class RoxyColliderBisect
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/collider_bisect.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 120;
    const float THRESHOLD = 20f;

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Три замера: что блокирует правую ногу")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТРИ ЗАМЕРА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        // ---- база ----
        float baseline = MeasureRight();
        Line($"БАЗА (все коллайдеры включены): угол {baseline:F1}°");
        Line("");

        // ---- результаты ----
        var rows = new List<(string test, string disabled, float angle, float gain, string verdict)>();
        bool stopped = false;

        // ================= ЗАМЕР 1: только Right Foot =================
        Line("================ ЗАМЕР 1: отключаем только Right Foot ================");
        var footCols = CollidersOf("Right Foot");
        Line($"  коллайдеров Right Foot: {footCols.Count}");
        var saved1 = Disable(footCols);
        Physics.SyncTransforms();

        float a1 = MeasureRight();
        float g1 = a1 - baseline;
        Restore(footCols, saved1);
        Physics.SyncTransforms();

        bool cause1 = g1 > THRESHOLD;
        Line($"  угол: {baseline:F1}° -> {a1:F1}°   прирост {g1:+0.0;-0.0}°");
        Line($"  ВЕРДИКТ: {(cause1 ? "ПРИЧИНА — СТОПА" : "не причина (прирост <= 20°)")}");
        Line($"  коллайдеры Right Foot ВКЛЮЧЕНЫ обратно ({footCols.Count} шт)");
        Line("");
        rows.Add(("1", "Right Foot (15 сфер)", a1, g1, cause1 ? "ПРИЧИНА" : "не причина"));
        if (cause1) stopped = true;

        // ================= ЗАМЕР 2: Right leg + Right Knee =================
        float a2 = 0f, g2 = 0f; bool cause2 = false;
        if (!stopped)
        {
            Line("================ ЗАМЕР 2: отключаем Right leg + Right Knee ================");
            var legCols = CollidersOf("Right leg");
            var kneeCols = CollidersOf("Right Knee");
            var all = new List<Collider>(); all.AddRange(legCols); all.AddRange(kneeCols);
            Line($"  коллайдеров Right leg: {legCols.Count}, Right Knee: {kneeCols.Count}");
            var saved2 = Disable(all);
            Physics.SyncTransforms();

            a2 = MeasureRight();
            g2 = a2 - baseline;
            Restore(all, saved2);
            Physics.SyncTransforms();

            cause2 = g2 > THRESHOLD;
            Line($"  угол: {baseline:F1}° -> {a2:F1}°   прирост {g2:+0.0;-0.0}°");
            Line($"  ВЕРДИКТ: {(cause2 ? "ПРИЧИНА — БЕДРО/КОЛЕНО" : "не причина (прирост <= 20°)")}");
            Line($"  коллайдеры ВКЛЮЧЕНЫ обратно ({all.Count} шт)");
            Line("");
            rows.Add(("2", "Right leg + Right Knee (Mesh)", a2, g2, cause2 ? "ПРИЧИНА" : "не причина"));
            if (cause2) stopped = true;
        }
        else
        {
            Line("================ ЗАМЕР 2: ПРОПУЩЕН (причина найдена в замере 1) ================");
            Line("");
        }

        // ================= ЗАМЕР 3: только Floor =================
        float a3 = 0f, g3 = 0f; bool cause3 = false;
        if (!stopped)
        {
            Line("================ ЗАМЕР 3: отключаем только Floor ================");
            var floorCols = new List<Collider>();
            var floorGo = GameObject.Find("Floor");
            if (floorGo != null) floorCols.AddRange(floorGo.GetComponents<Collider>());
            Line($"  коллайдеров Floor: {floorCols.Count}");
            var saved3 = Disable(floorCols);
            Physics.SyncTransforms();

            a3 = MeasureRight();
            g3 = a3 - baseline;
            Restore(floorCols, saved3);
            Physics.SyncTransforms();

            cause3 = g3 > THRESHOLD;
            Line($"  угол: {baseline:F1}° -> {a3:F1}°   прирост {g3:+0.0;-0.0}°");
            Line($"  ВЕРДИКТ: {(cause3 ? "ПРИЧИНА — ПОЛ" : "не причина (прирост <= 20°)")}");
            Line($"  коллайдеры Floor ВКЛЮЧЕНЫ обратно ({floorCols.Count} шт)");
            Line("");
            rows.Add(("3", "Floor (Box)", a3, g3, cause3 ? "ПРИЧИНА" : "не причина"));
        }
        else
        {
            Line("================ ЗАМЕР 3: ПРОПУЩЕН (причина найдена раньше) ================");
            Line("");
        }

        // ================= ИТОГОВАЯ ТАБЛИЦА =================
        Line("================ ИТОГОВАЯ ТАБЛИЦА ================");
        Line("");
        Line($"{"замер",5} | {"что отключено",-30} | {"угол",7} | {"прирост",8} | вердикт");
        Line("--------|--------------------------------|---------|----------|------------");
        Line($"  {"база",-5} | {"—",-30} | {baseline,6:F1}° | {"—",8} | —");
        foreach (var r in rows)
            Line($"  {r.test,-5} | {r.disabled,-30} | {r.angle,6:F1}° | {r.gain,+7:F1}° | {r.verdict}");
        Line("");

        Line("================ ВЫВОД ================");
        Line("");
        if (cause1) Line("  БЛОКИРУЕТ: коллайдеры СТОПЫ (Right Foot, 15 сфер).");
        else if (cause2) Line("  БЛОКИРУЕТ: MeshCollider БЕДРА или КОЛЕНА.");
        else if (cause3) Line("  БЛОКИРУЕТ: ПОЛ (стопа цепляет пол при повороте).");
        else Line("  Ни одна группа по отдельности не дала прироста >20°.");

        Line("");
        Line("  Ничего не изменено постоянно. Ждём решения.");

        Finish();
    }

    // ------------------------------------------------------------------
    static float MeasureRight()
    {
        return Measure("Right leg", "Right Foot", +25f);
    }

    static float Measure(string hip, string foot, float target)
    {
        var ht = Find(hip); var ft = Find(foot);
        if (ht == null || ft == null) return 0f;
        var j = ht.GetComponent<ConfigurableJoint>();

        // нейтраль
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

        Quaternion rest = ht.localRotation;   // опорная поза ПОСЛЕ нейтрали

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

    static List<Collider> CollidersOf(string boneName)
    {
        var res = new List<Collider>();
        var t = Find(boneName);
        if (t == null) return res;
        res.AddRange(t.GetComponents<Collider>());
        return res;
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