using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ГЛАВНАЯ ПРОВЕРКА: МЕШАЕТ ЛИ ПОЛ.
///
/// ЗАМЕР (gravity_diag): гравитация ни при чём (32.1° -> 30.0° без неё).
/// MeshCollider колена: 32.2° -> 65.6° при отключении.
/// Замена на капсулу: 32° -> 2.5° (стало хуже, откатил).
///
/// НОВАЯ ГИПОТЕЗА (самая вероятная):
///   таз ЗАФИКСИРОВАН (kinematic), стопа стоит на полу (y=0.09 м).
///   При повороте бедра на +90° стопа должна подняться вверх,
///   но её коллайдеры (15 сфер) упираются в ПОЛ и не дают.
///   При +25° стопа едва отрывается — проходит. При +90° — нет.
///
/// Проверяем: отключаем Floor и смотрим угол.
/// Также проверяем высоту стопы при разных углах.
/// </summary>
public static class RoxyFloorBlockDiag
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/floor_block.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 200;

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Диагностика: мешает ли пол")]
    public static void Run()
    {
        R.Clear();
        Line($"# МЕШАЕТ ЛИ ПОЛ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        // позиция стопы в покое
        var ft = Find("Left Foot");
        Line($"стопа в покое: y={ft.position.y:F3} м");
        var floor = GameObject.Find("Floor");
        if (floor != null)
        {
            var fc = floor.GetComponent<Collider>();
            if (fc != null) Line($"пол: max y = {fc.bounds.max.y:F3} м");
        }
        Line("");

        // ---- база ----
        float baseAng = Measure("Left leg", "Left Foot", +90f, out float footY0);
        Line($"БАЗА (+90°, с полом): угол {baseAng:F1}°, стопа y={footY0:F3}");
        Line("");

        // ---- пол отключён ----
        Line("=== ПОЛ ОТКЛЮЧЁН ===");
        var floorCols = new List<Collider>();
        if (floor != null) floorCols.AddRange(floor.GetComponents<Collider>());
        var saved = Disable(floorCols); Physics.SyncTransforms();

        float noFloor = Measure("Left leg", "Left Foot", +90f, out float footY1);
        Restore(floorCols, saved); Physics.SyncTransforms();

        Line($"  коллайдеров пола отключено: {floorCols.Count}");
        Line($"  угол {noFloor:F1}°, стопа y={footY1:F3}");
        Line($"  прирост {noFloor - baseAng:+0.0;-0.0}°");
        Line("");

        // ---- высота стопы по углам ----
        Line("=== ВЫСОТА СТОПЫ ПО ЦЕЛЕВЫМ УГЛАМ ===");
        Line($"  {"цель",6} | {"угол",7} | {"стопа Y",8} | {"стопа Z",8}");
        Line("---------|---------|-----------|----------");
        foreach (float tgt in new[] { 25f, 45f, 60f, 90f })
        {
            float a = Measure("Left leg", "Left Foot", tgt, out float fy, out float fz);
            Line($"  {tgt,6:F0} | {a,6:F1}° | {fy,7:F3} | {fz,7:F3}");
        }

        Line("");
        Line("=== ВЫВОД ===");
        if (noFloor - baseAng > 20f)
            Line($"  ПОЛ МЕШАЕТ: без него угол {noFloor:F1}° (прирост {noFloor - baseAng:F1}°).");
        else
            Line($"  Пол не главная причина (прирост {noFloor - baseAng:F1}°).");

        Finish();
    }

    static float Measure(string hip, string foot, float target, out float footY)
        => Measure(hip, foot, target, out footY, out _);

    static float Measure(string hip, string foot, float target, out float footY, out float footZ)
    {
        var ht = Find(hip); var ft = Find(foot);
        footY = 0f; footZ = 0f;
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