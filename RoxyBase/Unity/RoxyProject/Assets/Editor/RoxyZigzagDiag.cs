using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ postureSide НЕ ПАДАЕТ: ЗИГЗАГ ИЛИ НАКЛОН?
///
/// ЗАМЕР (posture_audit при шее 4500 Н):
///   спина→грудь: вбок +1.5 см
///   грудь→шея:   вбок -2.9 см
///   шея→голова:  вбок +1.7 см
///   сумма |углов| = 27.5°
///   НО сдвиг головы от таза = 0.2 см
///
/// Значит торс НЕ наклонён — он ЗИГЗАГОМ: вправо, влево, вправо.
/// Сумма абсолютных углов большая, а результирующее смещение нулевое.
///
/// Проверяем: сеть КОМАНДУЕТ зигзаг (targetRotation != 0) или это
/// физика гнёт кости при нулевых командах?
/// </summary>
public static class RoxyZigzagDiag
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/zigzag_diag.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Диагностика зигзага торса")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЗИГЗАГ ТОРСА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        body.externalStep = true;
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = Joints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit(); cord.LoadBrain();

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int w = 0; w < 5; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic)
            { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();
        cord.active = true;

        var pel = rig.pelvis;
        var sp = Find("Spine"); var ch = Find("Chest");
        var nk = Find("Neck"); var hd = Find("Head");

        // === ПОЗА ПОКОЯ: углы звеньев ===
        Line("================ 1. ПОЗА ПОКОЯ (эталон) ================");
        Line($"{"звено",-16} | {"вбок X,см",10} | {"вперёд Z,см",12} | {"угол вбок",10}");
        Line("-----------------|------------|--------------|-----------");

        void Rest(string label, Transform a, Transform b)
        {
            if (a == null || b == null) return;
            Vector3 v = b.position - a.position;
            float side = Mathf.Atan2(v.x, Mathf.Abs(v.y) + 1e-6f) * Mathf.Rad2Deg;
            Line($"  {label,-15} | {v.x * 100,9:F1} | {v.z * 100,11:F1} | {side,9:F1}°");
        }
        Rest("таз→спина", pel, sp);
        Rest("спина→грудь", sp, ch);
        Rest("грудь→шея", ch, nk);
        Rest("шея→голова", nk, hd);
        Line("");

        // === ПОСЛЕ 10 с сети: углы + КОМАНДЫ ===
        for (int i = 0; i < 600; i++) { cord.Think(1f / 60f); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); body.Step(1f / 60f); }

        Line("================ 2. ПОСЛЕ 10 с СЕТИ ================");
        Line($"{"звено",-16} | {"вбок X,см",10} | {"вперёд Z,см",12} | {"угол вбок",10}");
        Line("-----------------|------------|--------------|-----------");
        Rest("таз→спина", pel, sp);
        Rest("спина→грудь", sp, ch);
        Rest("грудь→шея", ch, nk);
        Rest("шея→голова", nk, hd);
        Line("");

        Line("=== СЕТЬ КОМАНДУЕТ ЗИГЗАГ? (targetRotation) ===");
        Line($"{"сустав",-10} | {"target угол",12} | {"факт угол",10} | {"ось",20}");
        Line("-----------|--------------|------------|--------------------");
        foreach (var n in new[] { "Spine", "Chest", "Neck", "Head" })
        {
            var t = Find(n);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            float ta = j.targetRotation.eulerAngles.magnitude;
            // угол target относительно identity
            float tAngle = Quaternion.Angle(j.targetRotation, Quaternion.identity);
            // факт: отклонение от rest
            float fAngle = Quaternion.Angle(t.localRotation, t.GetComponent<Rigidbody>() != null
                ? Quaternion.identity : Quaternion.identity);
            Line($"  {n,-9} | {tAngle,11:F1}° | {(t.localRotation.eulerAngles.x > 180 ? t.localRotation.eulerAngles.x - 360 : t.localRotation.eulerAngles.x),9:F1}° | " +
                 $"({j.axis.x:F2},{j.axis.y:F2},{j.axis.z:F2})");
        }
        Line("");

        Line("=== АКТИВАЦИЯ ПО КАЖДОМУ ===");
        foreach (var n in new[] { "Spine", "Chest", "Neck", "Head" })
        {
            var t = Find(n);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            string g = RoxyMuscles.GroupOf(n) ?? "?";
            float maxF = RoxyMuscles.ForceFor(g);
            Line($"  {n,-9}: группа={g,-8} force={j.slerpDrive.maximumForce,6:F0}/{maxF:F0} " +
                 $"активация={j.slerpDrive.maximumForce / Mathf.Max(1f, maxF):F2}");
        }
        Line("");

        Line("=== ВЫВОД ===");
        Line($"  сдвиг головы от таза: {(hd.position.x - pel.position.x) * 100:F1} см");
        float a1 = Mathf.Abs(Mathf.Atan2((ch.position - sp.position).x, Mathf.Abs((ch.position - sp.position).y)) * Mathf.Rad2Deg);
        float a2 = Mathf.Abs(Mathf.Atan2((nk.position - ch.position).x, Mathf.Abs((nk.position - ch.position).y)) * Mathf.Rad2Deg);
        float a3 = Mathf.Abs(Mathf.Atan2((hd.position - nk.position).x, Mathf.Abs((hd.position - nk.position).y)) * Mathf.Rad2Deg);
        Line("  звенья: " + a1.ToString("F1") + " + " + a2.ToString("F1") + " + " + a3.ToString("F1") + " = " + (a1 + a2 + a3).ToString("F1") + "°");

        Finish();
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