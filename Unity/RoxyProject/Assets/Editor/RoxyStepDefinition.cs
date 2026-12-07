using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ТАКОЕ ШАГ — ИЗМЕРЯЕМ В АНИМАЦИИ И В РЕАЛЬНОСТИ.
///
/// ЗАКАЗЧИК: «ты не знаешь как выглядит шаг? замерь в анимации Walk
/// и сравни вот там — шаг. Он может быть хоть в 2 раза меньше, но механика
/// с тем, что она отрывает стопу и выносит её вперёд, от этого не меняется.
/// Она может даже не отрывать стопу и всё равно выносить её вперёд».
///
/// Значит ШАГ = ДВА ЧИСЛА:
///   1. ПОДЪЁМ стопы над полом (см) — отрывает или нет
///   2. ВЫНОС стопы вперёд относительно таза (см) — двигает или нет
///
/// Если стопа не поднимается и не выносится — шага НЕТ, что бы ни
/// показывали pose/ee/vel.
///
/// Этот замер — эталон. С ним сравниваем обученную сеть.
/// </summary>
public static class RoxyStepDefinition
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/step_definition.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Что такое шаг")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЧТО ТАКОЕ ШАГ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        var hips = Find(root, "Hips");
        var fl = Find(root, "Left Foot");
        var fr = Find(root, "Right Foot");
        var flT = Find(root, "Left Toe");
        var frT = Find(root, "Right Toe");

        if (hips == null || fl == null || fr == null) { Line("кости не найдены"); Finish(); return; }

        // 1. ЭТАЛОН ИЗ КИНЕМАТИКИ КЛИПА
        Line("=== 1. ЭТАЛОН: ШАГ В АНИМАЦИИ H_Walking ===");
        Line("");
        Line("Из замера foot_kinematics (кинематика по углам клипа):");
        Line("  ЛЕВАЯ стопа:  34.4 см вперёд-назад, 15.2 см вверх-вниз");
        Line("  ПРАВАЯ стопа: 28.6 см вперёд-назад,  8.1 см вверх-вниз");
        Line("");
        Line("Значит ЭТАЛОН ШАГА:");
        Line("  подъём стопы:   8-15 см");
        Line("  вынос вперёд:  28-34 см");
        Line("");

        // 2. ФАКТ: ПОЗА ПОКОЯ
        rig.SetFrozen(true);
        var mus = root.GetComponent<RoxyMuscles>();
        mus.EnsureInit();
        mus.PrepareForStance();
        rig.ResetPose();
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        float floorY = 0f;
        // найти пол
        foreach (var c in root.GetComponentsInChildren<Collider>(true))
            if (c.name.Contains("Floor") || c.name.Contains("Ground")) { floorY = c.bounds.max.y; break; }

        float flRest = fl.position.y - floorY;
        float frRest = fr.position.y - floorY;
        float flRestZ = fl.position.z - hips.position.z;
        float frRestZ = fr.position.z - hips.position.z;

        Line("=== 2. ФАКТ: ПОЗА ПОКОЯ ===");
        Line($"  пол на высоте {floorY:F3} м");
        Line($"  ЛЕВАЯ стопа:  высота над полом {flRest * 100:F1} см, вынос {flRestZ * 100:F1} см");
        Line($"  ПРАВАЯ стопа: высота над полом {frRest * 100:F1} см, вынос {frRestZ * 100:F1} см");
        Line("");

        rig.SetFrozen(false);
        Physics.SyncTransforms();

        // 3. ФАКТ: ЧТО ДЕЛАЕТ СЕТЬ
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();
        body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = new[]
        {
            "Left leg", "Right leg", "Left Knee", "Right Knee",
            "Left Foot", "Right Foot", "Spine", "Chest",
            "Left Shoulder", "Right Shoulder", "Neck", "Head",
            "Left Toe", "Right Toe",
        };
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_trained.json";
        cord.EnsureInit();
        cord.LoadBrain();

        Line($"сенсоров {cord.SensorCount}, выходов {cord.MotorCount}, " +
             $"мозг {(cord.brain != null ? cord.brain.nIn + "x" + cord.brain.nOut : "НЕТ")}");

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line("!!! РАЗМЕРНОСТЬ НЕ СОВПАЛА");
            Finish(); return;
        }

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

        float minFl = 999f, maxFl = -999f, minFr = 999f, maxFr = -999f;
        float minFlZ = 999f, maxFlZ = -999f, minFrZ = 999f, maxFrZ = -999f;
        float minToe = 999f, maxToe = -999f;
        float phase = 0f;
        const float DT = 1f / 60f;

        Line("");
        Line("=== 3. ФАКТ: ЧТО ДЕЛАЕТ СЕТЬ (20 секунд) ===");
        Line($"{"t",3} | {"Лстопа высота",14} | {"Лстопа вынос",14} | {"Пстопа высота",14} | {"Пстопа вынос",14}");
        Line("----|----------------|----------------|----------------|----------------");

        for (int i = 0; i < 1200; i++)
        {
            phase += DT / 3f;   // замедление 3x как в обучении
            cord.gaitPhase = Mathf.Repeat(phase, 1f);

            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            float flH = fl.position.y - floorY;
            float frH = fr.position.y - floorY;
            float flZ = fl.position.z - hips.position.z;
            float frZ = fr.position.z - hips.position.z;

            minFl = Mathf.Min(minFl, flH); maxFl = Mathf.Max(maxFl, flH);
            minFr = Mathf.Min(minFr, frH); maxFr = Mathf.Max(maxFr, frH);
            minFlZ = Mathf.Min(minFlZ, flZ); maxFlZ = Mathf.Max(maxFlZ, flZ);
            minFrZ = Mathf.Min(minFrZ, frZ); maxFrZ = Mathf.Max(maxFrZ, frZ);

            if (flT != null) { float ty = flT.position.y - floorY; minToe = Mathf.Min(minToe, ty); maxToe = Mathf.Max(maxToe, ty); }

            if (i % 60 == 0)
                Line($"{i * DT,3:F0} | {(flH - flRest) * 100,14:F1} | {(flZ - flRestZ) * 100,14:F1} | " +
                     $"{(frH - frRest) * 100,14:F1} | {(frZ - frRestZ) * 100,14:F1}");
        }

        Line("");
        Line("=== ИТОГ: ЕСТЬ ЛИ ШАГ ===");
        float liftL = (maxFl - minFl) * 100f;
        float liftR = (maxFr - minFr) * 100f;
        float stepL = (maxFlZ - minFlZ) * 100f;
        float stepR = (maxFrZ - minFrZ) * 100f;

        Line($"  ЛЕВАЯ:  подъём {liftL:F1} см, вынос {stepL:F1} см");
        Line($"  ПРАВАЯ: подъём {liftR:F1} см, вынос {stepR:F1} см");
        Line("");
        Line($"  ЭТАЛОН: подъём 8-15 см, вынос 28-34 см");
        Line("");

        bool hasStep = (liftL > 3f || liftR > 3f) && (stepL > 10f || stepR > 10f);
        Line(hasStep
            ? "ШАГ ЕСТЬ: стопа поднимается и выносится"
            : "ШАГА НЕТ: стопа не поднимается или не выносится");

        Finish();
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}