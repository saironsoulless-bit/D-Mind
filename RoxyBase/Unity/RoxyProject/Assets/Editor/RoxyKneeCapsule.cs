using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАМЕНА MeshCollider КОЛЕНА НА CAPSULECOLLIDER.
///
/// ЗАМЕР (gravity_diag): отключение MeshCollider колена поднимает угол
/// с 30° до 65.6° (+33.4°). Это ГЛАВНЫЙ блокер.
///
/// Почему MeshCollider мешает: bounds колена = 0.18 x 0.44 x 0.18 м.
/// При сгибе бедра на 90° он перекрывает MeshCollider бедра и сферы
/// стопы, и решатель держит сустав.
///
/// CapsuleCollider повторяет форму голени, но НЕ даёт объёмного
/// перекрытия в области сустава — он узкий и не «раздут».
///
/// Режимы:
///   -roxyApply 1 — заменить и сохранить сцену
///   -roxyApply 0 — только замер (без изменений)
/// </summary>
public static class RoxyKneeCapsule
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/knee_capsule.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 200;

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Колено: Mesh -> Capsule")]
    public static void Run()
    {
        bool apply = false;
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-roxyApply") apply = args[i + 1].Trim() == "1";

        R.Clear();
        Line($"# КОЛЕНО: MESH -> CAPSULE  {DateTime.Now:yyyy-MM-dd HH:mm:ss}  " +
             $"режим={(apply ? "ПРИМЕНИТЬ" : "замер")}");
        Line("");

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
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

        // ---- ДО ----
        Line("=== ДО ===");
        foreach (var n in new[] { "Left Knee", "Right Knee" })
        {
            var t = Find(n);
            if (t == null) continue;
            foreach (var c in t.GetComponents<Collider>())
            {
                var b = c.bounds;
                Line($"  {n}: {c.GetType().Name}  bounds=({b.size.x:F3},{b.size.y:F3},{b.size.z:F3})  " +
                     $"center y={b.center.y:F3}");
            }
        }
        float beforeL = Measure("Left leg", "Left Foot", +90f);
        float beforeR = Measure("Right leg", "Right Foot", +90f);
        Line($"  угол +90°: L={beforeL:F1}°  R={beforeR:F1}°");
        Line("");

        if (!apply)
        {
            Line("  (режим замера, ничего не меняем)");
            Finish(); return;
        }

        // ---- ЗАМЕНА ----
        Line("=== ЗАМЕНА ===");
        foreach (var n in new[] { "Left Knee", "Right Knee" })
        {
            var t = Find(n);
            if (t == null) continue;

            var meshes = t.GetComponents<MeshCollider>();
            for (int i = 0; i < meshes.Length; i++)
            {
                var mc = meshes[i];
                // высота капсулы = длина самой кости (расстояние до ребёнка)
                float length = 0.30f;
                Transform child = null;
                for (int k = 0; k < t.childCount; k++)
                {
                    var c = t.GetChild(k);
                    if (c.GetComponent<Rigidbody>() != null) { child = c; break; }
                }
                if (child != null) length = Vector3.Distance(t.position, child.position);

                float radius = 0.055f;

                var cap = t.gameObject.AddComponent<CapsuleCollider>();
                cap.direction = 1;                    // по Y (вдоль кости)
                cap.radius = radius;
                cap.height = Mathf.Max(length, radius * 2f);
                cap.center = new Vector3(0f, -length * 0.5f, 0f);
                cap.isTrigger = mc.isTrigger;
                cap.sharedMaterial = mc.sharedMaterial;
                cap.enabled = true;

                // сферы стопы должны игнорировать новую капсулу
                foreach (var fn in new[] { n.Replace(" Knee", " Foot"), n.Replace(" Knee", " Toe") })
                {
                    var ft = Find(fn);
                    if (ft == null) continue;
                    foreach (var fc in ft.GetComponents<Collider>())
                        Physics.IgnoreCollision(cap, fc, true);
                }
                // бедро тоже
                var legT = Find(n.Replace(" Knee", " leg"));
                if (legT != null)
                    foreach (var lc in legT.GetComponents<Collider>())
                        Physics.IgnoreCollision(cap, lc, true);

                UnityEngine.Object.DestroyImmediate(mc);
                Line($"  {n}: MeshCollider -> CapsuleCollider " +
                     $"(height={cap.height:F3}, radius={cap.radius:F3}, center y={cap.center.y:F3})");
            }
        }
        Physics.SyncTransforms();

        // ---- ПОСЛЕ ----
        Line("");
        Line("=== ПОСЛЕ ===");
        mus.RestoreAll();
        Physics.SyncTransforms();
        // перестроить игнор-пары с новыми коллайдерами
        rig.SendMessage("BuildIgnorePairs", SendMessageOptions.DontRequireReceiver);
        Physics.SyncTransforms();

        float afterL = Measure("Left leg", "Left Foot", +90f);
        float afterR = Measure("Right leg", "Right Foot", +90f);
        Line($"  угол +90°: L={afterL:F1}°  R={afterR:F1}°");
        Line($"  прирост: L={afterL - beforeL:+0.0;-0.0}°  R={afterR - beforeR:+0.0;-0.0}°");
        Line("");

        Line($"  цель: >80° для обеих ног");
        Line($"  статус: {((afterL > 80f && afterR > 80f) ? "ДОСТИГНУТО" : "НЕ ДОСТИГНУТО")}");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Line("");
        Line("  СЦЕНА СОХРАНЕНА");

        Finish();
    }

    // ------------------------------------------------------------------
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