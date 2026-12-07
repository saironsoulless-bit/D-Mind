using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТЕСТ ХОДЬБЫ: идёт ли она ВПЕРЁД, или топчется на месте.
///
/// ЗАЧЕМ: фитнес ходьбы = fGait * fUpright, где fGait меряет ТОЛЬКО
/// совпадение углов суставов с эталоном. Кукла может сгибать колени
/// в такт на месте и получить 0.92, НИ РАЗУ не сдвинувшись вперёд.
/// Это классический reward hacking, и его надо проверять отдельным замером.
///
/// Меряем:
///   1. СМЕЩЕНИЕ ТАЗА ВПЕРЁД (z) — прошла ли она хоть какое-то расстояние;
///   2. СДВИГ СТОП — переставляла ли ноги;
///   3. ВЫСОТА — не упала ли;
///   4. СОВПАДЕНИЕ С ЭТАЛОНОМ — повторяется ли паттерн.
///
/// Критерий ходьбы: смещение вперёд > 0.3 м И стопы переставлялись.
/// </summary>
public static class RoxyWalkTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/walk_test.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    // 10 СУСТАВОВ: добавлены плечи для работы рук в противовес ногам.
    // ЗАМЕР: тесты подавали 8 суставов, а тренер обучал на 10.
    // Спинной мозг считал SensorCount=62, тест давал 58 — мозг не совпадал
    // по размерности, EnsureInit подменял его случайным, и тест «падал».
    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder",
        "Neck", "Head", "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/Тест ходьбы")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЕСТ ХОДЬБЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Главный вопрос: идёт ВПЕРЁД или топчется на месте?");
        Line("Фитнес ходьбы меряет только углы — его можно обмануть,");
        Line("сгибая колени в такт и не двигаясь. Проверяем смещение.");
        Line("");

        Compare("рабочий (стойка)", "C:/SAIRON/Roxy/Brain/roxy_58phase.json");
        Compare("обученный (ходьба)", "C:/SAIRON/Roxy/Brain/roxy_trained.json");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Compare(string label, string brainPath)
    {
        Line($"=== {label} ===");

        // ПРОГРЕВ ПРОЦЕССА — ОБЯЗАТЕЛЕН В BATCHMODE.
        //
        // ЗАМЕР: первый OpenScene в batchmode НЕ активирует сцену полностью —
        // компоненты не получают Awake, физика не инициализирована.
        // Результат: первый прогон 17%, второй и третий — 99%. Тот же мозг,
        // та же поза, та же сцена. Это стоило нескольких часов поиска
        // несуществующих ошибок в мозге и обучении.
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("  ROXY_MASTER не найден"); return; }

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
            Line($"  мозг не подошёл: nIn={(cord.brain != null ? cord.brain.nIn : -1)}, " +
                 $"сенсоров {cord.SensorCount}");
            Line("");
            return;
        }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();             // применить ширину стойки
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

        float h0 = rig.pelvis.position.y;
        Vector3 hip0 = rig.pelvis.position;
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        Vector3 lf0 = lf.position, rf0 = rf.position;

        // эталон для сравнения паттерна
        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        var restRot = new System.Collections.Generic.Dictionary<string, Quaternion>();
        foreach (var mn in MotorJoints)
        {
            var mt = Find(root, mn);
            if (mt != null) restRot[mn] = mt.localRotation;
        }

        float minH = h0;
        float footTravelL = 0f, footTravelR = 0f;
        float gaitErr = 0f; int gaitN = 0;
        float phase = 0f;
        Vector3 lastL = lf0, lastR = rf0;

        for (int i = 0; i < 600; i++)   // 10 секунд
        {
            phase += 1f / 60f;
            if (cord != null && gait != null)
                cord.gaitPhase = Mathf.Repeat(phase / Mathf.Max(0.01f, gait.Duration), 1f);

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, rig.pelvis.position.y);
            footTravelL += (lf.position - lastL).magnitude;
            footTravelR += (rf.position - lastR).magnitude;
            lastL = lf.position; lastR = rf.position;

            // совпадение с эталоном
            if (gait != null && i > 10)
            {
                gait.Sample(phase, out var gAng);
                for (int gi = 0; gi < MotorJoints.Length; gi++)
                {
                    int col = gait.IndexOf(MotorJoints[gi]);
                    if (col < 0) continue;
                    var jt = Find(root, MotorJoints[gi]);
                    if (jt == null) continue;
                    var jj = jt.GetComponent<ConfigurableJoint>();
                    if (jj == null || !restRot.TryGetValue(MotorJoints[gi], out var rq)) continue;

                    Quaternion delta = jt.localRotation * Quaternion.Inverse(rq);
                    Vector3 ax = jj.axis.normalized;
                    float a = 2f * Mathf.Atan2(
                        Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), ax), delta.w);
                    float act = a * Mathf.Rad2Deg;

                    gaitErr += Mathf.Min(1f, Mathf.Abs(act - gAng[col]) / 90f);
                    gaitN++;
                }
            }
        }

        Vector3 hipEnd = rig.pelvis.position;
        float forward = Vector3.Dot(hipEnd - hip0, Vector3.forward);
        float lateral = Vector3.Dot(hipEnd - hip0, Vector3.right);
        float minPct = 100f * minH / h0;
        float match = gaitN > 0 ? 1f - gaitErr / gaitN : 0f;

        Line($"  смещение таза ВПЕРЁД: {forward * 100:F1} см");
        Line($"  смещение таза вбок:   {lateral * 100:F1} см");
        Line($"  суммарный путь стоп:  L {footTravelL * 100:F0} см, R {footTravelR * 100:F0} см");
        Line($"  минимальная высота:   {minPct:F0}%");
        Line($"  совпадение с эталоном: {match:F2}");
        Line("");
        Line($"  ИДЁТ ВПЕРЁД: {(forward > 0.3f ? "ДА" : "НЕТ (топчется на месте)")}");
        Line($"  ПЕРЕСТАВЛЯЕТ НОГИ: {(footTravelL > 0.3f && footTravelR > 0.3f ? "ДА" : "НЕТ")}");
        Line($"  НЕ УПАЛА: {(minPct > 70f ? "ДА" : "НЕТ")}");
        Line("");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}