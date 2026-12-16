using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ ПРАВАЯ НОГА БЛОКИРУЕТСЯ: проверка гипотезы о игнор-парах.
///
/// ЗАМЕР (collider_bisect): отключение MeshCollider бедра+колена даёт
/// +31.5° (11.8° -> 43.4°). Значит бедро/колено с чем-то сталкиваются.
///
/// ГИПОТЕЗА (из кода RagdollRig.BuildIgnorePairs L267):
///     var c = rb.GetComponent<Collider>();
/// берёт ТОЛЬКО ОДИН коллайдер на тело. А у Right Foot их 15!
/// Значит 14 сфер стопы НЕ попадают в игнор-пары и сталкиваются
/// с бедром и коленом при повороте.
///
/// Здесь проверяем это напрямую через Physics.GetIgnoreCollision
/// для ВСЕХ пар коллайдеров ноги, и разделяем бедро/колено.
/// </summary>
public static class RoxyIgnoreAudit
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/ignore_audit.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 120;

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Аудит игнор-пар и разделение бедро/колено")]
    public static void Run()
    {
        R.Clear();
        Line($"# АУДИТ ИГНОР-ПАР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        // ============ ЧАСТЬ 1: СКОЛЬКО КОЛЛАЙДЕРОВ НА ТЕЛО ============
        Line("================ ЧАСТЬ 1: КОЛЛАЙДЕРОВ НА ТЕЛО ================");
        Line("");
        Line($"{"кость",-14} | {"всего коллайдеров",17} | берётся GetComponent (1?) | участвует в игнор-парах");
        Line("---------------|-------------------|--------------------------|------------------------");

        foreach (var nm in new[] { "Right leg", "Right Knee", "Right Foot", "Right Toe",
                                   "Left leg", "Left Knee", "Left Foot", "Left Toe" })
        {
            var t = Find(nm);
            if (t == null) continue;
            var cols = t.GetComponents<Collider>();
            var first = t.GetComponent<Collider>();
            Line($"  {nm,-13} | {cols.Length,17} | {(first != null ? "да" : "нет"),24} | " +
                 $"только 1 из {cols.Length}");
        }
        Line("");

        // ============ ЧАСТЬ 2: ПАРЫ СТОПА <-> БЕДРО/КОЛЕНО ============
        Line("================ ЧАСТЬ 2: ИГНОРИРУЮТСЯ ЛИ ПАРЫ? ================");
        Line("");
        Line("Проверяем Physics.GetIgnoreCollision для каждой сферы стопы");
        Line("против MeshCollider бедра и колена. true = игнорируется (не мешает).");
        Line("");

        foreach (var side in new[] { "Right", "Left" })
        {
            var leg = Find(side + " leg");
            var knee = Find(side + " Knee");
            var foot = Find(side + " Foot");
            if (leg == null || knee == null || foot == null) continue;

            var legCol = leg.GetComponent<Collider>();
            var kneeCol = knee.GetComponent<Collider>();
            var footCols = foot.GetComponents<Collider>();

            int ignLeg = 0, ignKnee = 0;
            var badLeg = new List<int>();
            var badKnee = new List<int>();

            for (int i = 0; i < footCols.Length; i++)
            {
                if (legCol != null && Physics.GetIgnoreCollision(footCols[i], legCol)) ignLeg++;
                else badLeg.Add(i);
                if (kneeCol != null && Physics.GetIgnoreCollision(footCols[i], kneeCol)) ignKnee++;
                else badKnee.Add(i);
            }

            Line($"  === {side} ===");
            Line($"    сфер стопы: {footCols.Length}");
            Line($"    игнорируют БЕДРО: {ignLeg} из {footCols.Length}" +
                 (badLeg.Count > 0 ? $"  НЕ игнорируют: {string.Join(",", badLeg)}" : "  все ок"));
            Line($"    игнорируют КОЛЕНО: {ignKnee} из {footCols.Length}" +
                 (badKnee.Count > 0 ? $"  НЕ игнорируют: {string.Join(",", badKnee)}" : "  все ок"));
            Line("");
        }

        // ============ ЧАСТЬ 3: РАЗДЕЛЕНИЕ БЕДРО / КОЛЕНО ============
        Line("================ ЧАСТЬ 3: ЧТО ИМЕННО БЛОКИРУЕТ ================");
        Line("");

        float baseline = MeasureRight();
        Line($"  база: {baseline:F1}°");
        Line("");

        // только бедро
        var legOnly = new List<Collider>(Find("Right leg").GetComponents<Collider>());
        var s1 = Disable(legOnly); Physics.SyncTransforms();
        float aLeg = MeasureRight();
        Restore(legOnly, s1); Physics.SyncTransforms();
        Line($"  отключено только БЕДРО (Mesh): {baseline:F1}° -> {aLeg:F1}°  прирост {aLeg - baseline:+0.0;-0.0}°");

        // только колено
        var kneeOnly = new List<Collider>(Find("Right Knee").GetComponents<Collider>());
        var s2 = Disable(kneeOnly); Physics.SyncTransforms();
        float aKnee = MeasureRight();
        Restore(kneeOnly, s2); Physics.SyncTransforms();
        Line($"  отключено только КОЛЕНО (Mesh): {baseline:F1}° -> {aKnee:F1}°  прирост {aKnee - baseline:+0.0;-0.0}°");

        // только стопа (все 15)
        var footOnly = new List<Collider>(Find("Right Foot").GetComponents<Collider>());
        var s3 = Disable(footOnly); Physics.SyncTransforms();
        float aFoot = MeasureRight();
        Restore(footOnly, s3); Physics.SyncTransforms();
        Line($"  отключена только СТОПА (15 сфер): {baseline:F1}° -> {aFoot:F1}°  прирост {aFoot - baseline:+0.0;-0.0}°");
        Line("");

        // ============ ВЫВОД ============
        Line("================ ВЫВОД ================");
        Line("");
        float worst = Mathf.Max(aLeg - baseline, Mathf.Max(aKnee - baseline, aFoot - baseline));
        if (aLeg - baseline > 15f) Line("  БЛОКИРУЕТ: MeshCollider БЕДРА.");
        else if (aKnee - baseline > 15f) Line("  БЛОКИРУЕТ: MeshCollider КОЛЕНА.");
        else if (aFoot - baseline > 15f) Line("  БЛОКИРУЕТ: сферы СТОПЫ.");
        else Line("  Ни одна часть по отдельности не даёт >15°. Нужна комбинация.");

        Line("");
        Line("  Ничего не изменено постоянно.");

        Finish();
    }

    // ------------------------------------------------------------------
    static float MeasureRight() => Measure("Right leg", "Right Foot", +25f);

    static float Measure(string hip, string foot, float target)
    {
        var ht = Find(hip); var ft = Find(foot);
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

        string group = RoxyMuscles.GroupOf(hip) ?? "hip";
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