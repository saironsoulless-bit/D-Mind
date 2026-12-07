using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РЕШАЮЩИЙ ЗАМЕР: НОГИ ИЗ КЛИПА + ТОРС ОТ СЕТИ.
///
/// ЗАМЕР (feasibility): клип сам по себе падает на 0.4 с, при любой силе
/// и любой скорости. Балансировщик тоже падает (1.5 с).
/// НО сеть держит стойку 20 секунд при 99% высоты.
///
/// Значит правильная архитектура: СЕТЬ ДЕРЖИТ ТОРС И РАВНОВЕСИЕ
/// (она это уже умеет), а НОГИ получают углы из клипа.
///
/// Проверяем ровно это:
///   • торс (Spine, Chest, Neck, Head, Shoulders) — от СЕТИ
///   • ноги (Legs, Knees, Feet) — из КЛИПА
///
/// Если пойдёт — значит ходьба достижима, и остаётся обучить сеть
/// двигать ногами вместо клипа.
/// </summary>
public static class RoxyHybridTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hybrid.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] AllJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    static readonly string[] LegJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot",
    };

    [MenuItem("Roxy/Гибрид: ноги из клипа + торс от сети")]
    public static void Run()
    {
        R.Clear();
        Line($"# ГИБРИД  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("нет эталона"); Finish(); return; }

        // ЦЕЛЬ ЦМ ВПЕРЁД — «КОНТРОЛИРУЕМОЕ ПАДЕНИЕ».
        // Заказчик: ходьба = падать вперёд и ловить себя ногой.
        // Сеть обучена СТОЯТЬ (ЦМ над стопами). Сдвигаем цель вперёд,
        // чтобы она наклонялась и шла.
        foreach (var (label, slow, gain, comFwd) in new[] {
            ("1x корр 0.10 ЦМ 8см", 1f, 0.10f, 0.08f),
            ("1x корр 0.10 ЦМ 10см", 1f, 0.10f, 0.10f),
            ("1x корр 0.05 ЦМ 10см", 1f, 0.05f, 0.10f),
            ("1x корр 0.15 ЦМ 10см", 1f, 0.15f, 0.10f),
            ("1x корр 0.10 ЦМ 12см", 1f, 0.10f, 0.12f) })
        {
            var r = Probe(gait, slow, gain > 0f, gain, comFwd);
            Line($"--- {label} ---");
            Line($"  вперёд:       {r.fwd:F2} м");
            Line($"  высота мин:   {r.minH:F0}%");
            Line($"  выносливость: {r.alive:F1} с из 20");
            Line($"  подъём стоп:  Л{r.liftL:F1} П{r.liftR:F1} см");
            Line($"  вынос стоп:   Л{r.stepL:F1} П{r.stepR:F1} см");
            Line($"  шаг: {(r.liftL > 3f || r.liftR > 3f ? "стопа отрывается" : "стопа на полу")}");
            Line("");
        }

        Line("=== ВЫВОД ===");
        Line("Если вариант 2/3/4 идёт вперёд и держит высоту >70% —");
        Line("ХОДЬБА ДОСТИЖИМА: сеть держит торс, ноги идут по клипу.");
        Line("Тогда остаётся обучить сеть двигать ногами вместо клипа.");

        Finish();
    }

    static (float fwd, float minH, float alive, float liftL, float liftR, float stepL, float stepR)
        Probe(RoxyGait gait, float slow, bool clipLegs, float gain = 0.35f, float comFwd = 0f)
    {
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
        cord.motorJoints = AllJoints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit();
        cord.LoadBrain();
        cord.clipCorrectionGain = gain;

        // СЕТЬ ТРОГАЕТ ВСЁ, НО КЛИП ДАЁТ БАЗУ.
        // Замер: исключение ног -> падение 0.4 с (сеть нужна для баланса).
        // Перезапись -> шаг есть, но падение 2.4 с (конфликт).
        // Сложение: клип база + сеть коррекция 0.35.

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line($"  размерность: {(cord.brain != null ? cord.brain.nIn : -1)} vs {cord.SensorCount}");
            return default;
        }

        body.comTargetOffset = new Vector3(0f, 0f, comFwd);
        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Vector3 start = rig.pelvis.position;

        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        float minFlY = 999f, maxFlY = -999f, minFrY = 999f, maxFrY = -999f;
        float minFlZ = 999f, maxFlZ = -999f, minFrZ = 999f, maxFrZ = -999f;
        float minH = h0, alive = 0f;
        float phase = 0f;
        const float DT = 1f / 60f;

        cord.active = true;

        for (int i = 0; i < 1200; i++)
        {
            if (clipLegs && slow > 0f)
            {
                phase += DT / slow;
                float phi = Mathf.Repeat(phase / gait.Duration, 1f);
                gait.Sample(phi * gait.Duration, out var ang);
                if (ang != null)
                {
                    // БАЗА ОТ КЛИПА — сеть добавит коррекцию поверх
                    if (cord.clipBaseAngle == null)
                        cord.clipBaseAngle = new System.Collections.Generic.Dictionary<string, float>();
                    for (int k = 0; k < LegJoints.Length; k++)
                    {
                        int col = gait.IndexOf(LegJoints[k]);
                        if (col < 0 || col >= ang.Length) continue;
                        cord.clipBaseAngle[LegJoints[k]] = ang[col];
                    }
                }
            }

            // сеть думает ПОСЛЕ подачи клипа — она может поправить
            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            float h = rig.pelvis.position.y;
            minH = Mathf.Min(minH, h);
            if (h > h0 * 0.70f) alive = i * DT;

            if (fl != null)
            {
                minFlY = Mathf.Min(minFlY, fl.position.y); maxFlY = Mathf.Max(maxFlY, fl.position.y);
                float z = fl.position.z - start.z;
                minFlZ = Mathf.Min(minFlZ, z); maxFlZ = Mathf.Max(maxFlZ, z);
            }
            if (fr != null)
            {
                minFrY = Mathf.Min(minFrY, fr.position.y); maxFrY = Mathf.Max(maxFrY, fr.position.y);
                float z = fr.position.z - start.z;
                minFrZ = Mathf.Min(minFrZ, z); maxFrZ = Mathf.Max(maxFrZ, z);
            }
        }

        return (Vector3.Dot(rig.pelvis.position - start, Vector3.forward),
                100f * minH / Mathf.Max(0.01f, h0), alive,
                (maxFlY - minFlY) * 100f, (maxFrY - minFrY) * 100f,
                (maxFlZ - minFlZ) * 100f, (maxFrZ - minFrZ) * 100f);
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}