using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ГДЕ ОСТАТОК 65° -> 80°.
///
/// ЗАМЕР (gravity_diag): без MeshCollider колена 30° -> 65° (+34.5°).
/// Но 65° < 80°. Значит остаток ~15° съедает что-то ЕЩЁ.
///
/// OverlapBox по границам MeshCollider дал мусор (колено "касается"
/// волос, талии, рук и противоположной ноги) — это ЛОЖНЫЕ срабатывания:
/// bounds у MeshCollider раздуты до 44 см.
///
/// Поэтому проверяем ИНАЧЕ: по одной отключаем группы и смотрим прирост.
///   A) Mesh колена + Mesh бедра
///   B) + сферы стопы
///   C) + палец
///   D) + всё остальное (торс, руки, другая нога)
///
/// Если A даёт ~65°, а полный набор 32° — считаем вклад каждой группы.
/// </summary>
public static class RoxyResidualDiag
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/residual_diag.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 200;   // дольше держим, чтобы точно упёрлось

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Остаток большого угла")]
    public static void Run()
    {
        R.Clear();
        Line($"# ОСТАТОК БОЛЬШОГО УГЛА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        // список групп для отключения
        var kneeMesh = Colls("Right Knee", "Left Knee");
        var legMesh = Colls("Right leg", "Left leg");
        var footSpheres = Colls("Right Foot", "Left Foot");
        var toes = Colls("Right Toe", "Left Toe");
        var torso = Colls("Spine", "Chest", "Hips");
        var arms = Colls("Left Shoulder", "Right Shoulder", "Left Arm", "Right Arm",
                         "Left Elbow", "Right Elbow", "Left Hand", "Right Hand");
        var hands = new List<Collider>();
        foreach (var b in rig.bones)
        {
            if (b == null) continue;
            if (!b.name.Contains("Index") && !b.name.Contains("Middle") &&
                !b.name.Contains("Ring") && !b.name.Contains("Pinky") &&
                !b.name.Contains("Thumb")) continue;
            hands.AddRange(b.GetComponents<Collider>());
        }
        // другая сторона целиком
        var otherLeg = new List<Collider>();
        foreach (var b in rig.bones)
        {
            if (b == null) continue;
            if (!b.name.StartsWith("Right")) continue;
            if (!b.name.Contains("leg") && !b.name.Contains("Knee") &&
                !b.name.Contains("Foot") && !b.name.Contains("Toe")) continue;
            otherLeg.AddRange(b.GetComponents<Collider>());
        }

        Line($"групп: knee={kneeMesh.Count} leg={legMesh.Count} foot={footSpheres.Count} " +
             $"toe={toes.Count} torso={torso.Count} arms={arms.Count} hands={hands.Count} otherLeg={otherLeg.Count}");
        Line("");

        float baseline = Measure("Left leg", "Left Foot", +90f);
        Line($"БАЗА (+90°, всё включено): {baseline:F1}°");
        Line("");

        Line($"{"что отключено",-44} | {"угол",7} | {"прирост",8}");
        Line("---------------------------------------------|---------|----------");

        var acc = new List<Collider>();
        var rows = new List<(string, float)>();

        void Step(string name, List<Collider> add)
        {
            acc.AddRange(add);
            var saved = Disable(acc); Physics.SyncTransforms();
            float a = Measure("Left leg", "Left Foot", +90f);
            Restore(acc, saved); Physics.SyncTransforms();
            rows.Add((name, a));
            Line($"  {name,-44} | {a,6:F1}° | {a - baseline,+7:F1}°");
        }

        Step("Mesh колена (оба)", kneeMesh);
        Step("+ Mesh бедра (оба)", legMesh);
        Step("+ сферы стопы (оба)", footSpheres);
        Step("+ пальцы ног (оба)", toes);
        Step("+ торс", torso);
        Step("+ руки", arms);
        Step("+ кисти/пальцы рук", hands);
        Step("+ противоположная нога", otherLeg);

        Line("");
        Line("=== ВЫВОД ===");
        var last = rows[rows.Count - 1];
        Line($"  полный набор: {last.Item2:F1}°");
        Line($"  цель: >80°");
        if (last.Item2 > 80f)
            Line("  Причина: КОЛЛАЙДЕРЫ. Полное отключение даёт >80°.");
        else
            Line($"  Даже без ВСЕХ коллайдеров только {last.Item2:F1}° — дело НЕ в коллайдерах,");
        Line("  а в приводе/лимитах/геометрии.");

        Finish();
    }

    static List<Collider> Colls(params string[] names)
    {
        var res = new List<Collider>();
        foreach (var n in names)
        {
            var t = Find(n);
            if (t == null) continue;
            res.AddRange(t.GetComponents<Collider>());
        }
        return res;
    }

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