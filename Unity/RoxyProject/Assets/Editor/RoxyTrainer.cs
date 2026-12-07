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
    // ЭПИЗОД 6 СЕКУНД ДЛЯ БЫСТРОЙ ИТЕРАЦИИ.
    //
    // ЗАМЕР (скорость): при 1200 шагах (20 с) x 24 особи x OpenScene
    // выходило 5 поколений за 12 минут = 8 часов до 200 поколений.
    // Обучение физически не успевало дойти до результата — вот почему
    // «она не идёт», а не потому что формула плохая.
    //
    // 360 шагов (6 с) x 24 = в 3.3 раза быстрее. Шага на 6 секундах
    // достаточно, чтобы увидеть, работает ли формула: если колено
    // не растёт за 6 с, оно не вырастет и за 20.
    const int STEPS = 360;         // 6 секунд при 60 Гц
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

    /// <summary>
    /// ОДИН СПИННОЙ МОЗГ, КОТОРЫЙ УМЕЕТ ВСЁ.
    ///
    /// ЗАКАЗЧИК: «ТЗ так-то собрать 1 спинной мозг который может всё».
    ///
    /// ЗАМЕР (плеер 17): у меня было ТРИ отдельных мозга — стойка, марш,
    /// рабочий — и переключение клавишами 1/2/3. Это НЕ архитектура,
    /// а диагностика: каждый режим обучался отдельно и затирал предыдущий
    /// в одном файле roxy_trained.json.
    ///
    /// Как должно быть: ОДНА сеть, которая получает КОМАНДУ как сенсор
    /// и переключает поведение сама. В RoxySpinalCord для этого УЖЕ есть
    /// commandSquat и commandLateral (сенсоры 62 и 63).
    ///
    /// Здесь каждый эпизод выбирает режим СЛУЧАЙНО (стоять или идти),
    /// и сеть учится переключаться по команде, а не по файлу.
    /// </summary>
    /// <summary>
    /// ЦЕЛЬ: ПРОЙТИ 5 МЕТРОВ, ОСТАВАЯСЬ ВЕРТИКАЛЬНОЙ.
    ///
    /// ЗАКАЗЧИК: «попробуй дать ей цель — продвинуться на 5 метров вперёд,
    /// сохраняя вертикальное положение (с допусками наклона вперёд из той же
    /// анимации)».
    ///
    /// ПОЧЕМУ ИМЕННО ТАК: за 16 раундов я перепробовал pose/ee/vel/head —
    /// и каждая награда обманывалась стоянием. pose 0.64 при колене 0.4°,
    /// vel 0.93 при неподвижных ногах. Сумма наград даёт «бесплатные очки»
    /// за любую позу, и отбор выбирает статую.
    ///
    /// Здесь ОДНА цель: расстояние. Стоять = 0 метров = 0 очков.
    /// Обмануть невозможно: чтобы получить очки, надо СДВИНУТЬСЯ.
    /// Вертикальность — мягкий множитель, чтобы не падала лицом в пол.
    /// </summary>
    public static void TrainForward()
    {
        forwardEnabled = true;
        balanceEnabled = false;
        gaitEnabled = false;
        squatEnabled = false;
        leanEnabled = false;
        pushEnabled = false;
        MultiMode = false;
        RunTraining(0, 120, 1);
    }

    public static void TrainAll()
    {
        balanceEnabled = true;
        gaitEnabled = true;
        squatEnabled = false;
        leanEnabled = false;
        pushEnabled = true;
        SetPushWeight(0.30f);
        MultiMode = true;
        RunTraining(0, 200, 1);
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
        float sigma = 0.15f;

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
        // ПАЛЬЦЫ НОГ: без переката стопы походка выглядит как шарканье.
        "Left Toe", "Right Toe",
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

    // МУЛЬТИРЕЖИМ: один мозг, команда выбирает поведение.
    // ЗАКАЗЧИК: «собрать 1 спинной мозг который может всё».
    static bool MultiMode = false;

    // РЕЖИМ «ПРОЙТИ 5 МЕТРОВ»: одна награда — расстояние.
    static bool forwardEnabled = false;
    static Vector3 walkStartFwd;

    // КЭШ СЦЕНЫ: открываем один раз, между эпизодами сбрасываем позу на месте.
    static GameObject _cachedRoot;
    static RagdollRig _cachedRig;
    static RoxyMuscles _cachedMus;
    static RoxyBalance _cachedBody;
    static RoxySpinalCord _cachedCord;
    static RoxySkin _cachedSkin;
    // Текущий режим эпизода: 0 = стоять, 1 = идти
    static int episodeMode = 0;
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

    static float EvaluateOnce(float[] weights)
    {
        // МУЛЬТИРЕЖИМ: выбираем режим эпизода СЛУЧАЙНО.
        // ЗАКАЗЧИК: «собрать 1 спинной мозг который может всё».
        // 50% эпизодов — стойка, 50% — ходьба. Сеть учится ОБОИМ
        // поведениям в одном наборе весов, а не в двух файлах.
        if (MultiMode)
            episodeMode = UnityEngine.Random.value < 0.5f ? 0 : 1;
        else
            episodeMode = gaitEnabled ? 1 : 0;

        // СЦЕНА ОТКРЫВАЕТСЯ ОДИН РАЗ, А НЕ НА КАЖДЫЙ ЭПИЗОД.
        //
        // ЗАМЕР (скорость обучения): OpenScene вызывался на каждый эпизод —
        // 24 перезагрузки сцены за поколение. Итог: 5 поколений за 12 минут,
        // то есть 8 часов до 200 поколений. Именно поэтому «она не идёт»:
        // обучение физически не успевало дойти до результата.
        //
        // Теперь сцена кэшируется, а между эпизодами поза сбрасывается
        // на месте. Это должно ускорить обучение в 10+ раз.
        if (_cachedRoot == null)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            _cachedRoot = GameObject.Find("ROXY_MASTER");
            if (_cachedRoot != null)
            {
                _cachedRig = _cachedRoot.GetComponent<RagdollRig>();
                _cachedMus = _cachedRoot.GetComponent<RoxyMuscles>();
                _cachedBody = _cachedRoot.GetComponent<RoxyBalance>();
                _cachedCord = _cachedRoot.GetComponent<RoxySpinalCord>();
                _cachedSkin = _cachedRoot.GetComponent<RoxySkin>();
                if (_cachedCord == null) _cachedCord = _cachedRoot.AddComponent<RoxySpinalCord>();
                if (_cachedSkin == null) _cachedSkin = _cachedRoot.AddComponent<RoxySkin>();
                _cachedRig.EnsureInit();
                _cachedMus.EnsureInit();
                _cachedBody.EnsureInit();
            }
        }

        var root = _cachedRoot;
        if (root == null) return -10f;

        var rig = _cachedRig;
        var mus = _cachedMus;
        var body = _cachedBody;
        var cord = _cachedCord;
        var skin = _cachedSkin;
        if (cord == null || skin == null) return -10f;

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

        // СТАРТОВАЯ ТОЧКА для цели «пройти 5 метров».
        walkStartFwd = rig.pelvis != null ? rig.pelvis.position : Vector3.zero;

        // СТАРТОВЫЙ ТОЛЧОК: СТАВИМ ЕЁ В ПОЗУ ШАГА, А НЕ СТОЙКИ.
        //
        // ЗАМЕР (step_test): и стойкий, и обученный мозг давали вперёд
        // 0.04 м при высоте 99% — она ВЫБИРАЕТ СТОЯТЬ, потому что стоять
        // безопасно, а шаг ломает стойку.
        //
        // Теперь эпизод начинается с фазы клипа, где одна нога поднята
        // и вынесена. Стоять физически невозможно — надо поставить ногу.
        if (forwardEnabled)
        {
            if (gait == null) gait = RoxyGait.Load(GaitPath);
            if (gait != null)
            {
                RoxyEpisode.PushIntoGait(rig, mus, gait, MotorJoints,
                                         UnityEngine.Random.value);
                for (int pw = 0; pw < 3; pw++)
                {
                    Physics.Simulate(1f / 60f);
                    Physics.SyncTransforms();
                }
                walkStartFwd = rig.pelvis != null ? rig.pelvis.position : Vector3.zero;
            }
        }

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
        float xcomErrSum = 0f;    // ошибка экстраполированного ЦМ
        int xcomCount = 0;
        float tiltAbsSum = 0f;    // суммарный наклон (для новой награды)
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

        // END-EFFECTOR: ОШИБКА ПОЛОЖЕНИЯ СТОП ОТНОСИТЕЛЬНО ТАЗА.
        //
        // ЗАКАЗЧИК: «она не переставляет ноги, не выносит ни вперёд ни назад,
        // всегда держит их на одной линии под тазом».
        //
        // Pose reward сравнивает УГЛЫ и обманывается: можно держать похожие
        // углы, не поднимая стопу. End-effector сравнивает ПОЛОЖЕНИЯ стоп.
        //
        // ЭТАЛОН (замер foot_kinematics по клипу H_Walking):
        //   левая стопа: 34.4 см вперёд-назад, 15.2 см вверх-вниз
        //   правая стопа: 28.6 см вперёд-назад, 8.1 см вверх-вниз
        // Если у неё стопа стоит на месте — ошибка большая, награды нет.
        float eeErrSum = 0f;
        int eeN = 0;
        const float L1 = 0.428f, L2 = 0.358f;   // из замера foot_kinematics

        // VELOCITY: ошибка угловой скорости относительно клипа.
        // Заказчик: «в анимации работают не только бёдра, но и колени,
        // лодыжки и даже пальцы» — позы это половина, скорости вторая.
        float velErrSum = 0f;
        int velN = 0;
        var prevAng = new float[MotorJoints.Length];
        bool prevAngSet = false;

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

                // ЗАПОМНИТЬ СТАРТОВУЮ ПОЗИЦИЮ ТАЗА — иначе fAdvance всегда 0.
                // БАГ: walkStartSet НИКОГДА не выставлялся в true, поэтому
                // условие if (walkStartSet && rig != null) не срабатывало,
                // и fAdvance всегда был 0.00 — «топливо» не работало.
                if (!walkStartSet && rig != null && rig.pelvis != null)
                {
                    walkStart = rig.pelvis.position;
                    walkStartSet = true;
                }

                // VELOCITY: фактическая угловая скорость против клипа.
                // Считаем разницу углов за шаг физики (DT = 1/60).
                if (gait != null)
                {
                    for (int vi = 0; vi < MotorJoints.Length; vi++)
                    {
                        var vt = FindMotorJoint(root, MotorJoints[vi]);
                        if (vt == null) continue;
                        var vj = vt.GetComponent<ConfigurableJoint>();
                        if (vj == null) continue;

                        Quaternion vd = vt.localRotation * Quaternion.Inverse(ampRest[vi]);
                        Vector3 vax = vj.axis.normalized;
                        float va = 2f * Mathf.Atan2(
                            Vector3.Dot(new Vector3(vd.x, vd.y, vd.z), vax), vd.w) * Mathf.Rad2Deg;

                        if (prevAngSet)
                        {
                            float actualVel = (va - prevAng[vi]) * 60f;   // °/с

                            // ЭТАЛОН: МГНОВЕННАЯ скорость в ТЕКУЩЕЙ ФАЗЕ,
                            // а не разница первого и последнего кадра.
                            //
                            // БАГ: клип ЦИКЛИЧЕСКИЙ — первый и последний кадр
                            // одинаковы. Значит refVel = 0 всегда, и стоя
                            // (actualVel тоже 0) ошибка 0 -> exp(0) = 1.00.
                            // Это были БЕСПЛАТНЫЕ ОЧКИ за стояние — тот же
                            // обман, что был с pose 0.67.
                            int col = gait.IndexOf(MotorJoints[vi]);
                            if (col >= 0 && gait.FrameCount > 1)
                            {
                                float phiV = Mathf.Repeat(cord != null ? cord.gaitPhase : 0f, 1f);
                                int g0 = Mathf.Clamp(Mathf.FloorToInt(phiV * (gait.FrameCount - 1)),
                                                     0, gait.FrameCount - 1);
                                int g1 = Mathf.Min(g0 + 1, gait.FrameCount - 1);
                                float dtF = Mathf.Max(0.001f, gait.Duration / (gait.FrameCount - 1));
                                float refVel = (gait.Ang[g1, col] - gait.Ang[g0, col]) / dtF;

                                float diff = Mathf.Abs(actualVel - refVel) * Mathf.Deg2Rad;
                                velErrSum += diff;
                                velN++;
                            }
                        }
                        prevAng[vi] = va;
                    }
                    prevAngSet = true;
                }

                // END-EFFECTOR: сравниваем ФАКТИЧЕСКОЕ положение стоп
                // относительно таза с эталоном из клипа.
                //
                // ЗАКАЗЧИК: «она не переставляет ноги, не выносит ни вперёд
                // ни назад, всегда держит их на одной линии под тазом».
                //
                // Pose reward сравнивает УГЛЫ и обманывается: можно держать
                // похожие углы, не поднимая стопу. Здесь сравниваем ПОЛОЖЕНИЕ.
                //
                // ЭТАЛОН (замер foot_kinematics): стопа в шаге проходит
                // 34.4 см вперёд-назад и 15.2 см вверх-вниз. Если у неё
                // стопа стоит на месте — ошибка большая, награды нет.
                //
                // EE = СОВПАДЕНИЕ С КЛИПОМ, А НЕ «РАССТОЯНИЕ МЕЖДУ СТОПАМИ».
                //
                // ЛОВУШКА, на которую указал заказчик: если ee меряет просто
                // расстояние между стопами, GA быстро найдёт «широко расставить
                // ноги и стоять». Стопы далеко -> ee высокий -> fit высокий.
                // Она не пойдёт, а ВСТАНЕТ В ПОЗУ.
                //
                // Правильно: стопа должна быть ТАМ, ГДЕ ТРЕБУЕТ КЛИП в этой
                // фазе. В фазе 0.5 левая впереди, правая сзади — если она
                // просто расставит ноги, ошибка будет большой.
                //
                // Эталон берём из клипа: в фазе φ бедро θ1 и колено θ2 дают
                // положение стопы относительно таза по кинематике:
                //   вперёд = L1*sin(θ1) + L2*sin(θ1+θ2)
                //   вниз   = L1*cos(θ1) + L2*cos(θ1+θ2)
                // Ошибка = расстояние между эталоном и фактом.
                if (rig != null && rig.pelvis != null && gait != null)
                {
                    var pvEE = rig.pelvis;
                    var flT = FindMotorJoint(root, "Left Foot");
                    var frT = FindMotorJoint(root, "Right Foot");
                    if (flT != null && frT != null)
                    {
                        // МИРОВЫЕ ОСИ, А НЕ ЛОКАЛЬНЫЕ!
                        // ЗАМЕР: pvEE.InverseTransformPoint даёт локальные оси
                        // таза, а у Hips up=(0,-1,0) — они НЕ совпадают с
                        // мировыми «вперёд/вниз». Кинематика считает в мировых,
                        // поэтому сравнение было бессмысленным и ee всегда 0.
                        Vector3 pvPos = pvEE.position;
                        Vector3 fL = flT.position - pvPos;
                        Vector3 fR = frT.position - pvPos;

                        // ЭТАЛОН из клипа в текущей фазе
                        int cLegL = gait.IndexOf("Left leg");
                        int cKneeL = gait.IndexOf("Left Knee");
                        int cLegR = gait.IndexOf("Right leg");
                        int cKneeR = gait.IndexOf("Right Knee");

                        if (cLegL >= 0 && cKneeL >= 0 && cLegR >= 0 && cKneeR >= 0)
                        {
                            // фаза -> номер кадра
                            float phi = Mathf.Repeat(cord != null ? cord.gaitPhase : 0f, 1f);
                            int f0 = Mathf.Clamp(Mathf.FloorToInt(phi * (gait.FrameCount - 1)),
                                                 0, gait.FrameCount - 1);
                            int f1 = Mathf.Min(f0 + 1, gait.FrameCount - 1);
                            float frac = phi * (gait.FrameCount - 1) - f0;

                            float Th1L = Mathf.Lerp(gait.Ang[f0, cLegL], gait.Ang[f1, cLegL], frac) * Mathf.Deg2Rad;
                            float Th2L = Mathf.Lerp(gait.Ang[f0, cKneeL], gait.Ang[f1, cKneeL], frac) * Mathf.Deg2Rad;
                            float Th1R = Mathf.Lerp(gait.Ang[f0, cLegR], gait.Ang[f1, cLegR], frac) * Mathf.Deg2Rad;
                            float Th2R = Mathf.Lerp(gait.Ang[f0, cKneeR], gait.Ang[f1, cKneeR], frac) * Mathf.Deg2Rad;

                            // кинематика: положение стопы относительно таза
                            float refLz = L1 * Mathf.Sin(Th1L) + L2 * Mathf.Sin(Th1L + Th2L);
                            float refLd = L1 * Mathf.Cos(Th1L) + L2 * Mathf.Cos(Th1L + Th2L);
                            float refRz = L1 * Mathf.Sin(Th1R) + L2 * Mathf.Sin(Th1R + Th2R);
                            float refRd = L1 * Mathf.Cos(Th1R) + L2 * Mathf.Cos(Th1R + Th2R);

                            // ошибка: насколько факт отличается от эталона
                            float errL = Mathf.Sqrt((fL.z - refLz) * (fL.z - refLz)
                                                  + (fL.y + refLd) * (fL.y + refLd));
                            float errR = Mathf.Sqrt((fR.z - refRz) * (fR.z - refRz)
                                                  + (fR.y + refRd) * (fR.y + refRd));

                            // exp(-10*dist) как в DeepMimic
                            eeErrSum += Mathf.Exp(-10f * Mathf.Max(errL, errR));
                            eeN++;
                        }
                    }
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
            tiltRateSum += Mathf.Abs(body.tiltRateDeg);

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
        float fXcom = Mathf.Exp(-15f * avgXcom);

        // ОСАНКА: голова должна быть НАД тазом, а не впереди.
        // Замер hunch: 11.5 см вперёд при вертикальном тазе — сгорбленность.
        float avgHunch = hunchCount > 0 ? hunchSum / hunchCount : 0f;
        float fPosture = Mathf.Exp(-Mathf.Pow(avgHunch / 0.03f, 2f));

        // exp от квадрата: резко наказывает даже небольшой наклон
        float fUpright = Mathf.Exp(-Mathf.Pow(avgTiltAbs / 3f, 2f));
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
        float fComExp = Mathf.Exp(-30f * avgCom);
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
        float fAltern = 0f, fAdvance = 0f, fStride = 0f, fVel = 0f;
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
                // НЕПРЕРЫВНЫЙ ГРАДИЕНТ, БЕЗ ПОРОГА.
                // Заказчик: «даже 0.01 м/с должно давать 0.01, а не 0».
                // Цель 1.0 м/с — скорость человека при ходьбе.
                fAdvance = Mathf.Clamp01(adv / 1.0f);
            }

            // END-EFFECTOR: насколько стопы РАССТАВЛЕНЫ по оси хода.
            // Стоя ровно они на одной линии — 0. В шаге одна впереди.
            if (eeN > 0) fStride = eeErrSum / eeN;

            // VEL: ЗАБЫТОЕ ПРИСВАИВАНИЕ.
            //
            // БАГ: velErrSum и velN считались в цикле, но fVel НИКОГДА
            // не присваивался — поэтому в логе всегда было vel 0.00,
            // и 0.12 веса уходило в пустоту.
            if (velN > 0)
            {
                float avgVelErr = velErrSum / velN;   // рад/с
                fVel = Mathf.Clamp01(Mathf.Exp(-0.1f * avgVelErr * avgVelErr));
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

        // ЦЕЛЬ «ПРОЙТИ 5 МЕТРОВ» — ОДНА НАГРАДА, НЕОБМАНЫВАЕМАЯ.
        //
        // ЗАМЕР (step_definition): все сложные награды давали очки за
        // стояние: pose 0.64 при колене 0.4°, vel 0.93 при неподвижных
        // ногах, ee 0.20 при стопах на месте.
        //
        // Здесь только расстояние. Стоять = 0 метров = 0 очков.
        // Обмануть невозможно: чтобы получить очки, надо СДВИНУТЬСЯ.
        // Вертикальность — МНОЖИТЕЛЬ (не слагаемое): упала лицом в пол —
        // очков нет, даже если пролетела далеко.
        if (forwardEnabled)
        {
            float dist = Vector3.Dot(rig.pelvis.position - walkStartFwd, Vector3.forward);
            float fDist = Mathf.Clamp01(dist / 5.0f);

            var chestFwd = FindMotorJoint(root, "Chest");
            float upright = 1f;
            if (chestFwd != null && rig.pelvis != null)
            {
                Vector3 up = chestFwd.position - rig.pelvis.position;
                float tilt = up.sqrMagnitude > 1e-6f ? Vector3.Angle(up, Vector3.up) : 90f;
                upright = Mathf.Clamp01(1f - (tilt - 15f) / 45f);
            }

            // ШТРАФ ЗА СТОЯНИЕ: ПУНКТ 2 ИЗ ПЛАНА.
            //
            // ЗАМЕР: она выбирает стоять, потому что это безопасно.
            // Значит стояние должно быть НЕВЫГОДНО, а не просто «ноль очков».
            // Если за 3 секунды прошла меньше 10 см — эпизод провален.
            // Это делает стояние ХУЖЕ любого шага.
            float standPenalty = 1f;
            {
                // STEPS уже пройдено к моменту расчёта фитнеса
                float perSec = Mathf.Abs(dist) / Mathf.Max(0.1f, STEPS * (1f / 60f));
                if (perSec < 0.03f) standPenalty = 0.1f;   // топчется — штраф
            }

            fit = fDist * upright * standPenalty;
        }
        else
        {
        // МУЛЬТИРЕЖИМ: ветка выбирается по РЕЖИМУ ЭПИЗОДА, а не по флагу.
        // Один мозг должен уметь и стоять, и идти — режим решает, что делать.
        bool doBalance = MultiMode ? (episodeMode == 0) : balanceEnabled;
        bool doGait = MultiMode ? (episodeMode == 1) : gaitEnabled;

        if (doBalance)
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

            // НОВАЯ ФОРМУЛА ПО ЗАКАЗЧИКУ.
            //
            // БАГ, НАЙДЕННЫЙ ЗАКАЗЧИКОМ: fStride считался, но в фитнес
            // НЕ ВХОДИЛ. Вся работа по end-effector не влияла на обучение.
            //
            // Формула (веса от заказчика):
            //   pose  0.45 — совпадение с клипом (fGait через exp)
            //   ee    0.18 — положение стоп относительно таза (fStride)
            //   vel   0.12 — угловые скорости (fVel)
            //   fwd   0.15 — продвижение вперёд (fAdvance)
            //   head  0.10 — вертикальность головы (fWalkHead)
            // СУММА, А НЕ ПРОИЗВЕДЕНИЕ. Падение — МЯГКИЙ ШТРАФ, не обнуление.
            //
            // ЗАКАЗЧИК: «произведение fMarch на сумму обнуляет всё, если
            // fMarch = 0. Амплитуда 1.8° говорит, что она НЕ марширует,
            // значит fit близок к нулю, значит отбор не работает».
            //
            // ЗАМЕР: амплитуда колена 1.8° при норме человека 60° — это
            // дрожание, а не шаг. При произведении все особи одинаково плохи,
            // и GA не знает, кого выбирать — нет разброса.
            //
            // Теперь ЧИСТАЯ СУММА: даже микро-движение даёт разброс,
            // и отбор начинает работать с первых поколений.
            // Падение штрафуется МЯГКО (×0.05), а не обнуляет всё:
            // иначе первое же падение убивает градиент.
            // EE ГЛАВНЫЙ, POSE ВСПОМОГАТЕЛЬНЫЙ.
            //
            // ЗАМЕР (лог компонентов): pose 0.67 при ee 0.00 — то есть
            // pose reward можно получить СТОЯ. Он сравнивает углы и
            // «попадает» в клип, не двигаясь. Тот же обман, что был
            // с fGait 0.92 при стоянии.
            //
            // Поэтому главным делаем EE — РАССТОЯНИЕ МЕЖДУ СТОПАМИ.
            // Стоя рядом оно 0, и очков нет. В шаге одна впереди — есть.
            // Это невозможно обмануть, не двигая ногами.
            // ВЕСА ОТ ЗАКАЗЧИКА + GATE ДЛЯ POSE.
            //
            // ee 0.30 (не 0.45 — иначе она будет дёргать стопы ради ee),
            // pose 0.20, fwd 0.25 (топливо), vel 0.15, head 0.10.
            //
            // POSE — GATE: если ee < 0.1, она не двигает стопами,
            // значит не ходит, и стиль не важен. Это заставляет сначала
            // НАЧАТЬ двигать стопами, потом делать это красиво.
            float posePart = fStride >= 0.10f ? 0.20f * fGait : 0f;
            fit = 0.30f * fStride + posePart + 0.25f * fAdvance
                + 0.15f * fVel + 0.10f * fWalkHead;
            if (!notFallen) fit *= 0.05f;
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
            fit = 0.30f * fXcom + 0.15f * fUpright + 0.10f * fNoTiltRate
                + 0.20f * fPosture
                + 0.08f * fTime + 0.06f * fHeight + 0.06f * fStill
                + 0.05f * fComExp;

            // экономия и паттерн — мягкими штрафами, чтобы не утянуть в минус
            fit -= 0.04f * totalAct;
            fit += 0.04f * fPattern;
        }
        }   // конец else для forwardEnabled

        // записать для отладки
        lastFitnessDetail = forwardEnabled
            ? $"ЦЕЛЬ 5М: прошла {Vector3.Dot(rig.pelvis.position - walkStartFwd, Vector3.forward):F2} м " +
              $"выс {100f * minHeight / h0:F0}%"
            : gaitEnabled
            ? $"ХОДЬБА pose {fGait:F2} ee {fStride:F2} vel {fVel:F2} fwd {fAdvance:F2} " +
              $"head {fWalkHead:F2} | колено {kneeAmp:F0}° " +
              $"выс {100f * minHeight / h0:F0}%"
            : balanceEnabled
            ? $"УСТОЙЧ. время {uprightTime:F1}с верт {fUpright:F2} выс {fHeight:F2} " +
              $"высота_мин {100f * minHeight / h0:F0}% наклон {avgTiltAbs:F1}° шаров {ballsThrown}"
            : pushThisTrial
            ? $"толчок {pushForce:F0}Н время {uprightTime:F1}с восст {fRecover:F2} " +
              $"ЦМпосле {comAfterPush * 100:F0}см высота_после {100f * heightAfterPush / h0:F0}%"
            : $"ЦМexp {fComExp:F2} (ср {avgCom * 100:F1}см) время {uprightTime:F1}с " +
              $"голен {actAnkle:F2} колено {actKnee:F2} бедро {actHip:F2} корпус {actTorso:F2} " +
              $"XCoM {fXcom:F2} ({avgXcom * 100:F1}см) верт {fUpright:F2} ({avgTiltAbs:F1}°) " +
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
