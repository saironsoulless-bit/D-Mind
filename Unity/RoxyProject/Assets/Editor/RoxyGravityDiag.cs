using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ +90° ДАЁТ ТОЛЬКО 32°: проверка гравитации, коллайдеров, игнор-пар.
///
/// ЗАМЕР (hip_step_range): цель +90° -> 32.1°. Без своих коллайдеров 61.4°.
/// Подъём maxForce 1200->3000 Н НЕ помог. Значит не только сила.
///
/// Три проверки по порядку:
///   1) гравитация выключена -> если угол >80°, дело в силе
///   2) MeshCollider колена выключен -> если >80°, колено мешает
///   3) пара бедро<->колено в игнор-парах
/// </summary>
public static class RoxyGravityDiag
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/gravity_diag.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 150;

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Диагностика: гравитация и колено")]
    public static void Run()
    {
        R.Clear();
        Line($"# ГРАВИТАЦИЯ И КОЛЕНО  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        // ================= ПУНКТ 1: ГРАВИТАЦИЯ =================
        Line("================ ПУНКТ 1: ГРАВИТАЦИЯ ================");
        Line("");

        float withGravityL = Measure("Left leg", "Left Foot", +90f);
        float withGravityR = Measure("Right leg", "Right Foot", +90f);
        Line($"  гравитация ВКЛ: L={withGravityL:F1}°  R={withGravityR:F1}°");

        Physics.gravity = Vector3.zero;
        Physics.SyncTransforms();
        float noGravityL = Measure("Left leg", "Left Foot", +90f);
        float noGravityR = Measure("Right leg", "Right Foot", +90f);
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.SyncTransforms();
        Line($"  гравитация ВЫКЛ: L={noGravityL:F1}°  R={noGravityR:F1}°");
        Line($"  прирост: L={noGravityL - withGravityL:+0.0;-0.0}°  R={noGravityR - withGravityR:+0.0;-0.0}°");
        Line("");

        bool gravityIsCause = (noGravityL > 80f || noGravityR > 80f);
        Line($"  ВЕРДИКТ: {(gravityIsCause ? "ГРАВИТАЦИЯ — ПРИЧИНА (сила/жёсткость)" : "гравитация не главная причина")}");
        Line("");

        // если гравитация — причина, пробуем поднять силу и spring
        if (gravityIsCause)
        {
            Line("  Поднимаем maxForce бедра до 5000 Н...");
            SetHipForce(5000f);
            float f5L = Measure("Left leg", "Left Foot", +90f);
            float f5R = Measure("Right leg", "Right Foot", +90f);
            Line($"    maxForce 5000: L={f5L:F1}°  R={f5R:F1}°");

            if (f5L < 80f || f5R < 80f)
            {
                Line("  Поднимаем spring (kp) до 80000...");
                SetHipSpring(80000f);
                float s8L = Measure("Left leg", "Left Foot", +90f);
                float s8R = Measure("Right leg", "Right Foot", +90f);
                Line($"    kp 80000: L={s8L:F1}°  R={s8R:F1}°");
            }
            Line("");
        }

        // ================= ПУНКТ 2: MESHCOLLIDER КОЛЕНА =================
        Line("================ ПУНКТ 2: MESHCOLLIDER КОЛЕНА ================");
        Line("");

        float baseL = Measure("Left leg", "Left Foot", +90f);
        float baseR = Measure("Right leg", "Right Foot", +90f);
        Line($"  база: L={baseL:F1}°  R={baseR:F1}°");

        var kneeCols = new List<Collider>();
        foreach (var n in new[] { "Left Knee", "Right Knee" })
        {
            var t = Find(n);
            if (t != null) kneeCols.AddRange(t.GetComponents<Collider>());
        }
        var saved = Disable(kneeCols); Physics.SyncTransforms();
        float noKneeL = Measure("Left leg", "Left Foot", +90f);
        float noKneeR = Measure("Right leg", "Right Foot", +90f);
        Restore(kneeCols, saved); Physics.SyncTransforms();

        Line($"  Mesh колена ВЫКЛ: L={noKneeL:F1}°  R={noKneeR:F1}°");
        Line($"  прирост: L={noKneeL - baseL:+0.0;-0.0}°  R={noKneeR - baseR:+0.0;-0.0}°");
        Line("");

        // ================= ПУНКТ 3: ИГНОР-ПАРА БЕДРО<->КОЛЕНО =================
        Line("================ ПУНКТ 3: ИГНОР-ПАРА БЕДРО<->КОЛЕНО ================");
        Line("");

        var legT = Find("Right leg"); var kneeT = Find("Right Knee");
        if (legT != null && kneeT != null)
        {
            var lc = legT.GetComponent<Collider>();
            var kc = kneeT.GetComponent<Collider>();
            bool ignored = lc != null && kc != null && Physics.GetIgnoreCollision(lc, kc);
            Line($"  пара бедро<->колено игнорируется: {(ignored ? "ДА" : "НЕТ")}");
            Line($"  (в игнор-парах цепочка: родитель/ребёнок = 1 шаг, должно быть ДА)");
        }
        Line("");

        // ================= ИТОГ =================
        Line("================ ИТОГ ================");
        Line("");
        Line($"  гравитация вкл: L={withGravityL:F1}° R={withGravityR:F1}°");
        Line($"  гравитация выкл: L={noGravityL:F1}° R={noGravityR:F1}°");
        Line($"  Mesh колена выкл: L={noKneeL:F1}° R={noKneeR:F1}°");
        Line("");
        Line($"  цель: >80° для обеих ног");

        Finish();
    }

    static void SetHipForce(float f)
    {
        foreach (var b in rig.bones)
        {
            if (b == null) continue;
            if (b.name != "Left leg" && b.name != "Right leg") continue;
            var j = b.GetComponent<ConfigurableJoint>();
            var d = j.slerpDrive;
            d.maximumForce = f;
            j.slerpDrive = d;
        }
        Physics.SyncTransforms();
    }

    static void SetHipSpring(float s)
    {
        foreach (var b in rig.bones)
        {
            if (b == null) continue;
            if (b.name != "Left leg" && b.name != "Right leg") continue;
            var j = b.GetComponent<ConfigurableJoint>();
            var d = j.slerpDrive;
            d.positionSpring = s;
            j.slerpDrive = d;
        }
        Physics.SyncTransforms();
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
        if (d.positionSpring < 1f)
        {
            d.positionSpring = RoxyMuscles.SpringFor(group);
            d.positionDamper = RoxyMuscles.DamperFor(group);
            d.maximumForce = RoxyMuscles.ForceFor(group);
            j.slerpDrive = d;
        }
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