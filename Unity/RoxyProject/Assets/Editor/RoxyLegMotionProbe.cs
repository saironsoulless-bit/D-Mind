using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДВИГАЕТ ЛИ ОНА НОГАМИ: амплитуда углов суставов за прогон.
///
/// ЗАМЕР (walk_trace): обученный мозг стоит 100%, наклон 2.8°, ЦМ 1.2 см,
/// но вперёд прошёл 2 см за 14 секунд — то есть СТОИТ, а не ходит.
/// При этом метрики показывали эталон 0.92, шаги 0.67.
///
/// Значит метрики обманывают: fSteps меряет путь стоп с порогом 0.5 см/кадр,
/// а стоя ровно стопа почти не двигается — 0.67 это микро-дрожание,
/// а не шаг. Надо мерить АМПЛИТУДУ: насколько градусов реально ходит
/// каждый сустав за прогон.
///
/// Критерий настоящего шага: колено должно пройти больше 20°,
/// бедро больше 10°, стопа больше 8°.
/// </summary>
public static class RoxyLegMotionProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/leg_motion.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder",
        "Neck", "Head", "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/Двигает ли она ногами")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДВИГАЕТ ЛИ ОНА НОГАМИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // ПРОГРЕВ ПРОЦЕССА
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        Compare("рабочий (стойка)", "C:/SAIRON/Roxy/Brain/roxy_62_stand.json");
        Compare("обученный (ходьба)", "C:/SAIRON/Roxy/Brain/roxy_trained.json");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Compare(string label, string brainPath)
    {
        Line($"=== {label} ===");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = MotorJoints;
        cord.brainPath = brainPath;
        cord.EnsureInit();
        cord.LoadBrain();

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line($"  мозг не подошёл: {(cord.brain != null ? cord.brain.nIn : -1)} vs {cord.SensorCount}");
            Line("");
            return;
        }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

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
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();
        cord.active = true;

        // запоминаем позу покоя суставов
        var rest = new System.Collections.Generic.Dictionary<string, Quaternion>();
        var joints = new System.Collections.Generic.Dictionary<string, ConfigurableJoint>();
        foreach (var mn in MotorJoints)
        {
            Transform t = null;
            foreach (var x in root.GetComponentsInChildren<Transform>(true))
                if (x.name == mn) { t = x; break; }
            if (t == null) continue;
            rest[mn] = t.localRotation;
            joints[mn] = t.GetComponent<ConfigurableJoint>();
        }

        var minAng = new System.Collections.Generic.Dictionary<string, float>();
        var maxAng = new System.Collections.Generic.Dictionary<string, float>();
        foreach (var mn in MotorJoints) { minAng[mn] = 999f; maxAng[mn] = -999f; }

        float h0 = rig.pelvis.position.y;
        Vector3 hip0 = rig.pelvis.position;
        float phase = 0f;
        int fallStep = -1;

        for (int i = 0; i < 900; i++)   // 15 секунд
        {
            phase += 1f / 60f / 3f;     // замедление 3x, как в обучении
            if (cord != null) cord.gaitPhase = Mathf.Repeat(phase / 1.0f, 1f);

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            // ФИКСИРУЕМ МОМЕНТ ПАДЕНИЯ — обучение видит только 10 с,
            // а падение может быть на 11-й. Тогда «высота 98%» в логе
            // означает лишь «за первые 10 секунд не упала».
            if (i > 0 && rig.pelvis.position.y < h0 * 0.70f && fallStep < 0)
            {
                fallStep = i;
                Line($"  !!! УПАЛА на {i / 60f:F1} с (высота {100f * rig.pelvis.position.y / h0:F0}%)");
            }

            if (i < 10) continue;

            foreach (var mn in MotorJoints)
            {
                if (!rest.ContainsKey(mn)) continue;
                Transform t = null;
                foreach (var x in root.GetComponentsInChildren<Transform>(true))
                    if (x.name == mn) { t = x; break; }
                if (t == null) continue;

                Quaternion delta = t.localRotation * Quaternion.Inverse(rest[mn]);
                delta.ToAngleAxis(out float aa, out Vector3 ax);
                if (aa > 180f) aa -= 360f;
                float deg = Mathf.Abs(aa);

                if (deg < minAng[mn]) minAng[mn] = deg;
                if (deg > maxAng[mn]) maxAng[mn] = deg;
            }
        }

        float fwd = Vector3.Dot(rig.pelvis.position - hip0, Vector3.forward);
        float pct = 100f * rig.pelvis.position.y / h0;

        Line($"  прошла вперёд: {fwd * 100:F1} см, конечная высота {pct:F0}%");
        Line("");
        Line($"  {"сустав",-14} | {"амплитуда",10} | вердикт");
        Line("  ---------------|------------|--------");

        int movingJoints = 0;
        foreach (var mn in MotorJoints)
        {
            if (!maxAng.ContainsKey(mn)) continue;
            float amp = maxAng[mn] - minAng[mn];
            string verdict;
            if (mn.Contains("Knee") && amp > 20f) { verdict = "ШАГАЕТ"; movingJoints++; }
            else if ((mn.Contains("leg")) && amp > 10f) { verdict = "ШАГАЕТ"; movingJoints++; }
            else if (mn.Contains("Foot") && amp > 8f) { verdict = "ШАГАЕТ"; movingJoints++; }
            else verdict = "стоит";

            Line($"  {mn,-14} | {amp,8:F1}° | {verdict}");
        }

        Line("");
        Line($"  ДВИГАЕТ НОГАМИ: {(movingJoints >= 4 ? "ДА" : $"НЕТ (только {movingJoints} суставов)")}");
        Line("");
    }
}