using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАМЕР ОСЕЙ БЁДЕР ПО ТРЁМ КРИТЕРИЯМ ЗАКАЗЧИКА.
///
/// 1) primary +25°: вперёд должно быть > 15 см, вбок < 5 см. Обе ноги.
/// 2) primary −25°: назад должно быть > 10 см. Обе ноги.
/// 3) secondary +25°: вбок. Если > 20 см — swing1 слишком большой.
///
/// Затем (если всё в норме) — расширение лимитов и повторный замер
/// на +90° и −25°.
///
/// Условия честного замера:
///   • rig.SetFrozen(false) — иначе тела kinematic и всё даёт 0
///   • mus.RestoreAll() — иначе spring=0
///   • таз кинематический — тело не падает, конечность свободна
///   • перед каждой пробой: ResetPose + RelaxAll + обнуление скоростей + покой
///   • меряем МИРОВЫЕ координаты стопы
/// </summary>
public static class RoxyHipAxisVerify
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hip_verify.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 120;

    [MenuItem("Roxy/Замер осей бёдер")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЗАМЕР ОСЕЙ БЁДЕР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();
        foreach (var d in UnityEngine.Object.FindObjectsByType<RoxyDriver>(FindObjectsSortMode.None))
            d.enabled = false;
        rig.SetFrozen(false);
        mus.RestoreAll();
        Physics.SyncTransforms();

        var pelvisRb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        if (pelvisRb != null) pelvisRb.isKinematic = true;

        // ---- показать оси ----
        Line("=== ОСИ БЁДЕР ===");
        var legs = new (string hip, string foot)[] {
            ("Left leg", "Left Foot"), ("Right leg", "Right Foot") };
        foreach (var (hip, foot) in legs)
        {
            var ht = Find(rig, hip); var j = ht != null ? ht.GetComponent<ConfigurableJoint>() : null;
            if (j == null) continue;
            Vector3 wP = ht.TransformDirection(j.axis.normalized);
            Vector3 wS = ht.TransformDirection(j.secondaryAxis.normalized);
            Line($"  {hip}: primary мир ({wP.x,6:F3},{wP.y,6:F3},{wP.z,6:F3})  " +
                 $"secondary мир ({wS.x,6:F3},{wS.y,6:F3},{wS.z,6:F3})");
            Line($"    лимит {j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}  " +
                 $"swing1={j.angularYLimit.limit:F0} swing2={j.angularZLimit.limit:F0}");
        }
        Line("");

        // ---- КРИТЕРИЙ 1 и 2: primary ±25° ----
        Line("=== КРИТЕРИЙ 1: primary +25° (вперёд > 15 см, вбок < 5 см) ===");
        Line($"{"нога",-11} | {"угол",7} | {"вперёд Z",9} | {"вбок X",8} | {"верт Y",8} | вердикт");
        Line("------------|---------|-----------|----------|----------|--------");

        bool crit1 = true;
        var store = new System.Collections.Generic.Dictionary<string, (float fwd, float back)>();

        foreach (var (hip, foot) in legs)
        {
            var ht = Find(rig, hip); var ft = Find(rig, foot);
            if (ht == null || ft == null) continue;
            var j = ht.GetComponent<ConfigurableJoint>();

            var plus = Probe(rig, mus, ht, ft, j, j.axis.normalized, +25f);
            string v1 = (plus.dz > 15f && Mathf.Abs(plus.dx) < 5f) ? "ОК" : "НЕ ПРОШЁЛ";
            if (v1 != "ОК") crit1 = false;
            Line($"  {hip,-11} | {plus.angle,7:F1} | {plus.dz,9:F1} | {plus.dx,8:F1} | {plus.dy,8:F1} | {v1}");

            var minus = Probe(rig, mus, ht, ft, j, j.axis.normalized, -25f);
            store[hip] = (plus.dz, minus.dz);
        }
        Line("");

        Line("=== КРИТЕРИЙ 2: primary -25° (назад > 10 см) ===");
        Line($"{"нога",-11} | {"назад Z",9} | вердикт");
        Line("------------|-----------|--------");
        bool crit2 = true;
        foreach (var (hip, foot) in legs)
        {
            if (!store.ContainsKey(hip)) continue;
            float back = store[hip].back;
            string v = back < -10f ? "ОК" : "НЕ ПРОШЁЛ";
            if (v != "ОК") crit2 = false;
            Line($"  {hip,-11} | {back,9:F1} | {v}");
        }
        Line("");

        // ---- КРИТЕРИЙ 3: secondary +25° ----
        Line("=== КРИТЕРИЙ 3: secondary +25° (вбок; >20 см = swing1 велик) ===");
        Line($"{"нога",-11} | {"угол",7} | {"вбок X",8} | {"вперёд Z",9} | {"swing1",7} | вердикт");
        Line("------------|---------|----------|-----------|---------|--------");
        bool swingTooBig = false;
        foreach (var (hip, foot) in legs)
        {
            var ht = Find(rig, hip); var ft = Find(rig, foot);
            if (ht == null || ft == null) continue;
            var j = ht.GetComponent<ConfigurableJoint>();

            var s = Probe(rig, mus, ht, ft, j, j.secondaryAxis.normalized, +25f);
            string v = Mathf.Abs(s.dx) > 20f ? "swing1 СЛИШКОМ БОЛЬШОЙ" : "ок";
            if (v != "ок") swingTooBig = true;
            Line($"  {hip,-11} | {s.angle,7:F1} | {s.dx,8:F1} | {s.dz,9:F1} | " +
                 $"{j.angularYLimit.limit,7:F0} | {v}");
        }
        Line("");

        Line("=== ИТОГ КРИТЕРИЕВ ===");
        Line($"  Критерий 1 (вперёд>15, вбок<5): {(crit1 ? "ПРОЙДЕН" : "НЕ ПРОЙДЕН")}");
        Line($"  Критерий 2 (назад>10):          {(crit2 ? "ПРОЙДЕН" : "НЕ ПРОЙДЕН")}");
        Line($"  Критерий 3 (вбок<=20):          {(swingTooBig ? "НЕ ПРОЙДЕН" : "ПРОЙДЕН")}");
        Line("");

        // ---- ЗАМЕР НА БОЛЬШИХ УГЛАХ (текущие лимиты ±25) ----
        Line("=== ЗАМЕР НА БОЛЬШИХ УГЛАХ (текущий лимит ±25°) ===");
        Line("  (цель +90° сейчас недостижима — лимит 25°)");
        foreach (var (hip, foot) in legs)
        {
            var ht = Find(rig, hip); var ft = Find(rig, foot);
            if (ht == null || ft == null) continue;
            var j = ht.GetComponent<ConfigurableJoint>();
            var big = Probe(rig, mus, ht, ft, j, j.axis.normalized, +90f);
            var back = Probe(rig, mus, ht, ft, j, j.axis.normalized, -25f);
            Line($"  {hip}: цель +90° -> {big.angle:F1}° вперёд {big.dz:F1} см | " +
                 $"цель -25° -> назад {back.dz:F1} см");
        }

        Finish();
    }

    struct PR { public float angle, dx, dy, dz; }

    static PR Probe(RagdollRig rig, RoxyMuscles mus, Transform bone, Transform eff,
                    ConfigurableJoint j, Vector3 axisLocal, float targetDeg)
    {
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

        // привод в рабочее состояние
        string group = RoxyMuscles.GroupOf(bone.name) ?? "hip";
        var d = j.slerpDrive;
        d.positionSpring = RoxyMuscles.SpringFor(group);
        d.positionDamper = RoxyMuscles.DamperFor(group);
        d.maximumForce = RoxyMuscles.ForceFor(group);
        j.slerpDrive = d;
        j.rotationDriveMode = RotationDriveMode.Slerp;
        Physics.SyncTransforms();

        Quaternion rest = bone.localRotation;
        Vector3 p0 = eff.position;

        j.targetRotation = Quaternion.AngleAxis(targetDeg, axisLocal);
        Physics.SyncTransforms();
        for (int s = 0; s < DRIVE; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        Quaternion delta = bone.localRotation * Quaternion.Inverse(rest);
        float a = 2f * Mathf.Atan2(
            Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), axisLocal.normalized),
            delta.w) * Mathf.Rad2Deg;
        if (a > 180f) a -= 360f;
        if (a < -180f) a += 360f;

        Vector3 dd = eff.position - p0;
        return new PR { angle = a, dx = dd.x * 100f, dy = dd.y * 100f, dz = dd.z * 100f };
    }

    static Transform Find(RagdollRig rig, string name)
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