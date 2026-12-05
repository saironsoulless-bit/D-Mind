using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ОБУЧЕНИЕ НЕЙРОСЕТИ СТОЯТЬ.
///
/// Эволюционная стратегия (μ+λ): потому что физика недифференцируема.
/// Никаких скриптовых правил баланса — сеть сама находит, какую мышцу
/// и на сколько напрягать.
///
/// ФИТНЕС (что значит «стоять смирно»):
///   • высота таза держится (не проседает)
///   • ЦМ над опорой (ошибка мала)
///   • корпус вертикален
///   • НЕТ ДЁРГАНИЙ: минимальные скорости всех тел
///   • нет шагов: стопы не поднимаются
///
/// Тест по ТЗ: нейтральная стойка, руки по швам, БЕЗ движений, 10 секунд.
/// </summary>
public static class RoxyTrainer
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    const string OutLog = "C:/SAIRON/Roxy/Docs/train.log";

    // ---------- параметры обучения ----------
    const int POP = 40;            // особей в поколении
    const int ELITE = 8;           // сколько выживает
    const int GENERATIONS = 400;
    const int STEPS = 600;         // 10 секунд при 60 Гц
    const float DT = 1f / 60f;
    const int HIDDEN = 32;

    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Обучить нейросеть стоять")]
    public static void Train() => RunTraining(0, GENERATIONS, 1);

    /// <summary>
    /// Обучение. seed — для воспроизводимости, gens — сколько поколений.
    /// </summary>
    public static void RunTraining(int seed, int gens, int workers)
    {
        R.Clear();
        Line($"# ОБУЧЕНИЕ НЕЙРОСЕТИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"популяция {POP}, элита {ELITE}, поколений {gens}, шагов {STEPS}");

        var rng = new System.Random(seed == 0 ? 12345 : seed);

        // загрузить лучший мозг, если есть
        var best = RoxyBrain.Load(BrainPath);
        if (best == null || best.nIn != Sensors || best.nOut != Motors)
        {
            best = new RoxyBrain(Sensors, HIDDEN, Motors);
            best.Randomize(rng);
            Line($"мозг создан заново: {Sensors}->{HIDDEN}->{Motors}, весов {best.WeightCount}");
        }
        else
        {
            Line($"мозг загружен: весов {best.WeightCount}");
        }

        float bestFitness = float.NegativeInfinity;
        var bestWeights = best.GetWeights();
        int nW = bestWeights.Length;

        // адаптивная сила мутации
        float sigma = 0.15f;

        for (int gen = 1; gen <= gens; gen++)
        {
            // --- построить популяцию ---
            var cands = new List<float[]>(POP);
            cands.Add((float[])bestWeights.Clone());     // элита: текущий лучший

            for (int i = 1; i < POP; i++)
            {
                var w = (float[])bestWeights.Clone();
                // мутация: часть весов меняется
                float s = sigma * (i < ELITE ? 0.5f : 1f);
                for (int k = 0; k < nW; k++)
                {
                    if (rng.NextDouble() < 0.25)
                        w[k] += (float)((rng.NextDouble() * 2 - 1) * s);
                }
                cands.Add(w);
            }

            // --- оценить ---
            var scores = new float[POP];
            for (int i = 0; i < POP; i++)
            {
                scores[i] = Evaluate(cands[i]);
                if (scores[i] > bestFitness)
                {
                    bestFitness = scores[i];
                    bestWeights = (float[])cands[i].Clone();
                }
            }

            // --- отбор лучших ---
            var order = Enumerable.Range(0, POP).OrderByDescending(i => scores[i]).ToArray();
            var next = new List<float[]>();
            for (int i = 0; i < ELITE; i++) next.Add(cands[order[i]]);

            // скрещивание элиты
            while (next.Count < POP)
            {
                var a = next[rng.Next(ELITE)];
                var b = next[rng.Next(ELITE)];
                var child = new float[nW];
                for (int k = 0; k < nW; k++)
                    child[k] = rng.NextDouble() < 0.5 ? a[k] : b[k];
                // плюс небольшая мутация
                for (int k = 0; k < nW; k++)
                    if (rng.NextDouble() < 0.1)
                        child[k] += (float)((rng.NextDouble() * 2 - 1) * sigma * 0.5);
                next.Add(child);
            }
            cands = next;

            // --- адаптация силы мутации ---
            float genBest = scores[order[0]];
            float genAvg = scores.Average();
            if (gen % 20 == 0)
            {
                sigma = Mathf.Clamp(sigma * (genBest > 0.5f ? 0.85f : 1.1f), 0.01f, 0.5f);
                var bb = new RoxyBrain(Sensors, HIDDEN, Motors);
                bb.SetWeights(bestWeights);
                bb.Save(BrainPath);
                Line($"пок {gen,3}: лучший {genBest:F3}, средний {genAvg:F3}, " +
                     $"сигма {sigma:F3} -> сохранён");
            }
        }

        // финал
        var final = new RoxyBrain(Sensors, HIDDEN, Motors);
        final.SetWeights(bestWeights);
        final.Save(BrainPath);
        Line("");
        Line($"ГОТОВО. Лучший фитнес: {bestFitness:F3}");
        Line($"мозг сохранён: {BrainPath}");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    // размерности (должны совпадать с RoxySpinalCord)
    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };
    static int Sensors => 10 + MotorJoints.Length * 2 + 15;
    static int Motors => MotorJoints.Length;

    /// <summary>
    /// Оценить мозг: поставить куклу и дать ей 10 секунд «стоять смирно».
    /// Возвращает фитнес 0..1 (1 — идеальная неподвижная стойка).
    /// </summary>
    static float Evaluate(float[] weights)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) return -10f;

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var cord = root.GetComponent<RoxySpinalCord>();
        if (cord == null) cord = root.AddComponent<RoxySpinalCord>();
        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.hiddenNeurons = HIDDEN;
        cord.motorJoints = MotorJoints;
        cord.brainPath = BrainPath;
        cord.EnsureInit();
        cord.brain = new RoxyBrain(Sensors, HIDDEN, Motors);
        cord.brain.SetWeights(weights);

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // поставить в нейтральную стойку: руки по швам, ноги прямые
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        body.ResetState();
        cord.active = true;

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        Vector3 hip0 = hips.position;
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        float footL0 = lf != null ? lf.position.y : 0f;
        float footR0 = rf != null ? rf.position.y : 0f;

        float comErrSum = 0f;
        float tiltSum = 0f;
        float motionSum = 0f;
        float footLiftMax = 0f;
        float driftMax = 0f;
        float minHeight = h0;

        for (int i = 0; i < STEPS; i++)
        {
            // спинной мозг думает, затем физика
            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();

            comErrSum += body.comError;
            tiltSum += Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg);
            minHeight = Mathf.Min(minHeight, hips.position.y);

            // «дёргание» = сумма скоростей всех тел
            float mv = 0f;
            foreach (var rb in rig.bodies)
                if (rb != null) mv += rb.linearVelocity.magnitude;
            motionSum += mv;

            // шаги: подъём стоп
            if (lf != null) footLiftMax = Mathf.Max(footLiftMax, lf.position.y - footL0);
            if (rf != null) footLiftMax = Mathf.Max(footLiftMax, rf.position.y - footR0);

            driftMax = Mathf.Max(driftMax,
                new Vector2(hips.position.x - hip0.x, hips.position.z - hip0.z).magnitude);
        }
        cord.active = false;

        float avgCom = comErrSum / STEPS;
        float avgTilt = tiltSum / STEPS;
        float avgMotion = motionSum / STEPS;
        float heightPct = minHeight / Mathf.Max(1e-4f, h0);

        // ФИТНЕС: «стоит смирно»
        //   высота 40% — не просела
        //   ЦМ 25% — над опорой
        //   наклон 15% — вертикально
        //   неподвижность 15% — не дёргается
        //   без шагов 5% — стопы на полу
        float fHeight = Mathf.Clamp01((heightPct - 0.5f) / 0.5f);
        float fCom = Mathf.Clamp01(1f - avgCom / 0.10f);
        float fTilt = Mathf.Clamp01(1f - avgTilt / 25f);
        float fStill = Mathf.Clamp01(1f - avgMotion / 3f);
        float fFeet = Mathf.Clamp01(1f - footLiftMax / 0.05f);

        float fit = 0.40f * fHeight + 0.25f * fCom + 0.15f * fTilt
                  + 0.15f * fStill + 0.05f * fFeet;

        return fit;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    // ==================================================================
    //  ПРОВЕРКА ОБУЧЕННОГО МОЗГА
    // ==================================================================

    [MenuItem("Roxy/Проверить мозг: 10 с смирно")]
    public static void Test() => RunTest();

    public static void RunTest()
    {
        R.Clear();
        var brain = RoxyBrain.Load(BrainPath);
        if (brain == null)
        {
            Line("мозг не найден — сначала обучи");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }

        Line($"# ПРОВЕРКА МОЗГА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"весов: {brain.WeightCount}");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var cord = root.GetComponent<RoxySpinalCord>();
        if (cord == null) cord = root.AddComponent<RoxySpinalCord>();
        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = MotorJoints;
        cord.brainPath = BrainPath;
        cord.EnsureInit();
        cord.brain = brain;

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        body.ResetState();
        cord.active = true;

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        Vector3 hip0 = hips.position;
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        float fl0 = lf != null ? lf.position.y : 0f;
        float fr0 = rf != null ? rf.position.y : 0f;

        Line("");
        Line("t | таз% | ЦМ.err | наклон вп | наклон вб | скорость | стопаL | стопаR");

        float sumCom = 0f, sumTilt = 0f, sumMotion = 0f;
        float maxFootL = 0f, maxFootR = 0f;
        float minH = h0;

        for (int i = 0; i < STEPS; i++)
        {
            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();

            sumCom += body.comError;
            sumTilt += Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg);
            minH = Mathf.Min(minH, hips.position.y);

            float mv = 0f;
            foreach (var rb in rig.bodies) if (rb != null) mv += rb.linearVelocity.magnitude;
            sumMotion += mv;

            if (lf != null) maxFootL = Mathf.Max(maxFootL, lf.position.y - fl0);
            if (rf != null) maxFootR = Mathf.Max(maxFootR, rf.position.y - fr0);

            if (i % 30 == 0)
                Line($"{i / 60f,4:F1} | {100f * hips.position.y / h0,4:F0} | " +
                     $"{body.comError * 100,6:F1} | {body.tiltFwdDeg,8:F1}° | " +
                     $"{body.tiltSideDeg,8:F1}° | {mv,8:F2} | " +
                     $"{(lf != null ? (lf.position.y - fl0) * 100 : 0),6:F1} | " +
                     $"{(rf != null ? (rf.position.y - fr0) * 100 : 0),6:F1}");
        }
        cord.active = false;

        Line("");
        Line("=== ИТОГ 10 СЕКУНД «СМИРНО» ===");
        Line($"  высота таза: мин {100f * minH / h0:F1}%");
        Line($"  средняя ошибка ЦМ: {sumCom / STEPS * 100:F2} см");
        Line($"  средний наклон: {sumTilt / STEPS:F2}°");
        Line($"  средняя сумма скоростей тел: {sumMotion / STEPS:F2} м/с");
        Line($"  макс подъём стопы L: {maxFootL * 100:F2} см, R: {maxFootR * 100:F2} см");
        Line($"  смещение таза: {new Vector2(hips.position.x - hip0.x, hips.position.z - hip0.z).magnitude * 100:F1} см");

        bool ok = minH > h0 * 0.85f && sumCom / STEPS < 0.05f && maxFootL < 0.03f;
        Line($"  ВЕРДИКТ: {(ok ? "СТОИТ СМИРНО" : "НЕ ДЕРЖИТ")}");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }
}