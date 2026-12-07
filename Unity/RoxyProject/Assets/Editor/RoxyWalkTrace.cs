using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТРАССИРОВКА ХОДЬБЫ: когда именно она падает.
///
/// ЗАМЕР (walk_test): обученный мозг проходит 102 см вперёд за 10 с —
/// это настоящая ходьба, не топтание. Но минимальная высота 12%, то есть
/// в конце она падает. Надо понять ГДЕ: сразу, в середине или на финише.
///
/// Пишем посекундно: смещение вперёд, высота, наклон, путь стоп.
/// </summary>
public static class RoxyWalkTrace
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/walk_trace.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_trained.json";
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

    [MenuItem("Roxy/Трассировка ходьбы")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТРАССИРОВКА ХОДЬБЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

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
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = MotorJoints;
        cord.brainPath = BrainPath;
        cord.EnsureInit();
        cord.LoadBrain();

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
        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        float phase = 0f;

        Line($"исходная высота таза: {h0:F3} м");
        Line("");
        Line($"{"t",3} | {"вперёд",8} | {"высота",8} | {"наклон",7} | {"ЦМ",7}");
        Line("----|----------|----------|---------|--------");

        for (int i = 0; i < 1200; i++)   // 20 секунд
        {
            phase += 1f / 60f;
            if (cord != null && gait != null)
                cord.gaitPhase = Mathf.Repeat(phase / Mathf.Max(0.01f, gait.Duration), 1f);

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            if (i % 30 == 0)
            {
                float fwd = Vector3.Dot(rig.pelvis.position - hip0, Vector3.forward);
                float pct = 100f * rig.pelvis.position.y / h0;
                float tilt = Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg);
                Line($"{i / 60f,3:F0} | {fwd * 100,6:F1}см | {pct,6:F0}% | {tilt,5:F1}° | {body.comError * 100,5:F1}см");
            }
        }

        Line("");
        float endFwd = Vector3.Dot(rig.pelvis.position - hip0, Vector3.forward);
        Line($"ИТОГ: прошла {endFwd * 100:F0} см за 20 с");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}