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
    // ЭПИЗОД 20 СЕКУНД, А НЕ 10.
    //
    // ЗАМЕР (расхождение): обучение показывало «высота_мин 99%, время 10.0с»,
    // а тот же мозг в 20-секундном тесте падал до 21%. Причина: эпизод
    // обучения был 600 шагов = 10 с, и падение на 11-й секунде просто
    // не попадало в замер. Метрика врала не числом, а ДЛИНОЙ ОКНА.
    //
    // Теперь обучение и тест меряют одинаково — 20 секунд.
    const int STEPS = 1200;        // 20 секунд при 60 Гц
    const float DT = 1f / 60f;
    const int HIDDEN = 32;

    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Обучить нейросеть стоять")]
    public static void Train() => RunTraining(0, GENERATIONS, 1);

    /// <summary>50 поколений — прогон для схождения зигзага.</summary>
    [MenuItem("Roxy/Обучить 50 поколений")]
    public static void Train50() => RunTraining(0, 50, 1);

    /// <summary>100 поколений — добить осанку.</summary>
    [MenuItem("Roxy/Обучить 100 поколений")]
    public static void Train100() => RunTraining(0, 100, 1);

    /// <summary>30 поколений — добавка после усиления веса.</summary>
    [MenuItem("Roxy/Обучить 30 поколений")]
    public static void Train30() => RunTraining(0, 30, 1);

    /// <summary>
    /// ЭТАП 2: дообучение держать толчки.
    /// Берёт уже стоящий мозг и учит реагировать на удары.
    /// </summary>
    /// <summary>
    /// ЭТАП 3: удержание ЦМ. Старт со смещённым тазом (3-6 см),
    /// сеть обязана вернуть ЦМ над опорой.
    /// </summary>
    /// <summary>
    /// ЭТАП 2+3 СРАЗУ: наклон + толчки в одном прогоне.
    /// Замер показал: обучение только наклону улучшает удержание ЦМ (0.7 см),
    /// но ухудшает реакцию на толчки (5/8 -> 2/8). Нужны оба стимула.
    /// </summary>
    /// <summary>
    /// ЭТАП 3: перенос веса между ногами.
    /// Команда (синусоида) говорит, куда переносить; сеть награждается
    /// за следование ей при сохранении стойки.
    /// </summary>
    /// <summary>
    /// ОБУЧЕНИЕ ПРИСЕДУ (этап 12).
    ///
    /// Заказчик: «пусть сделает из положения стоя полный присед и вернётся
    /// обратно, не упав на колени, а именно полный спектр работы мышц —
    /// держат и при движении вниз, и при движении вверх».
    ///
    /// ЗАМЕР (squat): механика есть — колено гнётся до 83°, таз опускается
    /// 0.877 -> 0.702. Но удержать равновесие при этом она не смогла.
    /// Поэтому учим: команда приседа задаётся сенсором, а сеть сама решает,
    /// как гнуть колени и держать таз над стопами.
    /// </summary>
    /// <summary>
    /// УСТОЙЧИВОСТЬ: свободные ноги + шары. Учится ловить себя шагом.
    ///
    /// Ключевое отличие от остальных режимов: движение НЕ штрафуется.
    /// Награда — удержать вертикаль и не упасть, любым способом.
    /// Если один шаг не помог — можно второй и третий, как человек.
    /// </summary>
    /// <summary>Ходьба по эталонной траектории Roxy.</summary>
    public static void TrainWalk()
    {
        gaitEnabled = true;
        RunTraining(0, 150, 1);
    }

    public static void TrainBalance()
    {
        balanceEnabled = true;
        pushEnabled = true;      // шары летят
        RunTraining(0, 200, 1);
    }

    /// <summary>
    /// Старый режим наклона (lean). Переименован, чтобы не путаться с
    /// устойчивостью: здесь куклу наклоняют, а не бьют шарами.
    /// </summary>
    public static void TrainSquat()
    {
        squatEnabled = true;
        RunTraining(0, 200, 1);
    }

    public static void TrainShift()
    {
        shiftEnabled = true;
        RunTraining(0, 150, 1);
    }

    public static void TrainBoth()
    {
        leanEnabled = true;
        pushEnabled = true;
        SetPushWeight(0.45f);
        RunTraining(0, 150, 1);
    }

    public static void TrainLean()
    {
        leanEnabled = true;
        RunTraining(0, 120, 1);
    }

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

        // ФИКС ДЕТЕРМИНИЗМА (проверка Б: разброс 0.0148 при одном мозге).
        //
        // Причина: шары бросаются через rig.ThrowBall(), а он внутри
        // использует UnityEngine.Random — глобальный поток, не наш rng.
        // Пока идёт обучение, Random.value разный от вызова к вызову,
        // и один и тот же мозг получает разный фитнес.
        //
        // Кроме того фиксируем seed ОДИНАКОВО на каждый EvaluateOnce:
        // иначе состояние Random перетекает из одной особи в другую.
        UnityEngine.Random.InitState(424242);

        // УЗНАТЬ РЕАЛЬНУЮ РАЗМЕРНОСТЬ до создания мозга.
        // Иначе тренер и спинной мозг расходятся (41 против 43), EnsureInit
        // подменяет мозг случайным, и обучение выбрасывается.
        ProbeDimensions();

        // СОХРАНЯЕМ В ОТДЕЛЬНЫЙ ФАЙЛ, А НЕ В РАБОЧИЙ МОЗГ.
        //
        // ДВАЖДЫ обучение перезаписывало roxy_brain.json уже на 5-м
        // поколении (когда зал славы ещё пустой и случайный), и рабочий
        // проверенный мозг терялся. Игрок видел падение вместо стойки.
        //
        // Теперь обучение пишет в roxy_trained.json. Рабочий мозг
        // roxy_brain.json меняется только вручную, после проверки замером.
        const string TrainPath = "C:/SAIRON/Roxy/Brain/roxy_trained.json";
        var best = RoxyBrain.Load(TrainPath);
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
        // СИГМА УМЕНЬШЕНА 0.15 -> 0.02.
        //
        // ЗАМЕР (optimizer_diag): средний |вес| в мозге = 0.1574.
        // Сигма 0.15 почти равна среднему весу: отношение 0.95 (порог 0.1).
        // Мутирует 833 веса из 3332 на ±0.15 — сеть переписывается целиком,
        // фитнес падает, отбор возвращает исходный мозг.
        //
        // Отсюда: 8 прогонов обучения дали ОДИН хеш (292EA45B9D60).
        //
        // Сигма 0.02 при весе 0.157 — отношение 0.13: уточняющая мутация.
        float sigma = 0.02f;

        for (int gen = 1; gen <= gens; gen++)
        {
            // ТОЛЧОК ПОКОЛЕНИЯ: одинаков для всех особей этого поколения.
            // Иначе сравнение нечестное (особи получали разные толчки).
            if (pushEnabled) SetGenPush(gen);
            if (leanEnabled) SetGenLean(gen);
            if (shiftEnabled) SetGenShift(gen);
            if (balanceEnabled)
            {
                balanceGen = gen;

                // КУРРИКУЛУМ ПО СИЛЕ ШАРОВ.
                // ЗАМЕР: штатные шары 0.5-7 кг на 12 м/с дают импульс до
                // 84 Н·с. Толчок 60 Н (15 Н·с) она держит еле-еле, а 120 Н
                // (30 Н·с) роняет. То есть шары в 3-5 раз сильнее предела.
                // Начинаем с лёгких медленных и наращиваем по поколениям.
                SetBallDifficulty(gen);
            }

            if (gaitEnabled)
            {
                if (gait == null) gait = RoxyGait.Load(GaitPath);
                if (gait != null && gen == 1)
                    Line($"эталон загружен: {gait.Name}, кадров {gait.FrameCount}, " +
                         $"суставов {gait.Joints.Length}, длина {gait.Duration:F2} с");
            }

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
            //
            // ВАЖНО: lastFitnessDetail — статическое поле, его перезаписывает
            // КАЖДЫЙ вызов Evaluate. Раньше в лог писался фитнес ЛУЧШЕЙ особи,
            // а детали — ПОСЛЕДНЕЙ. Отсюда противоречия вида
            // «лучший 0.978 | время 1.3с высота_мин 11%»: числа были от
            // разных особей. Теперь запоминаем детали каждой и берём детали
            // именно той, чей фитнес попал в лог.
            var scores = new float[POP];
            var details = new string[POP];
            for (int i = 0; i < POP; i++)
            {
                scores[i] = Evaluate(cands[i]);
                details[i] = lastFitnessDetail;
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
                bb.Save(TrainPath);
                // КОНТРОЛЬ: меняется ли сохраняемый мозг?
                double wsum = 0; for (int q = 0; q < hallOfFame.Length; q++) wsum += hallOfFame[q];
                Line($"[SAVE] пок {gen}: сумма {wsum:F4}, w0={hallOfFame[0]:F6}, w1={hallOfFame[1]:F6}");
                Line($"пок {gen,3}: лучший {genBest:F3}, рекорд {hallOfFameFitness:F3}, " +
                     $"средний {genAvg:F3}, сигма {sigma:F3} | {details[order[0]]}");
            }
        }

        // финал — сохраняем ЗАЛ СЛАВЫ (лучший за всю историю)
        var final = new RoxyBrain(Sensors, HIDDEN, Motors);
        final.SetWeights(hallOfFame);
        final.Save(TrainPath);
        Line("");
        Line($"ГОТОВО. Рекорд за всю историю: {hallOfFameFitness:F3}");
        Line($"мозг сохранён: {TrainPath} (рабочий roxy_brain.json НЕ тронут)");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    // размерности (должны совпадать с RoxySpinalCord)
    // РУКИ ДОБАВЛЕНЫ. Заказчик: «ходьба = работа рук в противовес».
    // ЗАМЕР: руки были в сцене (Left Arm, Left Shoulder, Left Elbow),
    // но сеть ими НЕ управляла — они держались пассивно на 0.35 силы
    // и не помогали балансу. Человек при ходьбе машет руками
    // ПРОТИВОФАЗНО ногам: правая рука вперёд с левой ногой.
    // Без этого корпус закручивается и заваливается.
    //
    // ВАЖНО: берём ПЛЕЧО (Left Shoulder, предел ±15°), а НЕ Left Arm.
    // ЗАМЕР (arm_probe): у Left Arm предел ±90° по X, ±90° по Y и Z —
    // это в 3.6 раза больше бедра (±25°). После добавления Left Arm в
    // управление стойка упала с 99% до 14%: малое ненулевое значение
    // выхода раскачивало руку на 90° и валило тело.
    // У плеча ±15° — соразмерно остальным суставам, и оно машет рукой.
    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder",
        // ШЕЯ И ГОЛОВА В КОНТРОЛЕ.
        // Заказчик: «её верхняя часть тела расслаблена и болтается, дай ей
        // спину и шею в контроль, чтобы они не заваливались и не перевешивали».
        // ЗАМЕР: Neck 1.05 кг и Head 3.86 кг никем не управлялись вообще.
        // Голова на рычаге 0.385 м от таза — без контроля клюёт вниз
        // и тянет весь торс.
        "Neck", "Head",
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
            return 25 + MotorJoints.Length * 2 + 17;   // как в RoxySkin: 2*4+4+5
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

    /// <summary>Какую долю особей оценивать с толчком (0..1).</summary>
    static float PushWeight = 1f;

    /// <summary>0..1 от весов: решает, толкать ли эту особь (детерминированно).</summary>
    static float TrialRandom = 1f;
    static void SetPushWeight(float w) { PushWeight = Mathf.Clamp01(w); }

    /// <summary>Учить ловить ЦМ: стартовать со смещённым тазом.</summary>
    static bool leanEnabled = false;

    /// <summary>Учить переносу веса между ногами (этап 3).</summary>
    static bool shiftEnabled = false;

    /// <summary>Обучение приседу (этап 12).</summary>
    static bool squatEnabled = false;

    /// <summary>
    /// ТЕСТ УСТОЙЧИВОСТИ: ноги свободны, штрафа за движение нет.
    ///
    /// ЗАКАЗЧИК: «она стоит словно парализованная... словно ей платят за то,
    /// что она имитирует статую. Средний шар, опрокинувший её прилётом в
    /// грудь, мог быть погашен маленьким выдвижением стопы вперёд. Когда шар
    /// влетел в ногу, выдвинув стопу, она её НЕ ВЕРНУЛА».
    ///
    /// Причина найдена в коде: fStill = 1/(1+angVelSq*0.001) награждает
    /// НЕПОДВИЖНОСТЬ, а fEconomy штрафует активность. В итоге выгоднее
    /// стоять статуей и упасть, чем шевельнуться и удержаться.
    ///
    /// Здесь: движение НЕ штрафуется, а главная награда — не упасть любой
    /// ценой, включая шаг. Тогда выгодно ловить себя ногой.
    /// </summary>
    static bool balanceEnabled = false;

    /// <summary>
    /// ОБУЧЕНИЕ ХОДЬБЕ ПО ЭТАЛОНУ (этап 7).
    ///
    /// Траектории извлечены из родных анимаций Roxy. Сеть учится повторять
    /// походку, ОСТАВАЯСЬ на ногах: награда за совпадение с эталоном плюс
    /// награда за ЦМ. Силу мышц по-прежнему выбирает только сеть.
    /// </summary>
    static bool gaitEnabled = false;
    static RoxyGait gait;

    /// <summary>
    /// ЗАМЕДЛЕНИЕ ПОХОДКИ. Заказчик: «можно замедлить время, если ей так
    /// легче будет учиться, сразу шустро никто ходить не умеет».
    ///
    /// Эталон H_Walking длится 1.0 с на полный цикл шага. Для обучения
    /// растягиваем цикл в GaitSlowdown раз: сначала 3x (медленный шаг,
    /// время подумать), потом сокращаем по поколениям до 1x.
    /// Это стандартный куррикулум: сначала медленно и правильно,
    /// потом быстро.
    /// </summary>
    static float GaitSlowdown = 3f;
    static readonly Dictionary<string, Quaternion> _restLocalRot = new Dictionary<string, Quaternion>();
    static float gaitPhase = 0f;
    // ЧЕЛОВЕЧЕСКАЯ походка, а не волчья: O_* лежат в OldOnNew и давали
    // анатомически невозможные углы (спина 19.4° при пределе ±10°).
    static string GaitPath = "C:/SAIRON/Roxy/Motion/H_Walking.csv";
    static int balanceGen = 0;
    static float SquatFreq = 0.12f;   // Гц: полный цикл вниз-вверх ~8 с

    /// <summary>
    /// КУРРИКУЛУМ ПЕРЕНОСА ВЕСА: амплитуда команды растёт по поколениям.
    /// Замер: сразу ±1.0 уводит ЦМ за край стопы, кукла падает за 1-5 с
    /// и ничему не учится (перенос 0.00). Начинаем с ±0.2 и наращиваем.
    /// </summary>
    static float ShiftAmplitude = 0.2f;
    static float ShiftFreq = 0.15f;   // Гц

    static void SetGenShift(int gen)
    {
        // 0.2 -> 1.0 за 60 поколений, дальше держим 1.0
        // Начинаем с КРОШЕЧНОЙ амплитуды: при ±0.05 перенос почти не нужен,
    // и эволюция получает градиент сразу. Наращиваем только по поколениям.
    ShiftAmplitude = Mathf.Lerp(0.05f, 0.50f, Mathf.Clamp01(gen / 40f));
        // частота тоже растёт: 0.15 -> 0.35 Гц
        ShiftFreq = Mathf.Lerp(0.12f, 0.30f, Mathf.Clamp01(gen / 40f));
    }

    /// <summary>Толчок текущего поколения - одинаковый для всех особей.</summary>
    static float GenPushForce = 100f;

    /// <summary>Начальное смещение таза (м) и направление — на поколение.</summary>
    static float GenLeanMagnitude = 0f;
    static Vector3 GenLeanDir = Vector3.forward;
    static Vector3 GenPushDir = Vector3.forward;

    /// <summary>
    /// Задать толчок поколения. Перебираем 8 вариантов по кругу:
    /// 4 направления x 2 силы. Внутри поколения все особи равны.
    /// </summary>
    /// <summary>
    /// Задать начальное смещение таза на поколение.
    /// Перебираем 4 направления x 2 величины (3 и 6 см).
    /// </summary>
    static void SetGenLean(int gen)
    {
        var dirs = new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
        var mags = new[] { 0.03f, 0.06f };
        GenLeanDir = dirs[gen % 4];
        GenLeanMagnitude = mags[(gen / 4) % 2];
    }

    /// <summary>
    /// СИЛА ШАРОВ ПО ПОКОЛЕНИЮ.
    ///
    /// ЗАМЕР: штатные шары 0.5-7 кг на 12 м/с дают импульс до 84 Н·с.
    /// Толчок 60 Н (15 Н·с) она держит еле-еле, 120 Н (30 Н·с) роняет.
    /// То есть шары в 3-5 раз сильнее её предела — с них начинать нельзя.
    /// </summary>
    /// <summary>Найти кость моторного сустава по имени.</summary>
    /// <summary>Знаковый угол сустава от позы покоя (градусы).</summary>
    static float SignedAng(GameObject root, string name, Quaternion[] rest, string[] joints)
    {
        var t = FindMotorJoint(root, name);
        if (t == null) return 0f;
        int idx = Array.IndexOf(joints, name);
        if (idx < 0) return 0f;
        Quaternion dd = t.localRotation * Quaternion.Inverse(rest[idx]);
        dd.ToAngleAxis(out float a, out Vector3 ax);
        if (a > 180f) a -= 360f;
        return a * Mathf.Sign(Vector3.Dot(ax, Vector3.right));
    }

    static Transform FindMotorJoint(GameObject root, string name)
    {
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static void SetBallDifficulty(int gen)
    {
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) return;
        var rig = root.GetComponent<RagdollRig>();
        if (rig == null) return;

        float t = Mathf.Clamp01(gen / 40f);
        rig.ballMinMass = Mathf.Lerp(0.2f, 0.5f, t);
        rig.ballMaxMass = Mathf.Lerp(0.8f, 7f, t);
        rig.ballSpeed = Mathf.Lerp(4f, 12f, t);
        rig.spawnRadiusMin = Mathf.Lerp(3.5f, 2f, t);
        rig.spawnRadiusMax = Mathf.Lerp(4.5f, 3f, t);
    }

    static void SetGenPush(int gen)
    {
        var dirs = new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
        var forces = new[] { 60f, 110f };
        GenPushDir = dirs[gen % 4];
        GenPushForce = forces[(gen / 4) % 2];
    }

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
    static int Motors => MotorJoints.Length * 3;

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

    public static float EvaluateOnce(float[] weights)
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

        // ДЕТЕРМИНИЗМ (проверка Б): один мозг давал 1.1053 / 1.1129 / 1.0981,
        // разброс 0.0148. Причина — глобальный UnityEngine.Random в ThrowBall
        // перетекал между особями. Сбрасываем перед КАЖДОЙ оценкой.
        UnityEngine.Random.InitState(424242);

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

        // ЗАПОМНИТЬ ПОЗУ ПОКОЯ для сравнения с эталоном ходьбы.
        // Угол сустава мерим как поворот ОТ ЭТОЙ позы вокруг оси шарнира.
        _restLocalRot.Clear();
        foreach (var mn in MotorJoints)
        {
            var mt = FindMotorJoint(root, mn);
            if (mt != null) _restLocalRot[mn] = mt.localRotation;
        }

        // НАЧАЛЬНОЕ СМЕЩЕНИЕ ЦМ — ЗАСТАВИТЬ СЕТЬ РАБОТАТЬ.
        //
        // ЗАМЕР (muscle_audit + fall_trace): сеть выдавала углы почти в ноль
        // (диапазон выходов -0.06..0.16), суставы стояли в позе покоя, и
        // «ничего не делать» уже давало стойку 99%. Градиента на активную
        // работу не было: анатомический тонус сам держит тело.
        //
        // Поэтому стартуем со СМЕЩЁННЫМ ЦМ: сдвигаем таз на несколько см.
        // Теперь «ничего не делать» = упасть, и чтобы устоять, сеть ОБЯЗАНА
        // вернуть ЦМ над опорой, то есть реально двигать голеностопом.
        //
        // Смещение задаётся ПОКОЛЕНИЕМ (одинаково для всех особей), чтобы
        // сравнение внутри поколения было честным.
        if (GenLeanMagnitude > 0.001f)
        {
            var lean = new Vector3(GenLeanDir.x, 0f, GenLeanDir.z) * GenLeanMagnitude;
            var pelv = rig.pelvis;
            if (pelv != null)
            {
                pelv.position += lean;
                Physics.SyncTransforms();
            }
            // гасим скорости после переноса, чтобы это был не бросок, а наклон
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();
        }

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
        float shiftErrSum = 0f;   // ошибка слежения за командой переноса (этап 3)
        float shiftShareMin = 1f, shiftShareMax = 0f;   // амплитуда отклика веса
        float leftMin = 1f, rightMax = 0f;              // отклик по сторонам
        float neutralSum = 0f; int neutralCount = 0;    // фактическая нейтраль сети
        float pelvisMinX = 999f, pelvisMaxX = -999f;    // ход таза вбок
        float hunchSum = 0f;      // сгорбленность: голова впереди таза
        int hunchCount = 0;
        // НОВЫЕ МЕТРИКИ КРЕНА — ПО ГОЛОВЕ, А НЕ ПО ГРУДИ.
        //
        // ЗАМЕР (torso_geometry): сеть обходила награду. Держала таз
        // вертикально (награда за таз высокая), а торс складывала вбок
        // гармошкой: спина→грудь 14°, грудь→шея 22°, шея→голова 34° —
        // всё в одну сторону. Голова уходила на 13.1 см вбок, а награда
        // по таз→грудь этого НЕ ВИДЕЛА (всего 13.5°).
        float headTiltSideSum = 0f;   // угол таз→голова от вертикали, градусы
        float headSideOffSum = 0f;    // |голова.x - таз.x| в см
        float postureSideSum = 0f;    // сумма боковых углов звеньев торса
        // Сумма ОРИЕНТАЦИЙ костей торса (честный наклон каждой).
        float orientSideSum = 0f;
        // ШТРАФ ЗА ЗИГЗАГ.
        //
        // ЗАМЕР (pose_compare): торс стоит зигзагом — спина→грудь 6.5°,
        // грудь→шея 10.4°, шея→голова 11.1°. Знаки чередуются:
        // +6.5, −10.4, +11.1. Сумма 27.9°, но сдвиг головы всего 0.2 см —
        // одно звено компенсирует другое, поэтому голова «стоит ровно»,
        // а шея и торс выглядят сломанными (заказчик: «уродливо»).
        //
        // Сумма модулей такое НЕ ловит: она наказывает и прямой торс,
        // и зигзаг одинаково. Нужен штраф именно за СМЕНУ ЗНАКА.
        // ОТКЛОНЕНИЕ ГРУДИ ОТ ЛИНИИ ТАЗ→ГОЛОВА.
        //
        // ЗАМЕР (pose_compare): торс стоит зигзагом — спина→грудь 6.5°,
        // грудь→шея 10.4°, шея→голова 11.1°. Знаки чередуются (+ − +),
        // поэтому голова оказывается ровно над тазом (сдвиг 0.2 см),
        // а торс визуально сломан (заказчик: «уродливо»).
        //
        // Ни сумма модулей, ни максимум, ни штраф за смену знака это
        // надёжно не ловят: сумма наказывает и прямой изгиб, максимум
        // не видит равномерный зигзаг, а штраф за знак обнулял награду.
        //
        // ПРЯМОЕ ИЗМЕРЕНИЕ: насколько грудь выбивается из линии
        // таз→голова. У прямого торса грудь ЛЕЖИТ на этой линии
        // (отклонение ~0). У зигзага — выпирает вбок.
        float postureDevSum = 0f;     // перпендикулярное отклонение, см
        float zigzagSum = 0f;         // для сравнения в логе
        int headMetricCount = 0;
        // НАКЛОН САМОЙ ГОЛОВЫ (по ориентации кости, не по позиции).
        //
        // ЗАМЕР (head_tilt): Head.up вбок = 18.0°, уши 18.2°, глаза 24.9°.
        // Голова завалена, хотя ЗВЕНЬЯ торса почти прямые (спина 0.7°,
        // грудь 5.6°). fPostureSide мерил только звенья и этого НЕ видел —
        // вот почему учитель был плохой.
        //
        // Берём ориентацию самой кости (Head.up): глаза катаются в орбите,
        // уши на jiggle, а ось макушки — честная.
        float headUpSideSum = 0f;

        // ПЕРЕКОС ПЛЕЧ — симметрия фронта.
        //
        // ЗАМЕР (posture_full): после обучения на наклон головы плечи
        // разъехались с 2.24 см до 5.75 см. Награда этого не видела:
        // мерила только звенья по X и голову, а ЛЕВОЕ/ПРАВОЕ плечо
        // относительно друг друга — нет. Это и есть «хуевый учитель».
        float shoulderSkewSum = 0f;
        float xcomErrSum = 0f;    // ошибка экстраполированного ЦМ
        int xcomCount = 0;
        float tiltAbsSum = 0f;    // суммарный наклон (для новой награды)
        // РАЗДЕЛЬНО ВПЕРЁД И ВБОК.
        //
        // БАГ: fUpright считался от tiltAbs = |вперёд| + |вбок| СУММОЙ.
        // Значит крен 13° вбок и наклон 13° вперёд были ОДИНАКОВЫ для
        // награды. Сеть выучила крен вбок (замер posture: 13.3°) и всё
        // равно получала высокий фитнес. Заказчик видел: «кренит влево».
        float tiltFwdSum = 0f;
        float tiltSideSum = 0f;
        float tiltRateSum = 0f;   // скорость изменения наклона
        int shiftCount = 0;
        float tiltSum = 0f;
        float motionSum = 0f;
        float footLiftMax = 0f;
        float driftMax = 0f;
        float minHeight = h0;

        // сколько времени она продержалась выше 70% высоты — главный градиент
        float uprightTime = 0f;
        // ПОРОГ СТОЙКИ: 85% высоты, а не 70%.
        // ЗАМЕР: при пороге 70% падение до 15%... но uprightTime всё равно
        // набирался за первые 2 секунды до падения, и fTime = 0.19.
        // А «рекорд 0.956» получался из fUpright и fHeight, которые
        // считаются по среднему и не видят, что кукла лежит.
        // Теперь «стоит» = таз выше 85% исходной высоты.
        float standThreshold = h0 * 0.85f;

        // НАКОПЛЕНИЕ ДЛЯ НОВОЙ НАГРАДЫ:
        //   angVelSumSq — сумма квадратов угловых скоростей (штраф за дрожь)
        //   actSum/actCount — активация по группам мышц (паттерн человека)
        float angVelSumSq = 0f;
        var actSum = new Dictionary<string, float>();
        var actCount = new Dictionary<string, int>();
        foreach (var m in mus.All)
            if (!actSum.ContainsKey(m.group)) { actSum[m.group] = 0f; actCount[m.group] = 0; }

        // ТОЛЧКИ ВО ВРЕМЯ ОБУЧЕНИЯ (этап 2: ловля ЦМ).
        //
        // Замер (push_test): мозг, обученный только стоять, ронялся от толчка
        // 60 Н — 1 попадание из 16. Его этому просто не учили.
        //
        // Теперь на 2-й секунде даётся толчок случайной силы и направления,
        // и фитнес награждает за то, что она УСТОЯЛА и вернула ЦМ в опору.
        // Толчок воспроизводимый (из rng особи), чтобы оценка была честной.
        // ТОЛЧОК НЕ ДЛЯ ВСЕХ ОСОБЕЙ: часть оценивается без толчка (стойка),
        // часть с толчком. Иначе сеть забывает спокойную стойку.
        // ДЕТЕРМИНИРОВАННО от весов: один и тот же мозг всегда получает
        // один и тот же тип испытания.
        TrialRandom = (PushSeedFor(weights) % 10000) / 10000f;
        bool pushThisTrial = pushEnabled && (TrialRandom < PushWeight);
        int pushFrame = 120;                     // 2-я секунда
        float pushForce = 0f;
        Vector3 pushDir = Vector3.zero;
        if (pushThisTrial)
        {
            // ФИКСИРОВАННЫЙ ТОЛЧОК НА ПОКОЛЕНИЕ.
            //
            // ЗАМЕР: раньше толчок вычислялся от хеша весов, то есть у каждой
            // особи был СВОЙ толчок. Из-за этого особи сравнивались по
            // везению, а не по умению: «повезло с лёгким толчком» выглядело
            // как «хорошо держит». Дообучение на толчки даже УХУДШИЛО
            // результат (5/8 -> 4/8).
            //
            // Теперь толчок задаётся НОМЕРОМ ПОКОЛЕНИЯ и одинаков для всех
            // особей поколения. Внутри поколения сравнение честное, а по
            // поколениям перебираются все направления и силы.
            pushForce = GenPushForce;
            pushDir = GenPushDir;
        }
        float comAfterPush = 0f;
        float heightAfterPush = h0;
        bool pushApplied = false;
        int ballsThrown = 0;
        float gaitErrSum = 0f; int gaitCount = 0;
        // МЕТРИКИ ХОДЬБЫ, а не просто перемещения.
        // Заказчик: «ходьба = голова и таз вертикально + работа ног:
        // вынос вперёд, опора, подтягивание, вынос второй».
        // Значит надо мерить: вертикальность головы, вертикальность таза,
        // и ПЕРЕСТАНОВКУ стоп (а не смещение тела).
        float headTiltSum = 0f, pelvisTiltSum = 0f, stepSum = 0f;
        int walkN = 0;
        Vector3 prevL = Vector3.zero, prevR = Vector3.zero;
        bool havePrev = false;

        // ПОПЕРЕМЕННОСТЬ: произведение углов левого и правого колена.
        // В противофазе произведение отрицательное (одна согнута, другая
        // разогнута). Синхронно или стоя — ноль. Это главный признак ходьбы.
        float altSum = 0f;
        int altN = 0;
        Vector3 walkStart = Vector3.zero;
        bool walkStartSet = false;

        // АМПЛИТУДА ДВИЖЕНИЯ КАЖДОГО СУСТАВА — главный признак ходьбы.
        //
        // ЗАМЕР (leg_motion): обученный мозг давал колено 1.1°, бедро 2.5° —
        // это ДРОЖАНИЕ, а не шаг. При этом fGait показывал 0.92, потому что
        // ошибка делилась на 90°, и стоя ровно она «попадала» в эталон
        // (эталон в среднем около нуля). fSteps тоже врал: путь стопы за
        // кадр от дрожания превышал порог 0.005 см.
        // Теперь мерим РАЗМАХ угла за прогон — дрожание его не даст.
        var ampMin = new float[MotorJoints.Length];
        var ampMax = new float[MotorJoints.Length];
        var ampRest = new Quaternion[MotorJoints.Length];
        for (int ai = 0; ai < MotorJoints.Length; ai++)
        {
            ampMin[ai] = 999f;
            ampMax[ai] = -999f;
            // ampRest НЕ заполняем здесь — только ПОСЛЕ RSI (ниже).
        }
        // RSI (Reference State Initialization) — СТАРТ В СЛУЧАЙНОЙ ФАЗЕ ШАГА.
        //
        // ЗАМЕР: при старте всегда из стойки (фаза 0, обе ноги прямые) сеть
        // застревает в привычке «стоять». Жёсткий порог (эталон >= 0.80)
        // дал фитнес ровно 0.000 на 10 поколений: мутация, которая чуть
        // шевельнула ногой, всё равно не дотягивает до 0.80, получает 0,
        // и эволюции не за что зацепиться.
        //
        // В DeepMimic это лечится RSI: эпизод начинается в СЛУЧАЙНОМ кадре
        // клипа, сразу в середине шага. У неё нет времени «застыть в стойку» —
        // единственный способ не упасть в первые 0.3 с это продолжить движение.
        //
        // Начинаем с RsiProbability = 0.35 (не сразу 1.0, чтобы не потерять
        // навык стойки), и повышаем по поколениям до 0.80.
        float rsiP = 0.35f;
        gaitPhase = 0f;
        if (gaitEnabled && gait != null && UnityEngine.Random.value < rsiP)
        {
            gaitPhase = UnityEngine.Random.value * gait.Duration;
            // выставить позу из клипа в этой фазе — прямо в мышцы
            gait.Sample(gaitPhase, out var rsiAng);
            if (rsiAng != null && mus != null)
            {
                for (int rj = 0; rj < MotorJoints.Length; rj++)
                {
                    int col = gait.IndexOf(MotorJoints[rj]);
                    if (col >= 0 && col < rsiAng.Length)
                        mus.SetTarget(MotorJoints[rj], rsiAng[col]);
                }
                Physics.SyncTransforms();
            }
        }

        // ЗАПОМИНАЕМ ПОЗУ ПОКОЯ ПОСЛЕ RSI.
        //
        // ЗАМЕР (reward hack): ampRest заполнялся ДО RSI, то есть до
        // телепорта в случайную фазу шага. Разница между «стоя» и
        // «телепортирована в фазу» засчитывалась как АМПЛИТУРА ДВИЖЕНИЯ.
        // Отсюда шаги 0.46 при реальных 8.8° на колене — она не двигалась,
        // а получала очки за сам старт.
        //
        // Теперь точка отсчёта — поза ПОСЛЕ телепорта, и амплитуда
        // считается только от реального движения мышц.
        for (int ai = 0; ai < MotorJoints.Length; ai++)
        {
            var at = FindMotorJoint(root, MotorJoints[ai]);
            if (at != null) ampRest[ai] = at.localRotation;
        }
        int ballsPerTrial = Mathf.Clamp(3 + balanceGen / 10, 3, 12);
        Transform chestT = null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == "Chest") { chestT = t; break; }

        for (int i = 0; i < STEPS; i++)
        {
            // ЭТАЛОН ХОДЬБЫ: сравниваем фактический угол сустава с траекторией.
            // Сеть не получает готовых углов — она получает ОШИБКУ и должна
            // сама найти, как её убрать. Силу по-прежнему выбирает сеть.
            if (gaitEnabled && gait != null && cord != null && cord.lastMotor != null)
            {
                // ЗАМЕДЛЕНИЕ: фаза идёт в GaitSlowdown раз медленнее,
                // поэтому шаг получается медленный и управляемый.
                // Заказчик: «сразу шустро никто ходить не умеет».
                gaitPhase += DT / Mathf.Max(0.1f, GaitSlowdown);
                // ДАТЧИК ФАЗЫ: сеть должна знать, где она в цикле походки.
                // Без этого следовать траектории, зависящей от времени,
                // физически невозможно (замер: эталон стоял на 0.21).
                if (cord != null)
                    cord.gaitPhase = Mathf.Repeat(gaitPhase / Mathf.Max(0.01f, gait.Duration), 1f);
                gait.Sample(gaitPhase, out var gAng);
                // СТОЛБЦЫ CSV ИДУТ ПО АЛФАВИТУ, а не в порядке MotorJoints:
                //   CSV:     Chest, Spine, Left Foot, Left Knee, Left leg, ...
                //   моторы:  Left leg, Right leg, Left Knee, Right Knee, ...
                // ЗАМЕР: сравнение по индексу давало «эталон 0.17» и не росло
                // 30 поколений — сравнивались РАЗНЫЕ суставы (грудь с бедром).
                // Теперь берём столбец по ИМЕНИ сустава.
                for (int gi = 0; gi < MotorJoints.Length; gi++)
                {
                    int col = gait.IndexOf(MotorJoints[gi]);
                    if (col < 0) continue;

                    // ФАКТИЧЕСКИЙ УГОЛ КОСТИ, а не targetRotation.
                    //
                    // ЗАМЕР: targetRotation — это ЦЕЛЬ, которую задаёт спинной
                    // мозг. Она не равна факту: физика может не успеть, а
                    // ограничения шарнира могут не пустить. Если сравнивать
                    // эталон с целью, сеть «попадает» в эталон, не двигаясь.
                    // Берём реальный поворот кости от позы покоя вокруг оси.
                    float act = 0f;
                    var jt = FindMotorJoint(root, MotorJoints[gi]);
                    if (jt != null)
                    {
                        var jj = jt.GetComponent<ConfigurableJoint>();
                        if (jj != null && _restLocalRot.TryGetValue(MotorJoints[gi], out var rq))
                        {
                            Quaternion delta = jt.localRotation * Quaternion.Inverse(rq);
                            Vector3 ax = jj.axis.normalized;
                            float a = 2f * Mathf.Atan2(
                                Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), ax), delta.w);
                            act = a * Mathf.Rad2Deg;

                            // ЗНАК КОЛЕНА И ЛОКТЯ ИНВЕРТИРОВАН.
                            //
                            // ЗАМЕР (knee_sign): подали цель -30°, а замер по
                            // jj.axis дал +30°. Пределы колена -131..0, значит
                            // гнётся в МИНУС. RoxySpinalCord.ReadLimits для
                            // колена инвертирует знак (lo=0, hi=131), поэтому
                            // сеть считает, что гнётся в плюс.
                            //
                            // Эталон H_Walking требует колено -27° (согнуто).
                            // Без инверсии тренер сравнивал +30 с -27 —
                            // ошибка 57°, и fGait всегда был низким.
                            string jn = MotorJoints[gi];
                            if ((jn.Contains("Knee") || jn.Contains("Elbow"))
                                && jj.lowAngularXLimit.limit < 0f
                                && jj.highAngularXLimit.limit <= 0f)
                                act = -act;
                        }
                    }

                    // POSE REWARD ПО ФОРМУЛЕ DEEPMIMIC: exp-штраф.
                    //
                    // БЫЛО: err = |act - gAng| / 90, то есть при размахе 2°
                    // ошибка 0.02 и fGait 0.98. Именно поэтому СТОЯ она
                    // получала «эталон 0.92» — метрика не различала
                    // «стою» и «иду по эталону».
                    //
                    // СТАЛО: exp(-|ошибка в градусах| / 15). При 2° = 0.88,
                    // при 15° = 0.37, при 30° = 0.13. Теперь стоять ровно
                    // не даёт попасть в эталон, который требует колено 35°.
                    float errDeg = Mathf.Abs(act - gAng[col]);
                    gaitErrSum += Mathf.Exp(-errDeg / 15f);
                    gaitCount++;
                }
            }

            // МЕТРИКИ ХОДЬБЫ: вертикальность головы и таза + перестановка стоп.
            //
            // ЗАКАЗЧИК: «ты меряешь ходьбу просто замеряя перемещение,
            // поэтому она никогда не ходила, она тупо падает. Ходьба =
            // голова и таз вертикально + работа ног: вынос вперёд и опора
            // на неё, подтягивание и вынос второй».
            //
            // Мерим именно это:
            //   • вертикальность ГОЛОВЫ (не заваливается ли корпус);
            //   • вертикальность ТАЗА (не крутится ли);
            //   • перестановку СТОП (шаги, а не просто дрейф тела).
            if (gaitEnabled)
            {
                var hd = FindMotorJoint(root, "Head");
                var pv = rig != null ? rig.pelvis : null;

                // ВЕРТИКАЛЬНОСТЬ ЧЕРЕЗ МИРОВЫЕ ВЕКТОРЫ, А НЕ ЛОКАЛЬНЫЙ up.
                //
                // ЗАМЕР (axis_orient): у Hips локальная ось up = (0,-1,0),
                // то есть ПЕРЕВЁРНУТА на 180°. Поэтому
                //   Vector3.Angle(pv.up, Vector3.up) = 180° ВСЕГДА,
                // и fWalkPelvis = 1 - 180/35 = 0 при любом положении.
                // Из-за этого фитнес ходьбы был ровно 0.
                //
                // Теперь меряем НАПРАВЛЕНИЕ КОРПУСА: вектор от таза к груди
                // и от таза к голове. Он не зависит от ориентации локальных
                // осей костей скелета.
                // АМПЛИТУДА каждого сустава: размах угла от позы покоя.
                // Дрожание в 1-2° не даст большого размаха, а шаг даст.
                for (int ai = 0; ai < MotorJoints.Length; ai++)
                {
                    var at = FindMotorJoint(root, MotorJoints[ai]);
                    if (at == null) continue;
                    Quaternion dd = at.localRotation * Quaternion.Inverse(ampRest[ai]);
                    dd.ToAngleAxis(out float aAng, out Vector3 aAx);
                    if (aAng > 180f) aAng -= 360f;
                    float aDeg = Mathf.Abs(aAng);
                    if (aDeg < ampMin[ai]) ampMin[ai] = aDeg;
                    if (aDeg > ampMax[ai]) ampMax[ai] = aDeg;
                }

                // ПОПЕРЕМЕННОСТЬ: произведение знаковых углов коленей.
                // В противофазе (одна согнута, другая нет) — отрицательное.
                // Синхронно или стоя — ноль. Это и есть признак ходьбы.
                {
                    float kL = SignedAng(root, "Left Knee", ampRest, MotorJoints);
                    float kR = SignedAng(root, "Right Knee", ampRest, MotorJoints);
                    altSum += kL * kR;
                    altN++;
                }

                if (hd != null && pv != null)
                {
                    Vector3 spineUp = hd.position - pv.position;
                    if (spineUp.sqrMagnitude > 1e-6f)
                        headTiltSum += Vector3.Angle(spineUp, Vector3.up);

                    var chT = FindMotorJoint(root, "Chest");
                    if (chT != null)
                    {
                        Vector3 pelvisUp = chT.position - pv.position;
                        if (pelvisUp.sqrMagnitude > 1e-6f)
                            pelvisTiltSum += Vector3.Angle(pelvisUp, Vector3.up);
                    }
                }

                var lfT = FindMotorJoint(root, "Left Foot");
                var rfT = FindMotorJoint(root, "Right Foot");
                if (lfT != null && rfT != null)
                {
                    if (havePrev)
                        stepSum += (lfT.position - prevL).magnitude
                                 + (rfT.position - prevR).magnitude;
                    prevL = lfT.position; prevR = rfT.position;
                    havePrev = true;
                }
                walkN++;
            }

            // ШАРЫ В РЕЖИМЕ УСТОЙЧИВОСТИ: летят в куклу, пока она стоит.
            // Заказчик: «кидать в неё шары — пусть учится ловить себя ногой,
            // выставлять её». Это не толчок в грудь, а внешнее воздействие
            // в случайную кость: может прилететь в ногу, в бок, в спину.
            //
            // КУРРИКУЛУМ: сначала мало шаров и редко, потом чаще.
            // ЗАМЕР: при частых шарах кукла падала за 1.6-2.2 с и не училась.
            if (balanceEnabled && rig != null && i > 60)
            {
                int interval = Mathf.Max(40, 200 - balanceGen * 4);
                if (i % interval == 0 && ballsThrown < ballsPerTrial)
                {
                    rig.ThrowBall();
                    ballsThrown++;
                }
            }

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

            // КОМАНДА ПЕРЕНОСА ВЕСА (этап 3): синусоида 0.25 Гц.
            // Период 4 с — успевает перенести вес и вернуться.
            float cmd = shiftEnabled
                ? Mathf.Sin(i * DT * 2f * Mathf.PI * ShiftFreq) * ShiftAmplitude
                : 0f;
            if (cord != null) cord.commandLateral = cmd;

            // КОМАНДА ПРИСЕДА: медленная волна, чтобы сеть успевала
            // и присесть, и встать, и удержать равновесие.
            if (cord != null && squatEnabled)
                cord.commandSquat = Mathf.Sin(i * DT * 2f * Mathf.PI * SquatFreq);

            // спинной мозг думает, затем физика
            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();

            // ОБЯЗАТЕЛЬНО: обновить сенсоры ЦМ и наклона.
            // Без этого body.comError и tilt всегда 0, и фитнес не зависит
            // от поведения — все особи получали одинаковые 0.40, обучение
            // стояло на месте.
            body.Step(DT);

            // АМПЛИТУДА ОТКЛИКА НА КОМАНДУ ПЕРЕНОСА (этап 3).
            //
            // ЗАМЕР: раньше здесь считалась только средняя ошибка
            // |shareL - targetL|. Она давала 0.45 ДАЖЕ ПРИ ПОЛНОМ отсутствии
            // переноса: кукла стоит ровно 50/50, а цель колеблется вокруг 0.5,
            // поэтому средняя ошибка мала. Фитнес «рос» без всякого навыка.
            //
            // Теперь меряем РАЗМАХ доли веса — его не обмануть:
            // стоять неподвижно = размах 0.
            if (shiftEnabled && skin != null)
            {
                float wl = skin.weightLeft, wr = skin.weightRight;
                float tot = wl + wr;
                if (tot > 1f)
                {
                    float shareL = wl / tot;                  // 0..1

                    // МЕРЯЕМ ОБЕ СТОРОНЫ ОТДЕЛЬНО.
                    // Замер (weight_shift): амплитуда 29%, но влево доходило
                    // до 73%, а вправо только 44% — сеть выучила «валиться
                    // влево» вместо «слушать знак команды».
                    if (cmd > 0.1f && shareL < leftMin) leftMin = shareL;
                    if (cmd < -0.1f && shareL > rightMax) rightMax = shareL;

                    // ФАКТИЧЕСКАЯ НЕЙТРАЛЬ СЕТИ.
                    // Замер (weight_shift): доля веса гуляет 0.41-0.63, то есть
                    // центр диапазона 0.52, а не 0.50. Если мерить амплитуду
                    // от 0.50, то вправо остаётся всего 0.02 запаса, и
                    // симметричный перенос выглядит невозможным — хотя сеть
                    // просто стоит чуть со смещением. Меряем от её собственной
                    // нейтрали, и добавляем отдельный штраф за смещение.
                    if (Mathf.Abs(cmd) < 0.1f)
                    {
                        neutralSum += shareL;
                        neutralCount++;
                    }
                    if (shareL > shiftShareMax) shiftShareMax = shareL;
                    shiftCount++;
                }
            }

            // НАКЛОН: абсолютный угол корпуса и скорость его изменения.
            // ЗАМЕР (плеер): таз 99%, ЦМ 0.3 см — а наклон медленно рос
            // 9.4° -> 10.2° за минуту. comError этого НЕ ловит, потому что
            // стопы наклоняются вместе с телом и относительная ошибка мала.
            // Поэтому главной метрикой становится сам наклон.
            // XCoM-ОШИБКА (некролог): куда ЛЕТИТ центр масс с учётом скорости.
            // Это главная метрика живого баланса: по ней человек понимает,
            // что пора отдать таз или надавить носками.
            {
                Vector3 c = body.com, cv = body.comVelocity;
                float hCom = Mathf.Max(0.1f, c.y - body.supportCenter.y);
                float om = Mathf.Sqrt(9.81f / hCom);
                Vector3 xc = c + cv / Mathf.Max(0.1f, om);
                Vector3 d = xc - body.supportCenter; d.y = 0f;
                xcomErrSum += d.magnitude;
                xcomCount++;
            }

            // СГОРБЛЕННОСТЬ: голова относительно таза (замер hunch давал
            // 11.5 см вперёд — заказчик видел именно это).
            {
                var hd = Find(root, "Head");
                if (hd != null && hips != null)
                {
                    Vector3 d = hd.position - hips.position;
                    hunchSum += Mathf.Abs(Vector3.Dot(d, Vector3.forward));
                    hunchCount++;

                    // КРЕН ПО ГОЛОВЕ: угол таз→голова от вертикали + сдвиг в см.
                    // Именно это видит заказчик, когда говорит «кренит влево».
                    float upAbs = Mathf.Abs(d.y) + 1e-6f;
                    headTiltSideSum += Mathf.Abs(Mathf.Atan2(d.x, upAbs) * Mathf.Rad2Deg);
                    headSideOffSum += Mathf.Abs(d.x) * 100f;

                    // СУММА |УГЛОВ| + ШТРАФ ЗА ЗИГЗАГ.
                    //
                    // Сумма ловит общий изгиб торса, знаки ловят «гармошку»:
                    //   прямой торс:    +6.5, +10.4, +11.1 -> penalty 0
                    //   зигзаг:         +6.5, -10.4, +11.1 -> penalty 2
                    //
                    // Без штрафа сеть гнёт звенья в разные стороны: голова
                    // остаётся над тазом (сдвиг 0.2 см), а шея сломана.
                    var spT = Find(root, "Spine");
                    var chT = Find(root, "Chest");
                    var nkT = Find(root, "Neck");
                    if (spT != null && chT != null && nkT != null)
                    {
                        Vector3 v1 = chT.position - spT.position;
                        Vector3 v2 = nkT.position - chT.position;
                        Vector3 v3 = hd.position - nkT.position;
                        // СУММА |УГЛОВ| ЗВЕНЬЕВ ТОРСА.
                        //
                        // ЗАМЕР (neck_numeric): под толчком шея складывалась
                        // с 16.7° до 78° и НЕ возвращалась. Причина — сеть
                        // держала голову «ровно в пространстве» ради
                        // fUprightSide (вес 0.32), а шею выгибала как хотела.
                        //
                        // Теперь голова НЕ получает награду сама по себе:
                        // она получает её только через произведение с прямой
                        // шеей (gate в fit). А сумма углов звеньев —
                        // ГЛАВНАЯ метрика вертикальности.
                        float g1 = Mathf.Atan2(v1.x, Mathf.Abs(v1.y) + 1e-6f) * Mathf.Rad2Deg;
                        float g2 = Mathf.Atan2(v2.x, Mathf.Abs(v2.y) + 1e-6f) * Mathf.Rad2Deg;
                        float g3 = Mathf.Atan2(v3.x, Mathf.Abs(v3.y) + 1e-6f) * Mathf.Rad2Deg;
                        postureSideSum += Mathf.Abs(g1) + Mathf.Abs(g2) + Mathf.Abs(g3);

                        // ОРИЕНТАЦИЯ КАЖДОЙ КОСТИ — по обеим осям.
                        //
                        // ЗАМЕР (pose_orient): шея выгнута 16.1° вбок и
                        // 11.9° вперёд, а голова сверху выровнена до 1.0°.
                        // Прежняя сумма мерила ТОЛЬКО переходы между
                        // позициями костей: «шея→голова» это уже голова,
                        // сама кость Neck в награду не входила вообще.
                        //
                        // Теперь: up каждой кости от вертикали, вбок + вперёд.
                        float orientSum = 0f;
                        foreach (var bt in new[] { spT, chT, nkT, hd })
                        {
                            Vector3 bu = bt.up;
                            orientSum += Mathf.Abs(Mathf.Atan2(bu.x, Mathf.Abs(bu.y) + 1e-6f) * Mathf.Rad2Deg);
                            orientSum += Mathf.Abs(Mathf.Atan2(bu.z, Mathf.Abs(bu.y) + 1e-6f) * Mathf.Rad2Deg);
                        }

                        orientSideSum += orientSum;
                        // зигзаг — только для лога
                        const float DEAD = 2f;
                        int sg1 = Mathf.Abs(g1) < DEAD ? 0 : System.Math.Sign(g1);
                        int sg2 = Mathf.Abs(g2) < DEAD ? 0 : System.Math.Sign(g2);
                        int sg3 = Mathf.Abs(g3) < DEAD ? 0 : System.Math.Sign(g3);
                        zigzagSum += Mathf.Abs(sg1 - sg2) + Mathf.Abs(sg2 - sg3);

                        // НАКЛОН ГОЛОВЫ: ось макушки от вертикали.
                        // Не глаза (катаются) и не уши (jiggle) — сама кость.
                        Vector3 hUp = hd.up;
                        headUpSideSum += Mathf.Abs(Mathf.Atan2(hUp.x, Mathf.Abs(hUp.y) + 1e-6f) * Mathf.Rad2Deg);
                    }

                        // ПЕРЕКОС ПЛЕЧ: разница высот левого и правого.
                        var lshT = Find(root, "Left Shoulder");
                        var rshT = Find(root, "Right Shoulder");
                        if (lshT != null && rshT != null)
                            shoulderSkewSum += Mathf.Abs(lshT.position.y - rshT.position.y) * 100f;
                    headMetricCount++;
                }
            }

            // СМЕЩЕНИЕ ТАЗА ВБОК — главная величина переноса веса.
            // Заказчик: «таз и спина, оставаясь прямыми, перемещались от
            // одной ноги к другой». Значит мерить надо именно ХОД ТАЗА,
            // а не перетекание веса: вес можно «перенести» и падением.
            if (hips != null)
            {
                float hx = hips.position.x;
                if (hx < pelvisMinX) pelvisMinX = hx;
                if (hx > pelvisMaxX) pelvisMaxX = hx;
            }

            float tiltAbs = Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg);
            tiltAbsSum += tiltAbs;
            tiltFwdSum += Mathf.Abs(body.tiltFwdDeg);
            tiltSideSum += Mathf.Abs(body.tiltSideDeg);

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

            // НАКОПЛЕНИЕ для награды: дрожь и активация по группам
            float avs = 0f;
            foreach (var rb in rig.bodies)
                if (rb != null) { var w = rb.angularVelocity; avs += w.sqrMagnitude; }
            angVelSumSq += avs;

            foreach (var m in mus.All)
            {
                if (m.joint == null || !actSum.ContainsKey(m.group)) continue;
                actSum[m.group] += m.joint.slerpDrive.maximumForce /
                                   Mathf.Max(1f, RoxyMuscles.ForceFor(m.group));
                actCount[m.group]++;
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
        // НАГРАДА ПЕРЕСТРОЕНА: ГЛАВНОЕ — ВЕРТИКАЛЬНОСТЬ, А НЕ ЦМ.
        //
        // ЗАМЕР (плеер, 56 секунд): высота 99%, comError 0.3 см — идеально
        // по старым метрикам. НО наклон медленно рос 9.4° -> 10.2°.
        // Заказчик увидел именно это: «медленный завал, мышцы не работают».
        //
        // Причина: comError = |ЦМ - центр стоп|. Когда корпус наклоняется,
        // стопы поворачиваются вместе с ним, и ОТНОСИТЕЛЬНАЯ ошибка остаётся
        // малой. Метрика слепа к завалу.
        //
        // Поэтому главной становится ВЕРТИКАЛЬНОСТЬ корпуса (наклон от
        // вертикали) и ОТСУТСТВИЕ СКОРОСТИ НАКЛОНА. Если таз наклонён —
        // сеть обязана его выпрямить, «замереть» больше не пройдёт.
        float avgTiltAbs = tiltAbsSum / Mathf.Max(1, STEPS);   // градусы
        float avgTiltRate = tiltRateSum / Mathf.Max(1, STEPS); // °/с

        // XCoM-награда из некролога: exp(-15 * xcomError).
        // Замер com_calibration: у стойки ошибка 1-3 см, у падения 73 см.
        // exp(-15*0.02) = 0.74, exp(-15*0.05) = 0.47, exp(-15*0.10) = 0.22.
        float avgXcom = xcomCount > 0 ? xcomErrSum / xcomCount : 0f;
        // ФИКС 3: ГРАДИЕНТ ДЛЯ fXcom.
        //
        // АУДИТ: exp(-15*0.20) = 0.05 при 20 см, exp(-15*0.40) = 0.002.
        // Разница между «плохо» и «очень плохо» неразличима — градиент ~0.
        //
        // max(0, 1 - err/0.30): линейный до 30 см, дальше 0 (насыщение).
        float fXcom = Mathf.Max(0f, 1f - avgXcom / 0.30f);

        // ОСАНКА: голова должна быть НАД тазом, а не впереди.
        // Замер hunch: 11.5 см вперёд при вертикальном тазе — сгорбленность.
        float avgHunch = hunchCount > 0 ? hunchSum / hunchCount : 0f;
        // ФИКС 2: ЗАКРЫТ ОБХОД fPosture.
        //
        // АУДИТ: fPosture меряет ТОЛЬКО вперёд — Dot(head-hips, forward).
        // Голова вбок на 13 см давала fPosture = 1.00. Именно этим сеть
        // и пользовалась: держала голову ровно по Z, а вбок заваливала.
        //
        // Теперь произведение: чтобы получить 1.0, нужно И не горбиться
        // вперёд, И не уводить голову вбок.
        // МЕТРИКИ ГОЛОВЫ ОБЪЯВЛЯЮТСЯ ЗДЕСЬ: их использует и fPosture, и
        // fUprightSide, и fPostureSide. Раньше они были ниже — fPosture
        // не скомпилировался бы.
        float avgHeadTiltSide = headTiltSideSum / Mathf.Max(1, headMetricCount);
        float avgHeadSideOff = headSideOffSum / Mathf.Max(1, headMetricCount);

        float fPosture = Mathf.Exp(-Mathf.Pow(avgHunch / 0.03f, 2f))
                        * Mathf.Max(0f, 1f - avgHeadSideOff / 20f);

        // РАЗДЕЛЬНЫЕ КОМПОНЕНТЫ НАКЛОНА.
        //
        // ВБОК СТРОЖЕ (порог 2°, а не 3°): крен вбок опаснее — он ведёт
        // к падению в сторону, тогда как наклон вперёд ловится шагом.
        float avgTiltFwd = tiltFwdSum / Mathf.Max(1, STEPS);
        float avgTiltSide = tiltSideSum / Mathf.Max(1, STEPS);
        // ЛИНЕЙНЫЙ С НАСЫЩЕНИЕМ (формула заказчика).
        //
        // ЗАМЕР (lean_feasibility): exp(-(17/2)^2) = 0.000000. Градиента нет,
        // сеть не может улучшаться — плато 0.80 при крене 17°.
        //
        // max(0, 1 - |угол|/30):
        //   0°  -> 1.00
        //   17° -> 0.43   <- ГРАДИЕНТ ЕСТЬ
        //   30° -> 0.00   <- насыщение, дальше не «боится»
        //
        // Не обнуляется как exp, но и не растёт бесконечно как чистый
        // линейный: за 30° штраф не увеличивается.
        float fUprightFwd = 1f / (1f + avgTiltFwd / 30f);

        // КРЕН ПО ГОЛОВЕ + СДВИГ В СМ, ПРОИЗВЕДЕНИЕМ.
        //
        // ЗАМЕР (torso_geometry): сеть обходила награду — держала таз
        // ровно, а торс складывала вбок гармошкой (14°+22°+34° в одну
        // сторону). Голова уходила на 13.1 см, а награда по таз→грудь
        // этого не видела (13.5°).
        //
        // Произведение не даёт обмануть одно через другое: для 1.0 нужно
        // И угол <30°, И сдвиг головы <20 см.
        // (avgHeadTiltSide и avgHeadSideOff объявлены выше — их использует fPosture)
        float fUprightSide = Mathf.Max(0f, 1f - avgHeadTiltSide / 30f)
                           * Mathf.Max(0f, 1f - avgHeadSideOff / 20f);

        // ГЛАВНАЯ НАГРАДА ЗА ВЕРТИКАЛЬНОСТЬ: СУММА УГЛОВ ЗВЕНЬЕВ.
        //
        // ЗАМЕР (neck_numeric): сеть обходила награду — держала голову
        // ровно ради fUprightSide, а шею выгибала до 78° под толчком.
        //
        // Теперь fUprightSide для головы УБРАН из fit. Голова получает
        // награду ТОЛЬКО через произведение с прямой шеей (gate в fit).
        float avgPostureSide = postureSideSum / Mathf.Max(1, headMetricCount);
        float avgZigzag = zigzagSum / Mathf.Max(1, headMetricCount);   // для лога

        // ДЕЛИТЕЛЬ 30 (было 60): штраф втрое жёстче. При 15° = 0.50,
        // при 30° = 0.0. Раньше 30° давало 0.50 и сеть не старалась.
        // ДЕЛИТЕЛЬ 45 (было 30): при 24° давало 0.20 — почти ноль.
        // Звенья типично 19-24°, поэтому нужен запас, иначе градиент
        // исчезает ровно там, где сеть должна стараться.
        // ДЕЛИТЕЛЬ 30: цель 15° -> 0.50, текущее 24° -> 0.20. Разница 0.30.
        // При делителе 45 разница была только 0.20 — сеть не старалась.
        // ФОРМА 1/(1+x/k) — НИКОГДА НЕ ОБНУЛЯЕТСЯ.
        //
        // max(0, 1-x/d) упирается в ноль при x=d, и там ГРАДИЕНТ ИСЧЕЗАЕТ.
        // Я четырежды на этом попадался: exp, потом три раза max(0,...).
        // 1/(1+x/k) положительна всегда, градиент есть при любом x.
        //
        // k=30: 0°->1.00  15°->0.67  24°->0.56  60°->0.33
        // ГЛАВНОЕ ЧИСЛО — СУММА ОРИЕНТАЦИЙ КОСТЕЙ (не позиций!).
        //
        // ЗАМЕР (pose_orient): шея выгнута 16.1°+11.9°, голова выровнена 1.0°.
        // Прежняя метрика по позициям этого не видела — кость Neck в неё
        // не входила. Теперь каждая из 4 костей даёт 2 оси.
        //
        // k=40: идеал 0° -> 1.00, 15° -> 0.73, 40° -> 0.50, 80° -> 0.33
        float avgOrient = orientSideSum / Mathf.Max(1, headMetricCount);
        float fPostureSide = 1f / (1f + avgOrient / 40f);

        // Общий наклон таза — нужен для режимов приседа/толчка/переноса.
        float fUpright = Mathf.Exp(-Mathf.Pow(avgTiltAbs / 3f, 2f));

        // ГОЛОВА: НАКЛОН ОСИ МАКУШКИ. Замер head_tilt: 18.0° вбок,
        float avgHeadUpSide = headUpSideSum / Mathf.Max(1, headMetricCount);
        // ДЕЛИТЕЛЬ 45, А НЕ 20.
        //
        // ЗАМЕР: при голове 24.5° формула с делителем 20 давала 0.00 —
        // градиента НЕТ, сеть не видела разницы между 24° и 45° и спокойно
        // валила голову, забирая очки на симметрии плеч.
        //
        // max(0, 1 - угол/45): 0° -> 1.00, 20° -> 0.56, 24° -> 0.47,
        // 45° -> 0.00. Градиент есть всегда, пока голова не завалена на 45°.
        // ДЕЛИТЕЛЬ 20: цель 3° -> 0.85, текущее 18° -> 0.10. Разница 0.75.
        // При делителе 45 разница была 0.33 — наклон головы почти не наказывался.
        // k=10: 0°->1.00  3°->0.77  18°->0.36  45°->0.18
        float fHead = 1f / (1f + avgHeadUpSide / 10f);

        // ОБЩАЯ ОСАНКА — ПРОИЗВЕДЕНИЕ, А НЕ СУММА.
        //
        // ЗАМЕР (posture_full): дал голове 0.50 и плечам 0.10 — сеть
        // выпрямила ОСЬ головы (0.9°), а всё тело завалила: плечи
        // 5.88 см перекос, голова сдвинута 4.83 см.
        //
        // Сумма позволяет торговать: одно хорошо, другое плохо — итог тот же.
        // Произведение запрещает обмен: если хоть один множитель мал,
        // обнуляется вся награда. Только так сеть обязана решить ВСЁ.
        // (fPostureTotal считается НИЖЕ, после fShoulderSym)
        // СИММЕТРИЯ ПЛЕЧ: порог 1.5 см, дальше линейно вниз.
        float avgShoulderSkew = shoulderSkewSum / Mathf.Max(1, headMetricCount);
        // ДЕЛИТЕЛЬ 20, А НЕ 6. Та же ошибка, что была с fHead и exp.
        // При 7.4 см формула с делителем 6 давала 0.00 — градиента нет.
        // max(0, 1 - skew/20): 0 см -> 1.00, 5 -> 0.75, 7.4 -> 0.63, 20 -> 0.
        // ДЕЛИТЕЛЬ 8: цель 1.5 см -> 0.81, текущее 4.21 -> 0.47. Разница 0.34.
        // При делителе 20 разница была 0.13 — перекос почти не наказывался.
        // k=2: 0 см->1.00  1.5->0.57  4.2->0.32  10->0.17
        float fShoulderSym = 1f / (1f + avgShoulderSkew / 2f);
        // ЕДИНАЯ МЕТРИКА: РАССТОЯНИЕ ДО ИДЕАЛЬНОЙ ПОЗЫ.
        //
        // ШЕСТЬ попыток с суммой наград дали обмен: сеть улучшала одно
        // и ухудшала другое, а фитнес оставался тем же. Произведение
        // тоже обходится: 0.3*0.9*0.2 = 0.054 достигается разными
        // комбинациями. Здесь ОДНО число — евклидово расстояние до
        // идеала в единицах допуска. Обмен невозможен: ухудшение
        // любого компонента увеличивает корень, компенсации нет.
        float poseErr = Mathf.Sqrt(
              Mathf.Pow(avgShoulderSkew / 1.5f, 2f)
            + Mathf.Pow(avgHeadSideOff / 1.5f, 2f)
            + Mathf.Pow(avgHeadUpSide / 3f, 2f)
            + Mathf.Pow(avgOrient / 15f, 2f));
        float fPose = 1f / (1f + poseErr);
        // Для режимов толчка/переноса (не для стойки).
        float fNoTiltRate = Mathf.Exp(-Mathf.Pow(avgTiltRate / 2f, 2f));
        //
        // ЗАМЕР (muscle_audit): сеть жала ВСЕ 8 суставов ровно по 50% и
        // стояла столбом. Человек так не стоит: в спокойной стойке ведёт
        // ГОЛЕНОСТОП (камбаловидная мышца ловит наклон, тело — перевёрнутый
        // маятник), колени выпрямлены и почти молчат, бёдра работают только
        // на боковой наклон, а контроллер МИНИМИЗИРУЕТ усилие.
        //
        // ЗАМЕР (com_calibration): ошибка ЦМ у стойки 1.1-2.7 см, у падения
        // 73 см. Коэффициент k=30 разделяет их: на 2.7 см exp=0.445,
        // на 5 см exp=0.223, на 10 см exp=0.050, на 73 см ≈ 0.
        //
        //   ЦМ (экспонента)  55% — главная награда, как в некрологе
        //   время стойки    20% — не падала
        //   высота          10% — не просела
        //   наклон           8% — вертикально
        //   ТИШИНА           7% — штраф за угловые скорости
        //   ЭКОНОМИЯ        −    штраф за суммарное усилие
        //   АСИММЕТРИЯ      −    штраф за равномерность (нужен голеностоп-лидер)
        // ФИКС 3: ГРАДИЕНТ ДЛЯ fComExp (та же причина).
        float fComExp = Mathf.Max(0f, 1f - avgCom / 0.30f);
        float fTime = Mathf.Clamp01(uprightTime / 10f);
        float fHeight = Mathf.Clamp01(heightPct);
        float fTilt = Mathf.Clamp01(1f - avgTilt / 45f);

        // ТИШИНА: сумма квадратов угловых скоростей всех тел.
        // Некролог: мягкий штраф -0.005 * sumSq научил не «пилить» моторами
        // в покое, но не мешал включаться при ударе. Держим его долей
        // от награды за ЦМ (ориентир 1-13%), иначе утянет награду в минус.
        float angVelSq = angVelSumSq / Mathf.Max(1, STEPS);
        float fStill = 1f / (1f + angVelSq * 0.001f);

        // ЭКОНОМИЯ И АСИММЕТРИЯ.
        // Считаем активацию по группам: голеностоп, колено, бедро, корпус.
        // Человек: голеностоп ведёт, остальное молчит. Если сеть жмёт всё
        // ровно — это не человеческий паттерн, штрафуем.
        float actAnkle = 0f, actKnee = 0f, actHip = 0f, actTorso = 0f;
        ComputeGroupActivation(actSum, actCount, out actAnkle, out actKnee, out actHip, out actTorso);

        float totalAct = (actAnkle + actKnee + actHip + actTorso) / 4f;
        float fEconomy = Mathf.Clamp01(1f - totalAct / 0.85f);   // меньше жмёт — лучше

        // Асимметрия: голеностоп должен быть заметно активнее колена и корпуса
        float lead = actAnkle - Mathf.Max(actKnee, actTorso);
        float fPattern = Mathf.Clamp01(0.5f + lead * 2f);

        // ВОССТАНОВЛЕНИЕ ПОСЛЕ ТОЛЧКА (этап 2)
        float fRecover = 1f;
        if (pushThisTrial && pushApplied)
        {
            float comOK = Mathf.Clamp01(1f - comAfterPush / 0.10f);
            float hOK = Mathf.Clamp01(heightAfterPush / Mathf.Max(1e-4f, h0));
            fRecover = 0.5f * comOK + 0.5f * hOK;
        }        // 0.5 = ровно, >0.5 = голеностоп ведёт

        // ПЕРЕНОС ВЕСА (этап 3): АМПЛИТУДА ОТКЛИКА, а не средняя ошибка.
        // Замер: средняя ошибка |share-target| давала 0.45 даже при полном
        // отсутствии переноса — кукла стоит ровно 50/50, а цель колеблется
        // вокруг 0.5, поэтому средняя ошибка мала. Амплитуду это не обманет.
        float fShift = 0f;
        if (shiftEnabled && shiftCount > 0)
        {
            // ХУДШАЯ ИЗ ДВУХ СТОРОН: симметричный перенос обязателен.
            // Замер (weight_shift): амплитуда 29%, но влево доходило до 73%,
            // а вправо только 44% — сеть выучила «валиться влево», а не
            // «слушать знак команды».
            // Нейтраль сети, а не 0.50: замер показал центр диапазона 0.52.
            float neutral = neutralCount > 0 ? neutralSum / neutralCount : 0.5f;
            float ampL = Mathf.Clamp01((neutral - leftMin) / 0.15f);   // влево
            float ampR = Mathf.Clamp01((rightMax - neutral) / 0.15f);  // вправо

            // СИММЕТРИЯ: худшая из сторон.
            float sym = Mathf.Min(ampL, ampR);

            // ШТРАФ ЗА СМЕЩЁННУЮ НЕЙТРАЛЬ: стоять надо ровно.
            float centering = Mathf.Clamp01(1f - Mathf.Abs(neutral - 0.5f) / 0.10f);

            // ПЕРЕНОС ТОЛЬКО ПРИ ПРЯМОМ ТАЗЕ.
            //
            // ЗАМЕР (wide_stance) вскрыл главное:
            //   как есть:     перенос 14%, наклон таза  0.3°
            //   отведены 12°: перенос 61%, наклон таза 50.4°
            //   отведены 20°: перенос 51%, наклон таза 58.0°
            //
            // То есть единственный найденный сетью способ перенести вес —
            // ЗАВАЛИТЬСЯ. Заказчик: «таз и спина должны оставаться в прямом
            // положении и перемещаться от одной ноги к другой».
            // Значит перенос, полученный наклоном, не должен засчитываться.
            //
            // avgTiltAbs — средний суммарный наклон корпуса за прогон.
            // До 4° считаем прямым, дальше перенос обесценивается.
            float straight = Mathf.Clamp01(1f - Mathf.Max(0f, avgTiltAbs - 4f) / 8f);

            // ХОД ТАЗА ВБОК: 6 см — уверенный перенос для стойки 22 см.
            float travel = pelvisMaxX - pelvisMinX;
            float fTravel = Mathf.Clamp01(travel / 0.06f);

            // Перенос засчитывается, только если ТАЗ РЕАЛЬНО ЕДЕТ ВБОК,
            // а не просто вес перетекает при наклоне.
            fShift = Mathf.Min(sym, fTravel) * centering * straight;
        }

        // ПРИСЕД: главное — опуститься по команде и вернуться, не упав.
        float fSquat = 0f;
        if (squatEnabled)
        {
            // глубина: насколько таз опускался ниже стойки
            float depth = Mathf.Clamp01((h0 - minHeight) / 0.20f);
            // возврат: финальная высота должна быть близка к исходной
            float back = Mathf.Clamp01((hips.position.y / Mathf.Max(1e-4f, h0) - 0.80f) / 0.20f);
            // не упал: таз не проваливался ниже 60%
            float notFallen = Mathf.Clamp01((minHeight / Mathf.Max(1e-4f, h0) - 0.55f) / 0.15f);
            fSquat = Mathf.Min(depth, Mathf.Min(back, notFallen));
        }

        // ХОДЬБА: следование эталону + не упасть.
        float fGait = 0f;
        if (gaitEnabled && gaitCount > 0)
        {
            // gaitErrSum теперь сумма exp(-err/15) по суставам и шагам,
            // а не сумма ошибок. Поэтому делим напрямую.
            fGait = Mathf.Clamp01(gaitErrSum / gaitCount);
        }

        // ХОДЬБА КАК ХОДЬБА, А НЕ ПЕРЕМЕЩЕНИЕ.
        // Заказчик: «ходьба = голова и таз вертикально + работа ног».
        float fWalkHead = 0f, fWalkPelvis = 0f, fSteps = 0f;
        float fAltern = 0f, fAdvance = 0f;
        // Амплитуды объявлены ЗДЕСЬ, а не внутри блока: они нужны и в формуле
        // фитнеса (стадия «марш на месте»).
        float kneeAmp = 0f, hipAmp = 0f, footAmp = 0f;
        // Амплитуда КАЖДОГО колена отдельно — для симметрии.
        // ЗАМЕР: левое 11.5°, правое 1.5° — работала одна нога.
        float kneeL = 0f, kneeR = 0f;
        if (gaitEnabled && walkN > 0)
        {
            float avgHead = headTiltSum / walkN;     // градусы
            float avgPelvis = pelvisTiltSum / walkN;
            float steps = stepSum / walkN;           // путь стоп за шаг физики

            fWalkHead = Mathf.Clamp01(1f - avgHead / 30f);      // до 8° хорошо
            fWalkPelvis = Mathf.Clamp01(1f - avgPelvis / 35f);  // до 10° хорошо

            // ШАГИ — ЧЕРЕЗ АМПЛИТУДУ СУСТАВОВ, А НЕ ПУТЬ СТОПЫ.
            //
            // ЗАМЕР (leg_motion): путь стопы от дрожания (1 см/с) давал
            // fSteps 0.67, хотя колено двигалось на 1.1° — она СТОЯЛА.
            // Теперь требуем настоящий размах: колено 40°, бедро 20°,
            // стопа 15°. Дрожание в 1-2° даст почти ноль.
            int kneeN = 0, hipN = 0, footN = 0;
            for (int ai = 0; ai < MotorJoints.Length; ai++)
            {
                float a = ampMax[ai] - ampMin[ai];
                if (a < 0f) a = 0f;
                string jn = MotorJoints[ai];
                if (jn.Contains("Knee")) { kneeAmp += a; kneeN++; }
                else if (jn.EndsWith("leg")) { hipAmp += a; hipN++; }
                else if (jn.Contains("Foot")) { footAmp += a; footN++; }
            }
            if (kneeN > 0) kneeAmp /= kneeN;
            if (hipN > 0) hipAmp /= hipN;
            if (footN > 0) footAmp /= footN;

            // Амплитуда каждого колена отдельно — для симметрии.
            for (int ai = 0; ai < MotorJoints.Length; ai++)
            {
                float a = Mathf.Max(0f, ampMax[ai] - ampMin[ai]);
                if (MotorJoints[ai] == "Left Knee") kneeL = a;
                if (MotorJoints[ai] == "Right Knee") kneeR = a;
            }

            float fKnee = Mathf.Clamp01(kneeAmp / 40f);
            float fHip = Mathf.Clamp01(hipAmp / 20f);
            float fFootAmp = Mathf.Clamp01(footAmp / 15f);
            fSteps = Mathf.Min(fKnee, Mathf.Min(fHip, fFootAmp));

            // ПОПЕРЕМЕННОСТЬ: в противофазе произведение знаковых углов
            // коленей отрицательное. Берём нормированную величину.
            if (altN > 0)
            {
                float avgAlt = altSum / altN;               // отрицательное = хорошо
                fAltern = Mathf.Clamp01(-avgAlt / 300f);    // 17°x17° = 289 -> 1.0
            }

            // ПРОДВИЖЕНИЕ: «куда идти». Без него она марширует на месте.
            // 50 см за эпизод = уверенная ходьба.
            if (walkStartSet && rig != null)
            {
                float adv = Vector3.Dot(rig.pelvis.position - walkStart, Vector3.forward);
                fAdvance = Mathf.Clamp01(adv / 0.50f);
            }
        }

        // ВЕРТИКАЛЬНОСТЬ ГОЛОВЫ: вектор шея->голова против вертикали.
        // В позе покоя 12.7° — скелет так собран. Требуем МЕНЬШЕ.
        float fHeadUp = 0f;
        {
            var hdT = FindMotorJoint(root, "Head");
            var nkT = FindMotorJoint(root, "Neck");
            if (hdT != null && nkT != null)
            {
                Vector3 hv = hdT.position - nkT.position;
                if (hv.sqrMagnitude > 1e-6f)
                {
                    float headDeg = Vector3.Angle(hv, Vector3.up);
                    // 0° = идеально, 10° = хорошо, 30° = висит
                    fHeadUp = Mathf.Clamp01(1f - (headDeg - 8f) / 22f);
                }
            }
        }

        float fit;
        if (balanceEnabled)
        {
            // УСТОЙЧИВОСТЬ — ПРОВЕРЯЕТСЯ ПЕРВОЙ, до ветки толчков.
            //
            // ЗАМЕР: при проверке после pushThisTrial обучение уходило в
            // ветку толчков (там есть fStill — награда за неподвижность),
            // и кукла снова училась имитировать статую. Заказчик: «словно
            // ей платят за то, что она имитирует статую».
            //
            // Здесь движение НЕ штрафуется вообще: ни fStill, ни fEconomy,
            // ни штраф за активность. Награда только за то, что осталась
            // на ногах и вертикально. Шаг в сторону падения поощряется
            // самим фактом, что кукла не упала.
            // УСТОЙЧИВОСТЬ: главное — сколько ПРОДЕРЖАЛАСЬ на ногах.
            // fUpright и fHeight считаются по среднему и не видят падения:
            // при «время 1.9с» они давали 0.956. Поэтому fTime весит больше
            // всего, а вертикальность и высота — только как добавка.
            // ГОЛОВА В ФИТНЕСЕ — заказчик: «шея всё-таки расслаблена,
            // голова висит так же, как висел торс».
            //
            // ЗАМЕР (head_rest): в позе покоя голова уже наклонена 12.7° от
            // вертикали (так собран скелет). При стойке — 11-21°. То есть
            // голова ДЕРЖИТСЯ, но её никто не просил выпрямляться.
            //
            // Теперь фитнес требует голову ВЕРТИКАЛЬНО, а не «как в покое»:
            // за каждые 10° наклона теряется вес. Сеть сама найдёт, как
            // напрячь шею, чтобы голова смотрела прямо.
            fit = 0.60f * fTime + 0.15f * fUpright + 0.10f * fHeight
                + 0.15f * fHeadUp;
        }
        else if (pushThisTrial)
        {
            fit = 0.25f * fUpright + 0.10f * fNoTiltRate + 0.20f * fRecover
                + 0.15f * fTime + 0.10f * fHeight + 0.08f * fComExp
                + 0.06f * fStill + 0.06f * fPattern;
        }
        else if (gaitEnabled)
        {
            // ХОДЬБА: СЛЕДОВАНИЕ ЭТАЛОНУ — УСЛОВИЕ ДОПУСКА, а не слагаемое.
            //
            // ЗАМЕР: при сумме (0.45*эталон + 0.35*время + 0.20*верт) сеть
            // 30 поколений простояла ровно и получила 0.55 «бесплатно».
            // Чтобы поднять эталон, надо рискнуть стойкой — невыгодно.
            // Эталон застрял на 0.21 и не рос.
            //
            // Теперь как с переносом веса и устойчивостью: сначала ДОКАЖИ,
            // что воспроизводишь походку (эталон >= 0.5), только потом
            // получаешь очки за время. Стоять статуей больше невыгодно.
            // ЗАМЕР: чистый эталон без условия дал рост 0.24 -> 0.29,
            // но время 0.6-1.2 с и высота 17-25% — она ПАДАЛА, повторяя
            // эталон лёжа. Тот же reward hacking, что был с переносом веса.
            //
            // Теперь КОНЪЮНКЦИЯ: нужен И эталон, И стойка. Упала — ноль,
            // даже если идеально попала в траекторию.
            // ПРОИЗВЕДЕНИЕ, А НЕ СУММА.
            //
            // ЗАМЕР: при сумме сеть нашла локальный минимум:
            //   0.60*0.21 + 0.25*1.0 + 0.15*0.98 = 0.52
            // Стояние даёт 0.52 «бесплатно», а чтобы поднять эталон до 0.6,
            // надо рискнуть стойкой и получить меньше. Невыгодно.
            //
            // ЗАМЕР (walk_vs_stand): эталон требует колено в среднем 35° и до
            // 85°, а требование прямой стойки (minHeight > 0.85*h0) держит
            // колени почти разогнутыми. Это ПРОТИВОРЕЧИЕ: сеть делает
            // компромисс и упирается в эталон 0.48.
            //
            // Ходьба — не стойка. Человек при ходьбе не держит высоту таза
            // 99%: он приседает на опорной ноге. Поэтому для ходьбы условие
            // «не упасть» мягче: таз не ниже 70% высоты. Сгибать колени
            // теперь можно, а проваливаться на пол — нет.
            //
            // ХОДЬБА = ГОЛОВА И ТАЗ ВЕРТИКАЛЬНО + РАБОТА НОГ + ПРОДВИЖЕНИЕ.
            //
            // ЗАМЕР (leg_motion): при прежней формуле она СТОЯЛА — колено
            // 1.1°, бедро 2.5° — но получала 0.54, потому что fGait
            // «попадал» в эталон (эталон в среднем около нуля), а fSteps
            // считал дрожание. Дрожание выгоднее шага: шаг ломает равновесие.
            //
            // ТЕПЕРЬ:
            //   fSteps — АМПЛИТУДА суставов (порог 40° колено, 20° бедро,
            //            15° стопа). Дрожание в 1-2° даёт почти ноль.
            //   fAltern — ПОПЕРЕМЕННОСТЬ: левая и правая нога должны быть
            //             в противофазе. Стоять обеими или двигать синхронно
            //             не даёт очков — это главный признак ходьбы.
            //   fAdvance — ПРОДВИЖЕНИЕ вперёд: «куда идти». Без него она
            //             марширует на месте.
            // СУММА ДВИЖЕНИЙ, А НЕ ПРОИЗВЕДЕНИЕ.
            //
            // ЗАМЕР: при произведении всех шести множителей фитнес был
            // ровно 0.000: попер 0.00, вперёд 0.00. Произведение с нулём
            // убивает ГРАДИЕНТ — мутация, которая чуть шевельнула ногой,
            // получает те же 0, и эволюция не начинает исследовать.
            //
            // Теперь движения СКЛАДЫВАЮТСЯ: даже малая амплитуда даёт очки,
            // и есть куда расти. Вертикальность головы и таза остаются
            // МНОЖИТЕЛЯМИ — упасть по-прежнему невыгодно.
            // POSE REWARD — ГЛАВНЫЙ СИГНАЛ «КАК ИДТИ».
            //
            // ЗАМЕР: при сумме движений она ДВИГАЕТ ногами (колено 50.7°),
            // но МАРШИРУЕТ НА МЕСТЕ (вперёд 0.00) и падает до 17%.
            // Причина: награда была за «двигай ногами вообще», а не за
            // «двигай как в анимации». Отсюда марш вместо шага.
            //
            // Теперь как в DeepMimic: главное — совпадение с эталоном
            // в текущей фазе (вес 0.50). Стоять ровно невыгодно, потому что
            // эталон требует колено 35° и вынос стопы вперёд.
            // ЭТАЛОН — УСЛОВИЕ ДОПУСКА, А НЕ СЛАГАЕМОЕ.
            //
            // ЗАМЕР: при сумме сеть снова нашла локальный минимум:
            //   0.50*0.75 + 0.10*0.90 + 0.05*0.80 = 0.51
            // Стоять ровно даёт 0.51 «бесплатно», а чтобы поднять эталон,
            // надо рискнуть стойкой. Невыгодно — и она стоит 20 поколений.
            //
            // Теперь как с переносом веса и устойчивостью: сначала ДОКАЖИ,
            // что двигаешься по эталону (эталон >= 0.80 И есть продвижение),
            // только потом получаешь очки. Стоять статуей = ноль.
            // ЖЁСТКИЙ ПОРОГ УБИВАЕТ ГРАДИЕНТ — убран, вместо него RSI.
            //
            // ЗАМЕР: с условием (эталон >= 0.80 И вперёд >= 0.10) фитнес был
            // ровно 0.000 десять поколений подряд. Мутация, которая чуть
            // шевельнула ногой, всё равно не дотягивает до порога, получает 0,
            // и эволюции не за что зацепиться.
            //
            // Теперь сумма с мягкими весами + RSI (старт в случайной фазе
            // шага, см. выше). Продвижение вперёд получает наибольший вес
            // 0.30, чтобы марш на месте не был выгоден.
            // СТАДИЯ A: МАРШ НА МЕСТЕ — то, что просил заказчик.
            //
            // «Главное тут начать, чтобы она хотя бы начала двигать ногами
            //  и переносить на них вес. Потом уже увеличивать точность.»
            //
            // ЗАМЕР: при смешанной формуле (эталон + продвижение + марш сразу)
            // она не делает НИ ОДНОГО: попер 0.00, вперёд 0.00, но получает
            // 0.41 за стойку. Слишком много требований одновременно.
            //
            // Теперь только два требования: ДВИГАЙ НОГАМИ и НЕ ПАДАЙ.
            // Продвижение и эталон временно не требуются — они вернутся
            // на стадии B и C, когда марш уже будет получаться.
            bool notFallen = minHeight > h0 * 0.82f;

            // Мягкие пороги для старта: колено 25°, бедро 12°, стопа 8°.
            // Человеческая ходьба даёт 50°, но для ПЕРВОГО шага хватит
            // и половины — главное, чтобы она перестала быть статуей.
            float fMarch = Mathf.Min(
                Mathf.Clamp01(kneeAmp / 25f),
                Mathf.Min(Mathf.Clamp01(hipAmp / 12f),
                          Mathf.Clamp01(footAmp / 8f)));

            // СИММЕТРИЯ: ОБЕ НОГИ ДОЛЖНЫ РАБОТАТЬ.
            //
            // ЗАМЕР (leg_motion): левое колено 11.5°, правое 1.5° —
            // асимметрия в 7.7 раза. Она работает ОДНОЙ ногой, вторая стоит.
            // Попеременности при этом быть не может: чтобы ноги шли
            // в противофазе, обе должны двигаться.
            //
            // Симметрия = min(левая, правая) / max(левая, правая).
            // Работает одна нога — ноль. Работают обе одинаково — единица.
            float fSymLegs = 0f;
            if (kneeL > 0.5f || kneeR > 0.5f)
                fSymLegs = Mathf.Min(kneeL, kneeR) / Mathf.Max(kneeL, kneeR);

            // СУММА, а не произведение: стоя попеременность равна нулю,
            // и произведение обнулило бы градиент целиком.
            fit = notFallen
                ? (0.45f * fMarch + 0.25f * fAltern + 0.20f * fSymLegs
                   + 0.10f * fWalkHead)
                : 0f;
        }
        else if (squatEnabled)
        {
            // ПРИСЕД: приседание, возврат и равновесие одновременно.
            fit = 0.55f * fSquat + 0.25f * fUpright + 0.20f * fTime;
        }
        else if (shiftEnabled)
        {
            // ЖЁСТКОЕ УСЛОВИЕ: УПАЛА — НОЛЬ ОЧКОВ.
            //
            // ЗАМЕР: при сумме слагаемых эволюция всегда торговала стойкой
            // за перенос. Вес переноса 0.25 → отклик 0.00 (стояла ровно и
            // игнорировала команду). Вес 0.60 → падала за 1.5 с, потому что
            // 0.60·отклик перевешивало потерю стойки.
            //
            // Сумма не работает в принципе: два навыка конкурируют за один
            // балл. Делаем стойку УСЛОВИЕМ ДОПУСКА, а не слагаемым.
            // ЖЁСТКИЙ ЗАПРЕТ ПАДЕНИЯ: не ниже 95% высоты.
            //
            // ЗАМЕР: при допуске 0.75 сеть научилась переносить вес на 83%,
            // НО падала на 6-й секунде. Тест подтвердил: при амплитуде 0.5
            // высота таза 17%, «не упала: НЕТ». Награда засчитывала перенос,
            // полученный падением.
            //
            // Теперь перенос без сохранения стойки не даёт НИЧЕГО: сеть
            // обязана искать способ двигать таз вбок, оставаясь на ногах.
            bool stood = minHeight > h0 * 0.95f;
            fit = stood ? (0.70f * fShift + 0.30f * fUpright) : 0f;
        }
        else
        {
            // ГЛАВНОЕ — XCoM (куда летит ЦМ) и ВЕРТИКАЛЬНОСТЬ корпуса.
            // Замер: старая формула давала 0.99 при наклоне 10° и растущем
            // завале — «замереть в завале» было оптимальной стратегией.
            // ФИКС 1: fNoTiltRate УБРАН.
            //
            // tiltRateSum объявлен (L786), но НИКОГДА не накапливается —
            // в файле только объявление и деление. Значит avgTiltRate = 0
            // всегда, fNoTiltRate = exp(0) = 1.00 ВСЕГДА. Это были мёртвые
            // 10% фитнеса: сеть получала их бесплатно, бороться за них
            // нельзя. Производная наклона к тому же дублирует fUprightSide,
            // но хуже — без привязки к абсолютному углу.
            //
            // Вес 0.10 передан fUprightSide: 0.22 -> 0.32.
            // НОВЫЙ БАЛАНС ВЕСОВ (сумма 0.99).
            //
            // fUprightSide УБРАН: он давал голове награду за «ровно в
            // пространстве» и провоцировал зигзаг — сеть держала голову,
            // а шею выгибала до 78°.
            //
            // fPostureSide — ГЛАВНАЯ (0.40, делитель 30): сумма углов
            // звеньев торса. Именно она держит шею прямой.
            //
            // Голова получает только 0.10 * fHead * fPostureSide:
            // если шея кривая, награда за голову обнуляется.
            // ГОЛОВА ПОЛУЧАЕТ СВОЙ ВЕС, а не только gate.
            //
            // ЗАМЕР (head_tilt): голова завалена 18° при прямых звеньях
            // (спина 0.7°, грудь 5.6°). Прежняя награда её не видела,
            // ГОЛОВА ПОЛУЧАЕТ ВЕС 0.25 — СТОЛЬКО ЖЕ, СКОЛЬКО ЗВЕНЬЯ.
            //
            // ЗАМЕР: при весе 0.10+gate голова давала 5.8% фитнеса,
            // сеть жала шею на 0.09 (234 Н из 2500) и держала голову
            // заваленной на 23°. Лимит тут не при чём (он 40°).
            // ГОЛОВА — ГЛАВНАЯ НАГРАДА (0.40).
            //
            // ЗАМЕР (zigzag_diag): сеть просит шею 28°, жмёт активацию 0.09
            // (234 Н из 2500) и держит голову заваленной на 23°.
            // Лимит 40° — не мешает. Ось верная. Значит выбор политики:
            // при весе 0.35 голова давала 12% фитнеса, и дешевле было
            // брать очки на ЦМ и плечах.
            //
            // ОСАНКА — ОДНА МЕТРИКА, ОБМЕН НЕВОЗМОЖЕН.
            //
            // Шесть попыток с суммой/произведением дали обмен.
            // fPose — евклидово расстояние до идеала: любое
            fit = 0.12f * fXcom
                + 0.04f * fUprightFwd
                + 0.82f * fPose
                + 0.01f * fPosture
                + 0.01f * fTime + 0.00f * fHeight + 0.00f * fStill
                + 0.00f * fComExp;
            //
            // ЗАМЕР: fPostureSide меряет ОТКЛОНЕНИЕ груди (0.25 см — хорошо),
            // но знаки звеньев чередуются: +3.2 / -8.7 / +12.8 -> penalty 4.
            // Отклонение этого не ловит: грудь почти на линии, а торс сломан.
            // Штрафуем знаки НАПРЯМУЮ: -0.05 за каждую смену знака.
            fit -= 0.05f * avgZigzag;
        }

        // записать для отладки
        lastFitnessDetail = gaitEnabled
            ? $"ХОДЬБА шаги {fSteps:F2} попер {fAltern:F2} вперёд {fAdvance:F2} " +
              $"голова {fWalkHead:F2} таз {fWalkPelvis:F2} эталон {fGait:F2} " +
              $"выс {100f * minHeight / h0:F0}%"
            : balanceEnabled
            ? $"УСТОЙЧ. время {uprightTime:F1}с верт {fUpright:F2} выс {fHeight:F2} " +
              $"высота_мин {100f * minHeight / h0:F0}% наклон {avgTiltAbs:F1}° шаров {ballsThrown}"
            : pushThisTrial
            ? $"толчок {pushForce:F0}Н время {uprightTime:F1}с восст {fRecover:F2} " +
              $"ЦМпосле {comAfterPush * 100:F0}см высота_после {100f * heightAfterPush / h0:F0}%"
            : $"ЦМexp {fComExp:F2} (ср {avgCom * 100:F1}см) время {uprightTime:F1}с " +
              $"голен {actAnkle:F2} колено {actKnee:F2} бедро {actHip:F2} корпус {actTorso:F2} " +
              $"XCoM {fXcom:F2} ({avgXcom * 100:F1}см) вертFwd {fUprightFwd:F2} ({avgTiltFwd:F1}°) " +
              $"вертSide {fUprightSide:F2} (гол {avgHeadTiltSide:F1}° сдвиг {avgHeadSideOff:F1}см) " +
              $"звенья {avgPostureSide:F1}° зигзаг {avgZigzag:F1} fPost {fPostureSide:F2} голова {avgHeadUpSide:F1}° fHead {fHead:F2} плечи {avgShoulderSkew:F1}см fSym {fShoulderSym:F2} " +
              $"тишина {fStill:F2} перенос {fShift:F2}";

        return fit;
    }

    /// <summary>
    /// Средняя активация по группам мышц за прогон.
    /// Нужна для штрафа за равномерность: у человека голеностоп ведёт,
    /// колени и корпус почти молчат.
    /// </summary>
    static void ComputeGroupActivation(Dictionary<string, float> actSum,
                                       Dictionary<string, int> actCount,
                                       out float ankle, out float knee,
                                       out float hip, out float torso)
    {
        ankle = knee = hip = torso = 0f;
        if (actSum == null) return;

        float Get(string g)
        {
            if (!actSum.TryGetValue(g, out float s)) return 0f;
            if (!actCount.TryGetValue(g, out int n) || n <= 0) return 0f;
            return s / n;
        }

        ankle = Get("ankle");
        knee = Get("knee");
        hip = Get("hip");
        torso = Get("torso");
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
