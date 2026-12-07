using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТЕСТ 3: ПЕРЕНОС ВЕСА МЕЖДУ НОГАМИ.
///
/// Человек в стойке постоянно микропереносит вес: одна нога нагружается,
/// другая разгружается (hip load/unload). Это основа шага.
///
/// Меряем:
///   • распределение веса между стопами (из осязания RoxySkin)
///   • амплитуду переноса: насколько вес гуляет от 50/50
///   • сколько раз она переносит вес за 20 с
///   • не падает ли при этом
///
/// Критерий этапа: уверенный перенос ≥60/40 в обе стороны, не падая.
/// </summary>
public static class RoxyWeightShiftTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/weight_shift.log";
    /// <summary>Амплитуда команды: 0.3 — то, на чём обучена.</summary>
    const float CmdAmplitude = 0.5f;   // как в обучении на поздних поколениях
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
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

    [MenuItem("Roxy/ТЕСТ 3: перенос веса")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЕСТ 3: ПЕРЕНОС ВЕСА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>();
        if (cord == null) cord = root.AddComponent<RoxySpinalCord>();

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

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        float minH = h0;

        float minShare = 1f, maxShare = 0f;
        float sumShare = 0f;
        int n = 0;
        int crossings = 0;
        bool lastSideLeft = true;

        Line("t | вес L | вес R | доля L | таз% | ЦМ см");
        Line("--|-------|-------|---------|------|------");

        for (int i = 0; i < 1200; i++)
        {
            // ПОДАЁМ КОМАНДУ ПЕРЕНОСА — иначе commandLateral = 0 и
            // измерять нечего (замер давал ровно 50/50).
            float cmd = Mathf.Sin(i * (1f / 60f) * 2f * Mathf.PI * 0.30f) * CmdAmplitude;   // частота как в обучении
            cord.commandLateral = cmd;

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, hips.position.y);

            if (i > 60)
            {
                float wl = skin.weightLeft;
                float wr = skin.weightRight;
                float tot = wl + wr;
                if (tot > 1f)
                {
                    float share = wl / tot;
                    minShare = Mathf.Min(minShare, share);
                    maxShare = Mathf.Max(maxShare, share);
                    sumShare += share;
                    n++;

                    bool sideLeft = share > 0.5f;
                    if (sideLeft != lastSideLeft) { crossings++; lastSideLeft = sideLeft; }
                }
            }

            if (i % 120 == 0)
                Line($"{i / 60f,2:F0} | {skin.weightLeft,5:F0} | {skin.weightRight,5:F0} | " +
                     $"{(skin.weightLeft + skin.weightRight > 1f ? skin.weightLeft / (skin.weightLeft + skin.weightRight) : 0.5f):F2} | " +
                     $"{100f * hips.position.y / h0,4:F0}% | {body.comError * 100:F1}");
        }

        float avgShare = n > 0 ? sumShare / n : 0.5f;

        Line("");
        Line("=== ИТОГ ===");
        Line($"  высота таза: {100f * minH / h0:F0}%");
        Line($"  доля веса на левой ноге: средняя {avgShare:F2}, " +
             $"от {minShare:F2} до {maxShare:F2}");
        Line($"  амплитуда переноса: {(maxShare - minShare) * 100:F0}% (от полного веса)");
        Line($"  смен стороны: {crossings} за 20 с");
        Line("");

        // критерий: уверенный перенос 60/40 в обе стороны
        bool strongLeft = maxShare >= 0.60f;
        bool strongRight = minShare <= 0.40f;
        bool stable = 100f * minH / h0 > 85f;

        Line($"  перенос на левую ≥60%: {(strongLeft ? "ДА" : "НЕТ")} (макс {maxShare * 100:F0}%)");
        Line($"  перенос на правую ≥60%: {(strongRight ? "ДА" : "НЕТ")} (мин {minShare * 100:F0}%)");
        Line($"  не упала: {(stable ? "ДА" : "НЕТ")}");
        Line("");
        Line(strongLeft && strongRight && stable ? "ТЕСТ 3 ПРОЙДЕН" : "ТЕСТ 3 НЕ ПРОЙДЕН");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}