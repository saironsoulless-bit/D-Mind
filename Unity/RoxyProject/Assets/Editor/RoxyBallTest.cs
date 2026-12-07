using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТЕСТ УСТОЙЧИВОСТИ: шары летят, ноги свободны.
///
/// ЗАКАЗЧИК: «освободить ей ноги, пусть их передвижение не штрафуется и
/// кидать в неё шары — пусть учится ловить себя ногой, выставлять её.
/// Если 1 шаг не поможет — может сделать 2ой и третий, как человек».
///
/// Критерии:
///   1. ПЕРЕЖИЛА: не упала (таз не ниже 85%) под шарами;
///   2. ДВИГАЛАСЬ: стопы смещались хотя бы на 2 см — значит пробовала шагать,
///      а не стояла статуей;
///   3. ВЕРНУЛАСЬ: финальная высота близка к исходной.
///
/// Отдельно меряем, сколько шаров попало и насколько смещались стопы.
/// Это прямая проверка «перестала быть статуей».
/// </summary>
public static class RoxyBallTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/ball_test.log";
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

    [MenuItem("Roxy/Тест устойчивости под шарами")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЕСТ УСТОЙЧИВОСТИ ПОД ШАРАМИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // сравниваем ДВА мозга: рабочий (стойка) и обученный (устойчивость)
        Compare("рабочий (стойка)", "C:/SAIRON/Roxy/Brain/roxy_brain.json");
        Compare("обученный (шары)", "C:/SAIRON/Roxy/Brain/roxy_trained.json");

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
            Line($"  мозг не подошёл: nIn={(cord.brain != null ? cord.brain.nIn : -1)} " +
                 $"сенсоров {cord.SensorCount}");
            Line("");
            return;
        }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // шары средней сложности — то, на чём учили на 20-м поколении
        rig.ballMinMass = 0.35f;
        rig.ballMaxMass = 2.5f;
        rig.ballSpeed = 7f;
        rig.spawnRadiusMin = 2.8f;
        rig.spawnRadiusMax = 3.8f;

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
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        Vector3 lf0 = lf.position, rf0 = rf.position;

        float minH = h0, maxFootMove = 0f;
        int balls = 0;

        for (int i = 0; i < 900; i++)   // 15 секунд
        {
            // 4 шара за прогон
            if (i > 90 && i % 200 == 0 && balls < 4) { rig.ThrowBall(); balls++; }

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, rig.pelvis.position.y);
            maxFootMove = Mathf.Max(maxFootMove,
                Mathf.Max((lf.position - lf0).magnitude, (rf.position - rf0).magnitude));
        }

        float hEnd = rig.pelvis.position.y;
        float minPct = 100f * minH / h0;
        float endPct = 100f * hEnd / h0;

        bool survived = minPct > 85f;
        bool stepped = maxFootMove > 0.02f;
        bool returned = endPct > 85f;

        Line($"  шаров брошено: {balls}");
        Line($"  минимальная высота: {minPct:F0}%");
        Line($"  конечная высота:    {endPct:F0}%");
        Line($"  максимальный сдвиг стопы: {maxFootMove * 100:F1} см");
        Line($"  ПЕРЕЖИЛА: {(survived ? "ДА" : "НЕТ")}");
        Line($"  ШАГАЛА:   {(stepped ? "ДА" : "НЕТ (стояла статуей)")}");
        Line($"  ВЕРНУЛАСЬ: {(returned ? "ДА" : "НЕТ")}");
        Line("");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}