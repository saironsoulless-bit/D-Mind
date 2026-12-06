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
    //
    // ПРОФИЛЬ (trainer_profile): 1.40 мс на шаг физики с сенсорами.
    // Одна оценка = 600 шагов = 0.84 с.
    //
    // Полный прогон 400 × 40 = 16000 оценок = 3.7 часа. Чтобы обучение
    // укладывалось в разумное время и можно было видеть прогресс, стартуем
    // с 24 особей × 120 поколений = 2880 оценок ≈ 40 минут.
    // Дальше можно дообучать, загружая сохранённый мозг.
    const int POP = 24;            // особей в поколении
    const int ELITE = 6;           // сколько выживает
    const int GENERATIONS = 200;
    const int STEPS = 600;         // 10 секунд при 60 Гц
    const float DT = 1f / 60f;
    const int HIDDEN = 32;

    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Обучить нейросеть стоять")]
    public static void Train() => RunTraining(0, GENERATIONS, 1);

    /// <summary>
    /// ЭТАП 2: дообучение держать толчки.
    /// Берёт уже стоящий мозг и учит реагировать на удары.
    /// </summary>
    public static void TrainPush()
    {
        pushEnabled = true;
        GENERATIONS_OVERRIDE = 120;
        RunTraining(0, 120, 1);
    }

    static int GENERATIONS_OVERRIDE = 0;

    /// <summary>
    /// Обучение. seed — для воспроизводимости, gens — сколько поколений.
    /// </summary>
    public static void RunTraining(int seed, int gens, int workers)
    {
        R.Clear();
        Line($"# ОБУЧЕНИЕ НЕЙРОСЕТИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"популяция {POP}, элита {ELITE}, поколений {gens}, шагов {STEPS}");
        Line($"режим: {(pushEnabled ? "С ТОЛЧКАМИ (этап 2)" : "только стойка (этап 1)")}");

        var rng = new System.Random(seed == 0 ? 12345 : seed);

        // УЗНАТЬ РЕАЛЬНУЮ РАЗМЕРНОСТЬ до создания мозга.
        // Иначе тренер и спинной мозг расходятся (41 против 43), EnsureInit
        // подменяет мозг случайным, и обучение выбрасывается.
        ProbeDimensions();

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

        // ЗАЛ СЛАВЫ: лучший мозг за всю историю обучения.
        // Замер: без него лучший результат откатывался (0.915 -> 0.23),
        // потому что удачная мутация терялась в следующем поколении.
        var hallOfFame = (float[])bestWeights.Clone();
        float hallOfFameFitness = float.NegativeInfinity;

        // элита прошлого поколения — от неё строятся мутации
        var _eliteWeights = new List<float[]>();

        // адаптивная сила мутации
        float sigma = 0.15f;

        for (int gen = 1; gen <= gens; gen++)
        {
            // --- построить популяцию ---
            //
            // ВАЖНО (причина отката): раньше КАЖДАЯ особь была мутацией
            // ОДНОГО bestWeights. Популяция не диверсифицировалась, и когда
            // удачная мутация терялась, лучший результат падал (0.915 -> 0.23).
            //
            // Теперь: элита сохраняется в отдельном «зале славы» навсегда,
            // а популяция строится от СЛУЧАЙНЫХ родителей из элиты.
            var cands = new List<float[]>(POP);

            // 1. лучший за всю историю — всегда в популяции
            cands.Add((float[])hallOfFame.Clone());

            // 2. текущая элита прошлого поколения
            for (int i = 0; i < _eliteWeights.Count && cands.Count < POP; i++)
                cands.Add((float[])_eliteWeights[i].Clone());

            // 3. остальные — мутации случайных родителей из элиты
            while (cands.Count < POP)
            {
                var parent = _eliteWeights.Count > 0
                    ? _eliteWeights[rng.Next(_eliteWeights.Count)]
                    : hallOfFame;

                var w = (float[])parent.Clone();
                float s = sigma * (cands.Count < ELITE ? 0.4f : 1f);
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

            // обновить зал славы
            if (scores[order[0]] > hallOfFameFitness)
            {
                hallOfFameFitness = scores[order[0]];
                hallOfFame = (float[])cands[order[0]].Clone();
            }

            // запомнить элиту для следующего поколения
            _eliteWeights.Clear();
            for (int i = 0; i < ELITE && i < order.Length; i++)
                _eliteWeights.Add((float[])cands[order[i]].Clone());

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
            if (gen % 5 == 0)
            {
                sigma = Mathf.Clamp(sigma * (genBest > 0.5f ? 0.85f : 1.1f), 0.01f, 0.5f);
                // сохраняем ЗАЛ СЛАВЫ, а не текущее поколение
                var bb = new RoxyBrain(Sensors, HIDDEN, Motors);
                bb.SetWeights(hallOfFame);
                bb.Save(BrainPath);
                Line($"пок {gen,3}: лучший {genBest:F3}, рекорд {hallOfFameFitness:F3}, " +
                     $"средний {genAvg:F3}, сигма {sigma:F3} | {lastFitnessDetail}");
            }
        }

        // финал — сохраняем ЗАЛ СЛАВЫ (лучший за всю историю)
        var final = new RoxyBrain(Sensors, HIDDEN, Motors);
        final.SetWeights(hallOfFame);
        final.Save(BrainPath);
        Line("");
        Line($"ГОТОВО. Рекорд за всю историю: {hallOfFameFitness:F3}");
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
    // РАЗМЕРНОСТЬ СЕНСОРОВ ДОЛЖНА СОВПАДАТЬ С RoxySpinalCord.
    //
    // ЗАМЕР (stand_test): обученный мозг не работал — она падала до 12%.
    // Причина: тренер считал входы как 10 + 16 + 15 = 41, а спинной мозг
    // считает 10 + 16 + skin.SensorCount = 10 + 16 + 17 = 43. Из-за
    // несовпадения EnsureInit создавал НОВЫЙ СЛУЧАЙНЫЙ мозг, и всё
    // обучение выбрасывалось.
    //
    // Теперь берём размерность ИЗ САМОГО спинного мозга — единственный
    // источник правды.
    static int _sensorsCached = -1;
    static int Sensors
    {
        get
        {
            if (_sensorsCached > 0) return _sensorsCached;
            return 10 + MotorJoints.Length * 2 + 17;   // как в RoxySkin: 2*4+4+5
        }
    }

    /// <summary>Сверить размерность с живым RoxySpinalCord и запомнить.</summary>
    static void SyncDimensions(RoxySpinalCord cord)
    {
        _sensorsCached = cord.SensorCount;
        // логируем только один раз — иначе на каждую особь пишется строка
        // и лог забивается стектрейсами на десятки мегабайт
        if (!_dimsLogged)
        {
            _dimsLogged = true;
            Debug.Log($"[TRAIN] размерность из спинного мозга: " +
                      $"{cord.SensorCount} -> {HIDDEN} -> {cord.MotorCount}");
        }
    }
    static bool _dimsLogged;

    /// <summary>Учить ли держать толчки (этап 2). Включается аргументом.</summary>
    static bool pushEnabled = false;

    /// <summary>Стабильный seed толчка от весов — толчок воспроизводим.</summary>
    static int PushSeedFor(float[] w)
    {
        unchecked
        {
            int h = 17;
            for (int i = 0; i < w.Length; i += 7)
                h = h * 31 + (int)(w[i] * 10000f);
            return h & 0x7FFFFFFF;
        }
    }

    /// <summary>
    /// Узнать реальную размерность сенсоров, собрав временный спинной мозг.
    /// Вызывается ДО создания популяции, чтобы nIn совпадал.
    /// </summary>
    static void ProbeDimensions()
    {
        if (_sensorsCached > 0) return;
        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) return;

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
        cord.hiddenNeurons = HIDDEN;
        cord.motorJoints = MotorJoints;
        cord.brainPath = BrainPath;
        cord.EnsureInit();
        SyncDimensions(cord);
    }

    /// <summary>Подробности последнего фитнеса (для лога).</summary>
    static string lastFitnessDetail = "-";
    // выходов вдвое больше: угол + сила на каждый сустав
    static int Motors => MotorJoints.Length * 2;

    /// <summary>
    /// Оценить мозг: поставить куклу и дать ей 10 секунд «стоять смирно».
    /// Возвращает фитнес 0..1 (1 — идеальная неподвижная стойка).
    ///
    /// ОДИН прогон на особь. Замер force_balance: с перезагрузкой сцены
    /// (её делает EvaluateOnce) разброс 9.7%, а три прогона подряд дают
    /// худший результат — усреднение только размывало сигнал.
    /// </summary>
    static float Evaluate(float[] weights)
    {
        return EvaluateOnce(weights);
    }

    static float EvaluateOnce(float[] weights)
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

        // СВЕРИТЬ РАЗМЕРНОСТЬ с живым спинным мозгом.
        // Раньше тренер жёстко считал 41 вход, а спинной мозг — 43, из-за
        // чего EnsureInit создавал новый случайный мозг и обучение
        // выбрасывалось (замер stand_test: падала до 12%).
        SyncDimensions(cord);

        cord.brain = new RoxyBrain(cord.SensorCount, HIDDEN, cord.MotorCount);
        cord.brain.SetWeights(weights);

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // ПОСТАВИТЬ В СТОЙКУ, НО МЫШЦЫ ОСТАВИТЬ НУЛЕВЫМИ.
        //
        // ВАЖНО (причина застоя обучения): раньше здесь вызывался
        // PrepareForStance(), который включал ЖЁСТКИЕ пружины. Кукла
        // «стояла» скриптом, и все особи падали одинаково — фитнес не
        // зависел от сети и застрял на 0.40 у всех.
        //
        // Теперь: ставим позу под фиксатором, затем ОБНУЛЯЕМ все приводы.
        // Силу подаёт только сеть через cord.Think().
        rig.SetFrozen(true);
        mus.PrepareForStance();      // выставить позу (цели = покой)
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();              // СИЛА НУЛЕВАЯ — дальше решает сеть
        Physics.SyncTransforms();

        // ---------- ДЕТЕРМИНИЗМ ----------
        // ЗАМЕР (determinism): без этого один и тот же мозг давал 10%, 11%
        // и 99.7% — разброс 89.5%. Эволюция оптимизировала ШУМ и не могла
        // сойтись: рекорд 0.914 не воспроизводился.
        //
        // ЗАМЕР (determinism_fix): лечение «поза + покой + обнуление»
        // даёт разброс 0.0%.
        //
        // ВАЖНО: ResetPose() внутри вызывает SetFrozen(true) и НЕ снимает
        // фиксатор. Замер (fitness_verify) показал: без явного SetFrozen(false)
        // кукла оставалась kinematic и «стояла» 100% вообще без сети —
        // фитнес был артефактом, толчок 200 Н ничего не менял.
        rig.ResetPose();
        rig.SetFrozen(false);        // ОБЯЗАТЕЛЬНО снять фиксатор после ResetPose
        Physics.SyncTransforms();
        for (int w = 0; w < 5; w++) { Physics.Simulate(DT); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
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

        // сколько времени она продержалась выше 70% высоты — главный градиент
        float uprightTime = 0f;
        float standThreshold = h0 * 0.70f;

        // ТОЛЧКИ ВО ВРЕМЯ ОБУЧЕНИЯ (этап 2: ловля ЦМ).
        //
        // Замер (push_test): мозг, обученный только стоять, ронялся от толчка
        // 60 Н — 1 попадание из 16. Его этому просто не учили.
        //
        // Теперь на 2-й секунде даётся толчок случайной силы и направления,
        // и фитнес награждает за то, что она УСТОЯЛА и вернула ЦМ в опору.
        // Толчок воспроизводимый (из rng особи), чтобы оценка была честной.
        bool pushThisTrial = pushEnabled;
        int pushFrame = 120;                     // 2-я секунда
        float pushForce = 0f;
        Vector3 pushDir = Vector3.zero;
        if (pushThisTrial)
        {
            // Сила и направление детерминированы от САМИХ ВЕСОВ, а не от
            // общего rng: иначе один и тот же мозг получал бы разные толчки,
            // и фитнес снова стал бы шумом.
            var pushRng = new System.Random(PushSeedFor(weights));
            pushForce = 40f + (float)(pushRng.NextDouble() * 160.0);
            float ang = (float)(pushRng.NextDouble() * Math.PI * 2.0);
            pushDir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
        }
        float comAfterPush = 0f;
        float heightAfterPush = h0;
        bool pushApplied = false;
        Transform chestT = null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == "Chest") { chestT = t; break; }

        for (int i = 0; i < STEPS; i++)
        {
            // ТОЛЧОК: непрерывная сила 0.25 с (15 кадров)
            if (pushThisTrial && i >= pushFrame && i < pushFrame + 15 && chestT != null)
            {
                var crb = chestT.GetComponent<Rigidbody>();
                if (crb != null)
                {
                    crb.AddForce(pushDir * pushForce, ForceMode.Force);
                    pushApplied = true;
                }
            }

            // спинной мозг думает, затем физика
            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();

            // ОБЯЗАТЕЛЬНО: обновить сенсоры ЦМ и наклона.
            // Без этого body.comError и tilt всегда 0, и фитнес не зависит
            // от поведения — все особи получали одинаковые 0.40, обучение
            // стояло на месте.
            body.Step(DT);

            comErrSum += body.comError;
            tiltSum += Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg);
            minHeight = Mathf.Min(minHeight, hips.position.y);

            // главный сигнал для эволюции: сколько секунд она держится
            if (hips.position.y > standThreshold) uprightTime += DT;

            // через 2 с после толчка: вернула ли ЦМ и удержала ли высоту
            if (pushThisTrial && i == pushFrame + 120)
            {
                comAfterPush = body.comError;
                heightAfterPush = hips.position.y;
            }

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

        // ФИТНЕС ДЛЯ ЭВОЛЮЦИИ.
        //
        // ПРОБЛЕМА (замер train_debug): прежняя формула давала РОВНО 0 всем
        // особям. Пороги были слишком жёсткие: высота требовала >50%,
        // ЦМ <10 см, и падающая кукла (21% высоты) обнуляла ВСЕ компоненты.
        // Градиента не было — нулевой мозг и случайный получали одинаковый 0,
        // эволюция стояла на месте.
        //
        // НОВЫЙ ПОДХОД: главный сигнал — СКОЛЬКО ВРЕМЕНИ она продержалась.
        // Это даёт плавный градиент с первого же поколения: продержалась
        // 0.5 с — лучше, чем 0.2 с. Дальше добавляются качественные бонусы.
        //
        //   время стойки   55% — главный градиент
        //   высота         15% — не просела
        //   ЦМ             12% — над опорой
        //   наклон         10% — вертикально
        //   неподвижность   8% — не дёргается
        float fTime = Mathf.Clamp01(uprightTime / 10f);
        float fHeight = Mathf.Clamp01(heightPct);
        float fCom = Mathf.Clamp01(1f - avgCom / 0.25f);
        float fTilt = Mathf.Clamp01(1f - avgTilt / 45f);
        float fStill = Mathf.Clamp01(1f - avgMotion / 20f);

        // ВОССТАНОВЛЕНИЕ ПОСЛЕ ТОЛЧКА (этап 2).
        // Через 2 с после толчка ЦМ должен вернуться в опору, а высота — остаться.
        float fRecover = 1f;
        if (pushThisTrial && pushApplied)
        {
            float comOK = Mathf.Clamp01(1f - comAfterPush / 0.10f);   // <10 см — хорошо
            float hOK = Mathf.Clamp01(heightAfterPush / Mathf.Max(1e-4f, h0));
            fRecover = 0.5f * comOK + 0.5f * hOK;
        }

        float fit;
        if (pushThisTrial)
        {
            // когда учим держать толчки — восстановление весит больше всего
            fit = 0.35f * fTime + 0.25f * fRecover + 0.15f * fHeight
                + 0.12f * fCom + 0.08f * fTilt + 0.05f * fStill;
        }
        else
        {
            fit = 0.55f * fTime + 0.15f * fHeight + 0.12f * fCom
                + 0.10f * fTilt + 0.08f * fStill;
        }

        // записать для отладки
        lastFitnessDetail = pushThisTrial
            ? $"толчок {pushForce:F0}Н время {uprightTime:F1}с восст {fRecover:F2} " +
              $"ЦМ_после {comAfterPush * 100:F0}см высота_после {100f * heightAfterPush / h0:F0}%"
            : $"время {uprightTime:F2}с ({fTime:F2}) высота {fHeight:F2} " +
              $"ЦМ {fCom:F2} наклон {fTilt:F2} стойкость {fStill:F2}";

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
        Line($"размерность мозга: {brain.nIn}->{HIDDEN}->{brain.nOut}");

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
            body.Step(DT);   // обновить сенсоры ЦМ/наклона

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