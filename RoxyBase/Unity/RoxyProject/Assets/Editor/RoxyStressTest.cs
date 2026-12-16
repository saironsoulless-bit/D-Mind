using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТРЕСС-ТЕСТ СТОЙКИ: 5 импульсов 50 Н в случайных направлениях.
///
/// Критерии заказчика:
///   • возврат за < 2 с
///   • высота > 95%
///   • ЦМ < 4 см
///
/// Импульс прикладывается НЕПРЕРЫВНО 0.25 с (как толчок от человека):
/// 50 Н × 0.25 с = 12.5 Н·с. Это ощутимый, но реальный толчок —
/// не удар кувалдой. После него даём 3 с и смотрим, вернулась ли она.
///
/// Направления: вперёд, назад, влево, вправо, и одно диагональное
/// (случайное) — чтобы покрыть все оси.
/// </summary>
public static class RoxyStressTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/stress_test.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    const float FORCE = 50f;          // Н
    const float PUSH_TIME = 0.25f;    // с
    const float SETTLE_TIME = 3.0f;   // с на возврат
    const float DT = 1f / 60f;

    static RagdollRig rig;
    static RoxyMuscles mus;
    static RoxyBalance body;
    static RoxySpinalCord cord;

    [MenuItem("Roxy/Стресс-тест стойки")]
    public static void Run()
    {
        R.Clear();
        Line($"# СТРЕСС-ТЕСТ СТОЙКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"импульс {FORCE} Н, {PUSH_TIME} с, возврат до {SETTLE_TIME} с");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        for (int q = 0; q < 10; q++) Physics.Simulate(DT);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        body.externalStep = true;
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = Joints;
        cord.brainPath = BrainPath;
        cord.EnsureInit(); cord.LoadBrain();

        var tests = new (string name, Vector3 dir)[]
        {
            ("вперёд",   Vector3.forward),
            ("назад",    Vector3.back),
            ("влево",    Vector3.left),
            ("вправо",   Vector3.right),
            ("диагональ", new Vector3(0.707f, 0f, 0.707f).normalized),
        };

        Line($"{"#",2} | {"толчок",-11} | {"высота",7} | {"ЦМ макс",8} | {"возврат",8} | вердикт");
        Line("---|-------------|---------|----------|----------|--------");

        int okCount = 0;
        bool allOk = true;

        foreach (var (name, dir) in tests)
        {
            var res = RunOne(dir);
            string verdict = res.ok ? "ОК" : "ПРОВАЛ";
            if (res.ok) okCount++; else allOk = false;

            Line($"{Array.IndexOf(tests, (name, dir)) + 1,2} | {name,-11} | {res.minHeightPct,6:F0}% | " +
                 $"{res.maxComCm,7:F1} | {res.recoverTime,7:F2}с | {verdict}");
        }

        Line("");
        Line("=== ИТОГ ===");
        Line($"  прошло {okCount} из 5");
        Line($"  критерии: возврат <2с, высота >95%, ЦМ <4см");
        Line($"  СТАТУС: {(allOk ? "ОК" : "ЕСТЬ ПРОВАЛ")}");

        Finish();
    }

    struct Res { public bool ok; public float minHeightPct, maxComCm, recoverTime; }

    static Res RunOne(Vector3 dir)
    {
        // сброс в стартовую позу
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int w = 0; w < 5; w++) { Physics.Simulate(DT); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic)
            { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();

        float h0 = rig.pelvis.position.y;
        cord.active = true;

        // 2 с на устоявшуюся стойку
        for (int i = 0; i < 120; i++) { cord.Think(DT); Physics.Simulate(DT); Physics.SyncTransforms(); body.Step(DT); }

        // ищем грудь для толчка
        Transform chest = null;
        foreach (var b in rig.bones) if (b != null && b.name == "Chest") { chest = b; break; }
        var crb = chest != null ? chest.GetComponent<Rigidbody>() : rig.pelvis.GetComponent<Rigidbody>();

        // ТОЛЧОК: непрерывно 0.25 с
        int pushSteps = Mathf.RoundToInt(PUSH_TIME / DT);
        float minH = float.MaxValue, maxCom = 0f;
        for (int i = 0; i < pushSteps; i++)
        {
            if (crb != null && !crb.isKinematic) crb.AddForce(dir * FORCE, ForceMode.Force);
            cord.Think(DT); Physics.Simulate(DT); Physics.SyncTransforms(); body.Step(DT);
            minH = Mathf.Min(minH, rig.pelvis.position.y);
            maxCom = Mathf.Max(maxCom, body.comError);
        }

        // ВОЗВРАТ: до 3 с
        float recoverTime = SETTLE_TIME;
        bool recovered = false;
        int settleSteps = Mathf.RoundToInt(SETTLE_TIME / DT);
        for (int i = 0; i < settleSteps; i++)
        {
            cord.Think(DT); Physics.Simulate(DT); Physics.SyncTransforms(); body.Step(DT);
            minH = Mathf.Min(minH, rig.pelvis.position.y);
            maxCom = Mathf.Max(maxCom, body.comError);

            // вернулась = высота > 95% И ЦМ < 4 см
            if (!recovered && rig.pelvis.position.y > h0 * 0.95f && body.comError < 0.04f)
            {
                recovered = true;
                recoverTime = (i + 1) * DT;
            }
        }

        float heightPct = 100f * minH / Mathf.Max(1e-4f, h0);
        bool ok = recovered && recoverTime < 2f && heightPct > 95f && maxCom < 0.04f;
        return new Res { ok = ok, minHeightPct = heightPct, maxComCm = maxCom * 100f, recoverTime = recoverTime };
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}