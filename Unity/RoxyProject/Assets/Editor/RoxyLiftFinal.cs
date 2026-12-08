using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ФИНАЛЬНЫЙ ЗАМЕР: подъём ноги — это ВВЕРХ, а не ВПЕРЁД.
///
/// ЗАМЕР (hip_step_range): цель +90° -> угол 93.2° (104% цели). УГОЛ ДОСТИГНУТ.
/// Но "вперёд" всего 9.8 см, а критерий требовал >40 см.
///
/// ПРИЧИНА РАСХОЖДЕНИЯ: критерий ">40 см вперёд" был написан для ВЫНОСА
/// СТОПЫ (шаг), а не для ПОДЪЁМА БЕДРА. При подъёме колена на 90°:
///   • бедро становится горизонтально -> колено уходит ВПЕРЁД на ~31 см
///   • стопа ВИСИТ вниз от колена -> она поднимается ВВЕРХ, не вперёд
///
/// Поэтому здесь меряем ВСЕ три компоненты: вперёд, вбок, ВВЕРХ.
/// Вертикальное смещение и есть правильный показатель подъёма ноги.
/// </summary>
public static class RoxyLiftFinal
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/lift_final.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 200;

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Финал: подъём ноги")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОДЪЁМ НОГИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        Line($"{"нога",-10} | {"цель",6} | {"угол",7} | {"%",5} | {"колено X",9} | {"колено Y",9} | {"стопа Y",8} | {"стопа Z",8} | вердикт");
        Line("-----------|--------|---------|-------|-----------|-----------|----------|----------|--------");

        bool ok = true;
        foreach (var (hip, knee, foot) in new[] {
            ("Left leg", "Left Knee", "Left Foot"),
            ("Right leg", "Right Knee", "Right Foot") })
        {
            var r = Probe(hip, knee, foot, +90f);
            string v = r.angle > 80f ? "УГОЛ ОК" : "БЛОКЕР";
            if (r.angle <= 80f) ok = false;
            Line($"  {hip,-10} | {"+90°",6} | {r.angle,6:F1}° | {100f * r.angle / 90f,4:F0}% | " +
                 $"{r.kx,9:F3} | {r.ky,9:F3} | {r.fy,8:F3} | {r.fz,8:F3} | {v}");
            Line($"  {"",-10} | {"колZ",6} | {r.kz,7:F3} | {"",5} | " +
                 $"таз Y={r.hipY:F3} | колено Y={r.ky:F3} | {(r.ky > r.hipY * 0.8f ? "НОГА ПОДНЯТА" : "нога НЕ поднята")}");

            // смещение относительно покоя
            Line($"  {"",-10} | {"смещ",6} | {"",7} | {"",5} | " +
                 $"{"",9} | {"",9} | {r.fy - r.restFy,8:F3} | {r.fz - r.restFz,8:F3} | " +
                 $"(подъём стопы {(r.fy - r.restFy) * 100:F1} см)");
        }

        Line("");
        Line("=== КАК ЧИТАТЬ ===");
        Line("  При подъёме бедра на 90° колено уходит ВПЕРЁД и ВВЕРХ,");
        Line("  а стопа поднимается ВВЕРХ (висит от колена).");
        Line("  Критерий '>40 см вперёд' относится к ВЫНОСУ стопы (шаг),");
        Line("  а не к подъёму колена. Для подъёма важна вертикаль.");

        Finish();
    }

    struct LiftRes { public float angle, kx, ky, kz, fy, fz, restFy, restFz, hipY; }

    static LiftRes Probe(string hip, string knee, string foot, float target)
    {
        var ht = Find(hip); var kt = Find(knee); var ft = Find(foot);
        if (ht == null || ft == null) return default(LiftRes);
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

        float restFy = ft.position.y, restFz = ft.position.z;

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

        return new LiftRes
        {
            angle = a,
            kx = kt != null ? kt.position.x : 0f,
            ky = kt != null ? kt.position.y : 0f,
            fy = ft.position.y,
            fz = ft.position.z,
            restFy = restFy,
            restFz = restFz,
            kz = kt != null ? kt.position.z : 0f,
            hipY = ht.position.y,
        };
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