using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТРЕНЕР ДВУХ ПАРАМЕТРОВ: ДОЛЯ КОРРЕКЦИИ + СДВИГ ЦМ.
///
/// ЗАМЕР (hybrid, ручной перебор):
///   коррекция 0.25, ЦМ 0 см   -> 2.1 с, падение
///   коррекция 0.10, ЦМ 10 см  -> 6.2 с, шаг есть (вынос 44 см)
///
/// Значит правильная архитектура: КЛИП ФИКСИРОВАН (даёт шаг),
/// СЕТЬ ДЕРЖИТ ТОРС (уже умеет, стойка 99%), а обучаются ВСЕГО 2 ЧИСЛА:
///   • clipCorrectionGain — насколько сеть поправляет клип
///   • comTargetOffsetZ   — насколько вперёд держать ЦМ
///
/// Это задача в 20 раз меньше, чем 42 выхода. И она решаема:
/// пространство поиска 2D, а не 42D.
/// </summary>
public static class RoxyWalkTuner
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/tuner.log";
    const string ResultPath = "C:/SAIRON/Roxy/Brain/walk_tuning.json";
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

    const int POP = 16;
    const int GENS = 30;
    const int STEPS = 900;   // 15 секунд

    [MenuItem("Roxy/Тюнер ходьбы (2 параметра)")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЮНЕР ХОДЬБЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"популяция {POP}, поколений {GENS}, эпизод {STEPS / 60f:F0} с");
        Line("");

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("нет эталона"); Finish(); return; }

        var rng = new System.Random(12345);

        // геном: [gain, comZ]
        var pop = new float[POP, 2];
        for (int i = 0; i < POP; i++)
        {
            pop[i, 0] = 0.02f + (float)rng.NextDouble() * 0.40f;   // gain 0.02..0.42
            pop[i, 1] = (float)rng.NextDouble() * 0.20f;           // comZ 0..0.20
        }

        var best = new float[2];
        float bestFit = -1f;

        for (int gen = 1; gen <= GENS; gen++)
        {
            var fit = new float[POP];
            var det = new string[POP];

            for (int i = 0; i < POP; i++)
            {
                var r = Eval(gait, pop[i, 0], pop[i, 1]);
                fit[i] = r.fit;
                det[i] = $"t={r.alive:F1}с fwd={r.fwd:F2}м вынос={r.step:F0}см подъём={r.lift:F0}см";
            }

            // отбор
            var idx = new int[POP];
            for (int i = 0; i < POP; i++) idx[i] = i;
            Array.Sort((float[])fit.Clone(), idx);
            Array.Reverse(idx);

            if (fit[idx[0]] > bestFit)
            {
                bestFit = fit[idx[0]];
                best[0] = pop[idx[0], 0];
                best[1] = pop[idx[0], 1];
            }

            if (gen % 3 == 0 || gen == 1)
                Line($"пок {gen,3}: лучший {fit[idx[0]]:F3} рекорд {bestFit:F3} | " +
                     $"gain {pop[idx[0], 0]:F3} ЦМ {pop[idx[0], 1] * 100:F0}см | {det[idx[0]]}");

            // размножение
            var next = new float[POP, 2];
            for (int i = 0; i < POP; i++)
            {
                if (i < 4)   // элита
                {
                    next[i, 0] = pop[idx[i], 0];
                    next[i, 1] = pop[idx[i], 1];
                }
                else
                {
                    int p = idx[rng.Next(0, POP / 2)];
                    next[i, 0] = Mathf.Clamp(pop[p, 0] + (float)(rng.NextDouble() * 2 - 1) * 0.05f, 0.01f, 0.6f);
                    next[i, 1] = Mathf.Clamp(pop[p, 1] + (float)(rng.NextDouble() * 2 - 1) * 0.03f, 0f, 0.25f);
                }
            }
            pop = next;
        }

        Line("");
        Line($"=== ЛУЧШИЙ РЕЗУЛЬТАТ ===");
        Line($"  gain = {best[0]:F4}");
        Line($"  comTargetOffsetZ = {best[1]:F4} м ({best[1] * 100:F1} см)");
        Line($"  фитнес = {bestFit:F3}");

        // сохранить
        Directory.CreateDirectory(Path.GetDirectoryName(ResultPath));
        var inv = CultureInfo.InvariantCulture;
        File.WriteAllText(ResultPath, string.Format(inv,
            "{{\n  \"clipCorrectionGain\": {0:F4},\n  \"comTargetOffsetZ\": {1:F4},\n  \"fitness\": {2:F4}\n}}\n",
            best[0], best[1], bestFit));
        Line($"  сохранено: {ResultPath}");

        Finish();
    }

    struct Res { public float fit, alive, fwd, step, lift; }

    static Res Eval(RoxyGait gait, float gain, float comZ)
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
        body.comTargetOffset = new Vector3(0f, 0f, comZ);

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        { Line("!!! размерность"); return default; }

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Vector3 start = rig.pelvis.position;

        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        float minFlZ = 999f, maxFlZ = -999f, minFrZ = 999f, maxFrZ = -999f;
        float minFlY = 999f, maxFlY = -999f, minFrY = 999f, maxFrY = -999f;
        float alive = 0f, minH = h0;
        bool fell = false;
        float phase = 0f;
        const float DT = 1f / 60f;

        // СБРОС СОСТОЯНИЯ ПЕРЕД КАЖДЫМ ЭПИЗОДОМ.
        // ЗАМЕР (расхождение): тюнер давал 8.8 с, а тест с теми же
        // параметрами — 2.1 с. Причина: clipBaseAngle НЕ сбрасывался,
        // и значения от предыдущей особи протекали в следующий эпизод.
        // 480 эпизодов подряд накапливали мусор.
        cord.clipBaseAngle = new Dictionary<string, float>();
        cord.active = true;

        for (int i = 0; i < STEPS; i++)
        {
            phase += DT;
            float phi = Mathf.Repeat(phase / gait.Duration, 1f);
            gait.Sample(phi * gait.Duration, out var ang);
            if (ang != null)
            {
                for (int k = 0; k < LegJoints.Length; k++)
                {
                    int col = gait.IndexOf(LegJoints[k]);
                    if (col < 0 || col >= ang.Length) continue;
                    cord.clipBaseAngle[LegJoints[k]] = ang[col];
                }
            }

            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            float h = rig.pelvis.position.y;
            minH = Mathf.Min(minH, h);
            // НЕПРЕРЫВНОЕ ВРЕМЯ ДО ПЕРВОГО ПАДЕНИЯ.
            //
            // БАГ: было if (h > h0*0.70f) alive = i*DT — это ПОСЛЕДНИЙ
            // момент выше 70%, а не время ходьбы. Если она падает на 2 с,
            // отскакивает на 10 с и снова падает — alive = 10, хотя ходила 2.
            // Из-за этого тюнер показывал 14.5 с там, где реально 2.1 с.
            if (!fell && h < h0 * 0.70f) fell = true;
            if (!fell) alive = (i + 1) * DT;

            if (fl != null)
            {
                float z = fl.position.z - start.z;
                minFlZ = Mathf.Min(minFlZ, z); maxFlZ = Mathf.Max(maxFlZ, z);
                minFlY = Mathf.Min(minFlY, fl.position.y); maxFlY = Mathf.Max(maxFlY, fl.position.y);
            }
            if (fr != null)
            {
                float z = fr.position.z - start.z;
                minFrZ = Mathf.Min(minFrZ, z); maxFrZ = Mathf.Max(maxFrZ, z);
                minFrY = Mathf.Min(minFrY, fr.position.y); maxFrY = Mathf.Max(maxFrY, fr.position.y);
            }
        }

        float fwd = Vector3.Dot(rig.pelvis.position - start, Vector3.forward);
        float step = Mathf.Max(maxFlZ - minFlZ, maxFrZ - minFrZ) * 100f;
        float lift = Mathf.Max(maxFlY - minFlY, maxFrY - minFrY) * 100f;

        // ФИТНЕС: время на ногах — главное. Плюс продвижение и шаг.
        float fTime = Mathf.Clamp01(alive / (STEPS * DT));
        float fFwd = Mathf.Clamp01(fwd / 3f);
        float fStep = Mathf.Clamp01(step / 30f);
        float fLift = Mathf.Clamp01(lift / 10f);

        // ШАГ — УСЛОВИЕ ДОПУСКА: нет выноса — нет очков
        float fit = fStep < 0.3f ? 0f
                  : (0.55f * fTime + 0.25f * fFwd + 0.15f * fStep + 0.05f * fLift);

        return new Res { fit = fit, alive = alive, fwd = fwd, step = step, lift = lift };
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}