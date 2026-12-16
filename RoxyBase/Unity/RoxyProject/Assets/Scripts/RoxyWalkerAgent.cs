using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

/// <summary>
/// ПЛАН Б — МАТЕМАТИКА WALKER (Unity ML-Agents) НА СКЕЛЕТЕ ROXY.
///
/// Это НЕ DeepMimic. Это проверенная схема из официального примера Walker:
/// единственная награда за шаг
///       r = matchSpeed * lookAt
/// где
///   matchSpeed = (1 - (|v_avg - v_goal| / v_max)^2)^2
///   lookAt     = (Dot(cubeForward, headForward_horizontal) + 1) / 2
///
/// ПОЧЕМУ ЭТО РАБОТАЕТ, А DEEPMIMIC У НАС НЕ ПОШЁЛ.
/// DeepMimic требует, чтобы политика воспроизвела конкретную кинематику
/// эталона. На 160-костяном рэгдолле с 12 управляемыми суставами эталон
/// недостижим (замер clone_check: колено требует 69°, плечи выходят за
/// лимит, часть степеней свободы вообще не управляется), поэтому штраф за
/// рассогласование висит почти постоянно, а сигнал «иди вперёд» в нём
/// тонет. Walker не требует копировать позу: он требует ЛЮБОЙ походки,
/// которая даёт нужную скорость и не роняет корпус. Ограничений на стиль
/// нет — поэтому и учится.
///
/// ВАЖНАЯ ДЕТАЛЬ ИЗ WALKER, КОТОРУЮ ЛЕГКО ПРОПУСТИТЬ.
/// Скорость берётся НЕ по тазу, а СРЕДНЯЯ ПО ВСЕМ ТЕЛАМ. В комментарии
/// авторов прямо сказано: «using the velocity of the hips only has shown
/// to result in more erratic movement from the limbs». У нас награда
/// считалась по тазу — это одна из причин, почему тело толкалось рывками.
///
/// Управление — как в Walker: на каждый сустав своя цель поворота И своя
/// сила (strength), то есть у сети есть канал, которым она может ослабить
/// или усилить мышцу, а не только задать угол.
/// </summary>
public class RoxyWalkerAgent : Agent
{
    [Header("Тело")]
    public RagdollRig rig;
    public RoxyMuscles muscles;
    public RoxyBalance balance;

    [Header("Целевая скорость")]
    [Tooltip("Максимальная скорость ходьбы, м/с. Это v_max в формуле Walker: " +
             "при d/v_max = 1 награда 0. ЗАМЕР: при 1.15 разница между " +
             "стоянием (0.68) и ходьбой (1.0) всего 0.32 за шаг, а сигнал " +
             "от шаговых компонентов — 0.1–0.3. Снижено до 0.8, чтобы " +
             "скорость стала действительно выгодной.")]
    public float maxWalkingSpeed = 1.0f;

    [Tooltip("Терпеть стояние на месте дольше этого — штраф (у Walker его " +
             "заменяет matchSpeed, но у нас v_max снижен, а стиль требует " +
             "шага), с")]
    public float idleMinSeconds = 0.5f;

    [Tooltip("Штраф за каждый шаг физики при стоянии на месте")]
    public float idlePenalty = 0.35f;

    [Tooltip("Окно, за которое считается фактическое смещение таза, с")]
    public float idleWindow = 0.5f;

    [Tooltip("Смещение таза за окно меньше этого = стоим на месте, м")]
    public float idleMinMeters = 0.02f;

    [Tooltip("За это время штраф за стояние выходит на полную, с")]
    public float idleRampSeconds = 0.5f;

    int IdleFrames => Mathf.Max(1, Mathf.RoundToInt(idleWindow / Mathf.Max(0.001f, Time.fixedDeltaTime)));

    [Tooltip("Скорость, которую держим в этом прогоне, м/с. " +
             "0.5 по замеру: при 1.15 она семенит и вибрирует.")]
    public float targetWalkingSpeed = 0.5f;

    [Tooltip("Случайная цель скорости в каждом эпизоде (0.25 .. 0.8)")]
    public bool randomizeSpeedEachEpisode = true;

    [Header("RSI (спавн в случайном кадре)")]
    [Tooltip("Доля эпизодов со спавном в движении. 0.5 = 50% Idle / 50% Walk")]
    [Range(0f, 1f)] public float walkSpawnRatio = 0.5f;

    [Tooltip("Скорость таза при спавне в движении, м/с")]
    public float spawnRootSpeed = 0.5f;

    [Header("Эпизод")]
    public float episodeSeconds = 15f;
    public float fallHeightFrac = 0.60f;
    public float maxTiltDeg = 60f;

    [Header("Действия")]
    public float hipFwdDeg = 60f;
    public float kneeFwdDeg = 80f;
    [Tooltip("Размах команды стопы, градусы. ОГРАНИЧЕН с 35 до 22, затем до 18: " +
             "замер показал, что перекат делается голеностопом (12.6° против " +
             "колена 2.1°), поэтому урезаем его рычаг. Лодыжка остаётся " +
             "стабилизатором стойки, но перестаёт быть двигателем.")]
    public float ankleFwdDeg = 18f;
    public float torsoFwdDeg = 20f;
    public float sideDeg = 25f;

    [Header("Диагностика")]
    public bool logTelemetry = true;

    [Header("Телеметрия в файл (рядом с плеером)")]
    [Tooltip("Писать walker_telemetry.csv по эпизодам. Нужно, потому что " +
             "лог плеера при обучении mlagents съедает (Player-0.log пуст).")]
    public bool writeTelemetry = true;

    [Tooltip("Каждый N-й эпизод писать в телеметрию")]
    public int telemetryEveryEpisodes = 5;

    [Header("Alive bonus")]
    [Tooltip("Дополнительная награда за каждый шаг, пока не упала. " +
             "ЗАМЕР (1M Walker): 1.39 м в среднем, но падения 8 из 8 — " +
             "политика ловит короткие рывки и не ценит ЖИТЬ дольше.")]
    public float aliveBonus = 0.5f;

    [Tooltip("Сколько секунд надо прожить, чтобы бонус включился")]
    public float aliveAfterSeconds = 1.0f;

    // ============ АНТИ-ВИБРАЦИЯ (три штрафа) ============
    //
    // ЗАМЕР (1M Walker, плеер): она не скользит и не идёт, а ВИБРИРУЕТ —
    // перебирает приводами с частотой кадров физики на месте.
    // Скольжение тут ни при чём, поэтому штраф за проскальзывание стоп
    // не помог бы. Бьём по причине: вибрация стоит энергии, стоит резкости
    // и не даёт времени контакта. Когда всё три невыгодны, дрыгаться
    // становится дороже, чем шагать.

    [Header("Штраф за резкость действий")]
    [Tooltip("-actionRatePenalty * sum((a_t - a_t-1)^2) за шаг")]
    public float actionRatePenalty = 0.5f;

    [Header("Штраф за энергию мышц")]
    [Tooltip("-energyPenalty * sum(torque^2), torque = spring * |угол ошибки|")]
    public float energyPenalty = 0.01f;

    [Header("Награда за время контакта")]
    [Tooltip("+contactReward, только когда стопа держится в одном состоянии " +
             "дольше contactMinSeconds. При вибрации состояние меняется " +
             "каждые ~0.02 с, и награда не начисляется.")]
    public float contactReward = 0.1f;

    [Tooltip("Минимальное время в одном состоянии (в воздухе или на полу), с")]
    public float contactMinSeconds = 0.15f;

    // ======== АНТИ-ЧИТ: НЕ ЕЗДИТЬ НА ЛОДЫЖКАХ ========
    //
    // ГИПОТЕЗА ЗАКАЗЧИКА (проверяется замером через Amplitudes()):
    // политика не шагает, а катится по полу на стопах: колени и бёдра
    // почти не сгибаются, вся амплитуда уходит в голеностоп.
    // Ниже — штраф за это и награда за настоящий шаг с согнутым коленом.

    [Header("Анти-чит: лодыжки")]
    [Tooltip("Штраф, если стопа в воздухе, но колено почти прямое. " +
             "По ТЗ усилен до 1.0: при 0.5 средний сгиб колена был 6.5°.")]
    public float ankleCheatPenalty = 1.0f;

    [Tooltip("Колено считается прямым, если сгиб меньше этого, градусы")]
    public float kneeStraightDeg = 15f;

    [Tooltip("Штраф, если голеностоп выгнут сильнее этого при прямом колене")]
    public float ankleCheatDeg = 30f;

    [Header("Награда за настоящий шаг")]
    [Tooltip("Награда за шаг с согнутым коленом и вынесенным бедром")]
    public float realStepReward = 0.3f;

    [Tooltip("Колено должно быть согнуто хотя бы на столько, градусы")]
    public float kneeFlexMinDeg = 45f;

    [Tooltip("Бедро должно быть вынесено вперёд хотя бы на столько, градусы")]
    public float hipFlexMinDeg = 20f;

    // ---- ГЛАВНЫЙ НОВЫЙ СИГНАЛ: СГИБ КОЛЕНА В ФАЗЕ ПЕРЕНОСА ----
    //
    // ЗАМЕР (walker_creep, 1M): метры 2.65, но среднее колено всего 6.5°.
    // Штраф за прямую ногу работал как «наказание», но у политики не было
    // ПРЯМОГО стимула поднимать колено: легче было вообще не отрывать ногу.
    // Поэтому добавляем непрерывную награду, пропорциональную сгибу колена
    // именно в фазе переноса: чем выше колено, тем больше награда, вплоть
    // до swingKneeTargetDeg. Это не ступенька, градиент есть всегда.

    [Header("Награда за сгиб колена в переносе")]
    [Tooltip("Вес награды за подъём колена в фазе переноса")]
    public float swingKneeReward = 0.6f;

    [Tooltip("Сгиб колена, при котором награда максимальна, градусы")]
    public float swingKneeTargetDeg = 50f;

    [Tooltip("Порог высоты стопы, выше которого считаем перенос, м")]
    public float swingFootHeight = 0.05f;

    [Header("Анти-чит: перекат на двух стопах")]
    [Tooltip("Награда за одиночную опору (одна стопа в воздухе) — признак шага")]
    public float singleSupportReward = 0.3f;

    [Tooltip("Штраф, если двигается, стоя на двух стопах (перекат/скольжение)")]
    public float creepPenalty = 0.5f;

    // ---- ШТРАФ ЗА СКОЛЬЖЕНИЕ ОПОРЫ ----
    // ЗАМЕР (walker_step, 300k): колено в переносе уже 48° (норма человека!),
    // 6 эпизодов из 8 доживают до конца, но проскальзывание опоры 0.43-0.80 м/с.
    // То есть нога поднимается, а опорная стопа едет по полу: тело толкается
    // скольжением, а не отталкиванием. Штрафуем горизонтальную скорость
    // стопы в те кадры, когда она на полу.
    [Header("Скольжение опоры")]
    [Tooltip("Штраф за горизонтальную скорость стопы, стоящей на полу. " +
             "ЗАМЕР (300k): тело едет 3-5 м за эпизод, а опорная стопа " +
             "скользит 0.43 м/с — это катание, а не шаг. При весе 0.2 " +
             "скольжение стоило всего 3% награды за скорость, поэтому " +
             "его и выбирали. Теперь это существенный налог.")]
    public float slipPenalty = 1.20f;

    [Tooltip("Скорость скольжения, выше которой штраф начисляется, м/с")]
    public float slipThreshold = 0.10f;

    [Header("Сцепление: стопа стоит, а тело едет")]
    // Обратная сторона штрафа за скольжение: ПОЛОЖИТЕЛЬНЫЙ сигнал за
    // «опорная стопа не едет». Это ровно то, что делает шаг шагом, и его
    // нельзя получить перекатом (при перекате стопа едет по полу).
    [Tooltip("Награда за неподвижную опорную стопу при движении вперёд")]
    public float gripReward = 0.25f;

    [Tooltip("Скольжение, до которого награда полная, м/с")]
    public float gripSlipMin = 0.10f;

    [Tooltip("Скольжение, после которого награды нет, м/с")]
    public float gripSlipMax = 0.30f;

    // ==================================================================
    //  ШАГ V2: ОТТАЛКИВАНИЕ КОЛЕНОМ И БЕДРОМ, А НЕ ЛОДЫЖКОЙ
    // ==================================================================
    //
    // ДИАГНОЗ ПРЕДЫДУЩЕЙ ВЕРСИИ (замер, чекпоинт 1M).
    // Стилевые награды были КОНСТАНТНЫМИ: согнутое колено, «одиночная
    // опора» и «настоящий шаг» платились в каждом кадре независимо от
    // того, есть ли шаг. Суммарно до +2.4 за шаг — в разы больше, чем
    // награда за скорость (0.8–1.0). Политика выбрала статичный присед
    // с согнутыми коленями и перекат на лодыжках: это приносило больше,
    // чем настоящий шаг, и не требовало отталкивания.
    //
    // ЧТО ИЗМЕНЕНО. Все стилевые надбавки ниже — ДИФФЕРЕНЦИАЛЬНЫЕ:
    //   * гейт движения (motionGateSpeed) — платим только при движении;
    //   * фаза считается по ВЫСОТЕ СТОПЫ относительно стойки, а не по
    //     лучу 0.25 м (луч входит в наблюдения и слеп: 0.00 переключений
    //     контакта за эпизод);
    //   * три новых компонента из ТЗ: push-off коленом, амплитуда бедра,
    //     амплитуда/паразитная работа лодыжки.

    [Header("Фаза шага (контакт по высоте стопы)")]
    [Tooltip("Стопа в опоре, если поднята над стойкой меньше этого, м")]
    public float contactLift = 0.020f;

    [Tooltip("Стопа в воздухе, если поднята выше этого, м (гистерезис)")]
    public float releaseLift = 0.035f;

    [Tooltip("Настоящий перенос: стопа выше этого над стойкой, м")]
    public float swingLift = 0.060f;

    [Tooltip("Стопа позади таза на столько — фаза отталкивания, м")]
    public float pushOffZone = 0.02f;

    [Header("1. Push-off: разгибание колена в опоре")]
    [Tooltip("Награда за каждый градус НОВОГО разгибания колена в опоре " +
             "(ratchet: согнулся обратно — доплата сгорает)")]
    public float pushOffRewardPerDeg = 0.02f;

    [Tooltip("Сколько градусов разгибания за одну опору оплачивается. " +
             "ЗАМЕР: живой чекпоинт разгибает колено на 60° за опору, " +
             "и при 0.3°/градус это +18 за шаг против +1.0 за скорость — " +
             "политика начала бы мерить мир коленом. Кап держит вклад " +
             "в масштабе награды Walker.")]
    public float pushOffPayMaxDeg = 15f;

    [Tooltip("Колено должно быть согнуто хотя бы на столько, чтобы разгиб " +
             "считался отталкиванием (это и есть «сгиб + разгиб»), градусы")]
    public float pushOffKneeLoadDeg = 18f;

    [Tooltip("Максимум градусов разгибания за кадр (защита от рывка), градусы")]
    public float pushOffMaxDegPerStep = 6f;

    [Tooltip("Зеркальный штраф за подгиб колена в опоре, за градус. " +
             "ДОЛЖЕН БЫТЬ БОЛЬШЕ награды, иначе качание коленом окупается")]
    public float pushOffFlexPenaltyPerDeg = 0.06f;

    [Tooltip("Максимум градусов подгиба за кадр, на которые начисляется штраф")]
    public float pushOffMaxFlexDegPerStep = 6f;

    [Tooltip("Разгибание в опоре от стольких градусов считается настоящим толчком")]
    public float pushOffMinExtDeg = 15f;

    [Tooltip("Награда за градус разгибания БЕДРА в фазе отталкивания " +
             "(бедро должно доводить тело, а не только колено)")]
    public float hipExtRewardPerDeg = 0.5f;

    [Tooltip("Сколько градусов разгибания бедра за опору оплачивается")]
    public float hipExtPayMaxDeg = 10f;

    [Header("2. Амплитуда бедра за шаг")]
    [Tooltip("Если размах бедра за шаг меньше — штраф")]
    public float hipRangeMinDeg = 15f;

    [Tooltip("Если размах бедра за шаг больше — награда")]
    public float hipRangeGoodDeg = 30f;

    public float hipRangeLowPenalty = 0.2f;
    public float hipRangeGoodReward = 0.6f;

    [Header("4. Постановка стопы впереди таза (лекарство от семенящей походки)")]
    // ЗАМЕР (чекпоинт 1M + новый измеритель): 41 шаг за 15 с при 1.5-2.3 м
    // пути — 4-6 см на шаг, каденция 2.7-3.7 шага/с. Человек при 0.5 м/с
    // делает 25-30 см за шаг. Именно поэтому визуально это «езда на
    // лодыжках»: шаги частые и короткие, бедро не успевает ничего сделать.
    //
    // ВАЖНО, ЧЕМ ЭТО НЕЛЬЗЯ НАФАРМИТЬ. Первая версия платила «сколько таз
    // проехал с прошлого приземления» — и это оказалось взяткой за
    // скольжение: чекпоинт катается со скоростью 0.5-0.7 м/с, так что
    // расстояние набиралось без шага. Теперь платим за то, насколько
    // СТОПА ПРИЗЕМЛИЛАСЬ ВПЕРЕДИ ТАЗА — расстояние между тазом и стопой.
    // Лодыжкой это не сделать: нужен вынос бедра, сгиб колена и постановка.
    [Tooltip("Награда за приземление стопы впереди таза")]
    public float strideReward = 0.5f;

    // ЗАМЕР (200k, новый измеритель): постановка стопы ВПЕРЕДИ таза
    // оказалась ≈ 0 см при 30-40 шагах за 15 с и 0.2-1.2 м пути. То есть
    // она марширует на месте: колено поднимает, а стопа ставится под таз.
    // Причина провала — мёртвая зона: награда начиналась с 10 см, а из
    // нуля градиента в сторону 10 см нет вообще, зато «марш на месте»
    // платил за все остальные шаговые компоненты. Поэтому диапазон
    // начинается с 4 см (чуть выше «поставила под себя») и линейно растёт.
    [Tooltip("Постановка впереди таза меньше этого — награды нет, м")]
    public float strideMinMeters = 0.04f;

    [Tooltip("Постановка впереди таза больше этого — полная награда, м. " +
             "По ТЗ порог 15 см: к нему и ведёт линейный рост 4→15 см")]
    public float strideGoodMeters = 0.15f;

    [Header("5. Анти-семенение: частота шагов и боковое разведение")]
    [Tooltip("Нормальная частота шагов, шаг/с. Выше — штраф за каждый лишний шаг")]
    public float cadenceMaxHz = 2.0f;

    [Tooltip("Штраф за каждый шаг сверх нормы частоты")]
    public float cadencePenalty = 0.2f;

    [Tooltip("Порог бокового разведения стоп, м")]
    public float lateralMaxMeters = 0.22f;

    [Tooltip("Штраф за столько метров разведения стоп сверх порога")]
    public float lateralPenalty = 10f;

    [Tooltip("Минимальная доля шаговых выплат. Нужна, чтобы у короткого " +
             "шага оставался градиент, но длинный шаг оплачивался вчетверо " +
             "дороже. ЗАМЕР: без этого 4 шага/с по 3 см давали больше, чем " +
             "2 шага/с по 25 см.")]
    [Range(0f, 1f)] public float stepQualityFloor = 0.25f;

    [Header("3. Амплитуда и паразитная работа лодыжки")]
    [Tooltip("Размах голеностопа за шаг больше этого — штраф " +
             "(нормальный шаг 10–15°, перекат больше), градусы")]
    public float ankleRangeMaxDeg = 25f;

    public float ankleRangePenalty = 0.5f;

    [Tooltip("Штраф за градус движения лодыжки, когда колено стоит на месте " +
             "(лодыжка тащит тело вместо колена)")]
    public float ankleRollPenaltyPerDeg = 0.08f;

    [Header("Гейт движения и двойная опора")]
    [Tooltip("Ниже этой скорости стилевые награды не платятся, м/с")]
    public float motionGateSpeed = 0.20f;

    [Tooltip("Дольше этого двойная опора = перекат, с")]
    public float creepMinSeconds = 0.25f;

    [Tooltip("За это время штраф за перекат выходит на полную, с")]
    public float creepRampSeconds = 0.35f;

    /// <summary>Управляемые суставы: ноги + корпус (как у Walker).</summary>
    public static readonly string[] ControlJoints =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    /// <summary>Тела, по которым считается средняя скорость (как GetAvgVelocity).</summary>
    public static readonly string[] BodyParts =
    {
        "Hips", "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest", "Head",
    };

    //  дистанция до цели скорости (1)                        =   1
    //  средняя скорость в системе тела (3)                    =   3
    //  целевая скорость в системе тела (3)                    =   3
    //  выравнивание таза по курсу (1)                         =   1
    //  выравнивание головы по курсу (1)                       =   1
    //  на тело (10 тел): контакт 1 + лин.скорость 3
    //                   + угл.скорость 3 + позиция 3
    //                   + активация 1                          =  11 -> 110
    //  высота таза                                            =   1
    //                                                  ВСЕГО  = 120
    //
    // ПЕРЕСЧИТАНО ПО КОДУ CollectObservations, а не «на глаз»:
    // расхождение этого числа с реальным числом AddObservation — самая
    // частая причина «сеть не учится» (у меня такое уже было).
    public const int ObsSize = 120;
    public static int ActionSize => ControlJoints.Length * 3;   // 24

    Transform[] _control, _parts;
    Rigidbody[] _partRb;
    Transform _hips, _head, _chest;
    float _episodeTime;
    int _episodeIndex, _decision, _fallCount;
    float _startH;
    float _meters, _prevZ, _maxMeters;

    // анти-вибрация
    float[] _prevAction;
    Transform[] _feet;
    /// <summary>Сколько секунд каждая стопа непрерывно в текущем состоянии.</summary>
    float[] _contactTime = new float[2];
    bool[] _contactState = new bool[2];
    bool _walkSpawn;
    Rigidbody _hipsRb;

    // ---------- состояние фазы шага (см. GaitStep) ----------
    /// <summary>Состояние одной ноги: фаза, пики углов и счётчик шагов.</summary>
    class LegGait
    {
        public bool down;          // стопа в опоре
        public bool armed;         // колено уже было согнуто в опоре → разгиб = толчок
        public bool zoneEntered;   // стопа уже уходила за таз в этой опоре
        public float prevKnee, prevHip, prevAnkle;
        public float hipMin, hipMax, ankleMin, ankleMax;
        public float lastHipRange, lastAnkleRange;
        public float hipRangeSum, ankleRangeSum;
        // ratchet: платим только за НОВОЕ разгибание внутри опоры,
        // поэтому качание коленом (согнул-разогнул) не окупается
        public float stanceMaxKnee;
        public float zoneKnee, zoneHip;
        public float bestKneeExt, bestHipExt;
        public float swingMaxKnee;   // максимум сгиба колена в переносе
        public float stanceNetExt; // чистое разгибание в последней опоре
        public float extRateSum;   // суммарная скорость разгибания, град/с
        public int extRateN;
        public float pushOffDeg;   // всего градусов push-off за эпизод
        public int pushOffEvents;  // опор с настоящим разгибом
        public int steps;          // приземлений (событий шага)
    }

    LegGait[] _gait;
    float[] _restFootY = new float[2];
    Transform[] _toes = new Transform[2];
    Rigidbody[] _footRb = new Rigidbody[2];
    float _doubleSupport;
    float _stanceExtSum;
    int _stanceExtN;
    float _idleTime;
    float _lastTouchZ;
    float _lastStride;
    float _lastStrideQ = 1f;
    float _pelvisFwdSign = 1f;
    int _cadenceEvents;
    readonly System.Collections.Generic.Queue<float> _zHistory =
        new System.Collections.Generic.Queue<float>();

    /// <summary>Подъём стопы над её высотой в стойке, м. 0 = стоит.</summary>
    public float FootLift(int leg)
    {
        if (_feet == null || _feet[leg] == null) return 0f;
        return _feet[leg].position.y - _restFootY[leg];
    }

    /// <summary>Мировая позиция стопы (для измерителя).</summary>
    public Vector3 FootPosition(int leg)
    {
        return _feet != null && _feet[leg] != null ? _feet[leg].position : Vector3.zero;
    }

    /// <summary>Мировая позиция таза.</summary>
    public Vector3 PelvisPosition => _hips != null ? _hips.position : Vector3.zero;

    /// <summary>Стопа в опоре по честному признаку (для замеров и HUD).</summary>
    public bool FootDown(int leg) => _gait != null && _gait[leg].down;

    /// <summary>Приземлений этой ноги за эпизод (события шага).</summary>
    public int Steps(int leg) => _gait != null ? _gait[leg].steps : 0;

    /// <summary>Размах бедра за последний шаг этой ноги, градусы.</summary>
    public float LastHipRange(int leg) => _gait != null ? _gait[leg].lastHipRange : 0f;

    /// <summary>Размах голеностопа за последний шаг этой ноги, градусы.</summary>
    public float LastAnkleRange(int leg) => _gait != null ? _gait[leg].lastAnkleRange : 0f;

    /// <summary>Всего градусов разгибания колена в фазе отталкивания.</summary>
    public float PushOffDeg(int leg) => _gait != null ? _gait[leg].pushOffDeg : 0f;

    /// <summary>Сколько опор закончилось настоящим разгибанием (push-off).</summary>
    public int PushOffEvents(int leg) => _gait != null ? _gait[leg].pushOffEvents : 0;

    /// <summary>Среднее разгибание колена за опору с толчком, градусы.</summary>
    public float MeanPushOffExtension => _stanceExtN > 0 ? _stanceExtSum / _stanceExtN : 0f;

    /// <summary>
    /// Средняя скорость разгибания колена в зоне отталкивания, град/с.
    /// Человеческий толчок — 100–300 °/с; медленное «сползание» — <50.
    /// </summary>
    public float MeanExtensionRate
    {
        get
        {
            if (_gait == null) return 0f;
            float s = 0f; int n = 0;
            for (int k = 0; k < 2; k++) { s += _gait[k].extRateSum; n += _gait[k].extRateN; }
            return n > 0 ? s / n : 0f;
        }
    }

    /// <summary>Чистое разгибание колена в последней опоре, градусы.</summary>
    public float LastStanceNetExt(int leg) => _gait != null ? _gait[leg].stanceNetExt : 0f;

    /// <summary>Средний размах бедра за шаг по всем приземлениям, градусы.</summary>
    public float MeanHipRange
    {
        get
        {
            if (_gait == null) return 0f;
            int n = 0; float s = 0f;
            for (int k = 0; k < 2; k++) { n += _gait[k].steps; s += _gait[k].hipRangeSum; }
            return n > 0 ? s / n : 0f;
        }
    }

    /// <summary>Средний размах голеностопа за шаг, градусы.</summary>
    public float MeanAnkleRange
    {
        get
        {
            if (_gait == null) return 0f;
            int n = 0; float s = 0f;
            for (int k = 0; k < 2; k++) { n += _gait[k].steps; s += _gait[k].ankleRangeSum; }
            return n > 0 ? s / n : 0f;
        }
    }

    /// <summary>
    /// Знаковый угол бедра в сагиттали: + вперёд, − назад, градусы.
    /// Нужен, чтобы измерять ПОЛНЫЙ размах за шаг, а не только вынос вперёд.
    /// </summary>
    public float HipAngleDeg(int leg)
    {
        if (_control == null) return 0f;
        var thigh = _control[0 + leg];
        var knee = _control[2 + leg];
        if (thigh == null || knee == null) return 0f;
        Vector3 d = knee.position - thigh.position;
        if (d.sqrMagnitude < 1e-8f) return 0f;
        return Mathf.Atan2(Vector3.Dot(d.normalized, Vector3.forward),
                           -d.normalized.y) * Mathf.Rad2Deg;
    }

    public float LastPushOff { get; private set; }
    public float LastFlexPenalty { get; private set; }
    public float LastAnkleRoll { get; private set; }
    public float LastHipGood { get; private set; }
    public float LastAnkleOver { get; private set; }
    public float LastStrideGood { get; private set; }
    public float LastMotionGate { get; private set; }
    public float LastDoubleSupport => _doubleSupport;
    public float IdleSeconds => _idleTime;
    public float LastStride => _lastStride;
    public float LastCadence { get; private set; }
    public float LastLateral { get; private set; }

    /// <summary>
    /// «Вперёд» в горизонтальной системе ТАЗА.
    ///
    /// ПОЧЕМУ НЕ МИРОВЫЕ ОСИ: в мировых достаточно повернуться боком, и
    /// разница Z «сама» даст нужную проекцию. В системе таза поворот не
    /// помогает — стопа должна уйти вперёд относительно САМОГО таза.
    ///
    /// ЗНАК фиксируется на позе стойки (ResetGait): у этого скелета up таза
    /// перевёрнут (замер tilt_sensor: (0.001,-0.982,0.187)), поэтому forward
    /// может смотреть в спину, и «шаг вперёд» молча стал бы шагом назад.
    /// </summary>
    public Vector3 PelvisForward
    {
        get
        {
            if (_hips == null) return Vector3.forward;
            Vector3 f = _hips.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-6f) return Vector3.forward;
            f.Normalize();
            return f * _pelvisFwdSign;
        }
    }

    /// <summary>«Вбок» в горизонтальной системе таза.</summary>
    public Vector3 PelvisRight
    {
        get
        {
            if (_hips == null) return Vector3.right;
            Vector3 r = _hips.right;
            r.y = 0f;
            return r.sqrMagnitude > 1e-6f ? r.normalized : Vector3.right;
        }
    }

    public float LastActionRate { get; private set; }
    public float LastEnergy { get; private set; }
    public float LastContactReward { get; private set; }

    public float LastMatchSpeed { get; private set; }
    public float LastLookAt { get; private set; }
    public float LastAvgSpeed { get; private set; }
    public float TargetSpeed => targetWalkingSpeed;
    public int FallCount => _fallCount;
    public int EpisodeIndex => _episodeIndex;
    public float Meters => _maxMeters;
    public float PelvisHeight => _hips != null ? _hips.position.y : 0f;

    /// <summary>
    /// Продольная координата ТАЗА.
    ///
    /// ЗАМЕР (моя же ошибка): измеритель брал transform.position.z корневого
    /// объекта, а корень рэгдолла неподвижен — двигаются только тела.
    /// Поэтому «метры» всегда были 0.00, хотя средняя скорость тела
    /// 0.43-0.55 м/с. Считать надо по тазу.
    /// </summary>
    public float PelvisZ => _hips != null ? _hips.position.z : 0f;

    /// <summary>Модуль вертикальной скорости таза, м/с — физическая мера тряски.</summary>
    public float PelvisVerticalSpeed =>
        _hipsRb != null ? Mathf.Abs(_hipsRb.linearVelocity.y) : 0f;

    // ---------- измерение амплитуд (для наград и для отчёта) ----------

    /// <summary>Угол сгиба колена в градусах (0 = полностью прямое).</summary>
    public float KneeFlexDeg(int leg)
    {
        var knee = _control[2 + leg];
        var thigh = _control[0 + leg];
        if (knee == null || thigh == null) return 0f;
        // угол между направлениями бедра и голени: 0 при прямой ноге
        Vector3 a = knee.position - thigh.position;
        var shin = _feet != null ? _feet[leg] : null;
        if (shin == null) return 0f;
        Vector3 b = shin.position - knee.position;
        if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) return 0f;
        return Vector3.Angle(a, b);
    }

    /// <summary>Вынос бедра вперёд, градусы от вертикали.</summary>
    public float HipFlexDeg(int leg)
    {
        var thigh = _control[0 + leg];
        var knee = _control[2 + leg];
        if (thigh == null || knee == null) return 0f;
        Vector3 d = knee.position - thigh.position;
        Vector3 down = -Vector3.up;
        float ang = Vector3.Angle(d, down);
        // считаем только вынос ВПЕРЁД (+Z), назад не награждаем
        float fwd = Vector3.Dot(d.normalized, Vector3.forward);
        return fwd > 0f ? ang : 0f;
    }

    /// <summary>Угол голеностопа, градусы.</summary>
    public float AnkleFlexDeg(int leg)
    {
        var knee = _control[2 + leg];
        var foot = _feet != null ? _feet[leg] : null;
        if (knee == null || foot == null) return 0f;
        Vector3 a = foot.position - knee.position;
        // кость носка кэшируется в Initialize: FindBone обходит 160 костей,
        // а этот угол считается дважды за шаг физики и ещё в измерителе.
        var toe = _toes != null ? _toes[leg] : null;
        if (toe == null) return 0f;
        Vector3 b = toe.position - foot.position;
        if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) return 0f;
        return Vector3.Angle(a, b);
    }

    public float LastCheat { get; private set; }
    public float LastRealStep { get; private set; }
    public float LastSwingKnee { get; private set; }
    public float LastSlip { get; private set; }

    /// <summary>
    /// ПРОСКАЛЬЗЫВАНИЕ СТОПЫ, м/с: горизонтальная скорость стопы, пока она
    /// на полу. Ноль = стопа стоит (настоящий шаг), большое значение =
    /// тело едет, а ноги волочатся. Это прямая проверка «скользит или шагает».
    /// </summary>
    public float FootSlipSpeed(int leg)
    {
        // Rigidbody кэшируется: GetComponent в каждом кадре физики на двух
        // стопах заметно тормозил обучение (замер: 100 шагов/с против 217).
        if (_footRb == null || _footRb[leg] == null) return 0f;
        var rb = _footRb[leg];
        if (rb == null) return 0f;

        Vector3 v = rb.linearVelocity;
        v.y = 0f;
        return v.magnitude;
    }

    /// <summary>Средняя скорость скольжения по обеим стопам, м/с.</summary>
    public float MeanSlip
    {
        get { return 0.5f * (FootSlipSpeed(0) + FootSlipSpeed(1)); }
    }

    /// <summary>Контакт стоп (для подсчёта переключений).</summary>
    public bool LeftFootDown => OnGround(_feet != null ? _feet[0] : null);
    public bool RightFootDown => OnGround(_feet != null ? _feet[1] : null);

    /// <summary>Высота стоп над полом, м. Нужна, чтобы отличить ШАГ от шарканья.</summary>
    public float LeftFootHeight => _feet != null && _feet[0] != null ? _feet[0].position.y : 0f;
    public float RightFootHeight => _feet != null && _feet[1] != null ? _feet[1].position.y : 0f;

    public Vector3 TorsoUp
    {
        get
        {
            if (_hips == null || _chest == null) return Vector3.up;
            Vector3 d = _chest.position - _hips.position;
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up;
        }
    }
    public float TiltDeg => Vector3.Angle(TorsoUp, Vector3.up);

    public override void Initialize()
    {
        if (rig == null) rig = GetComponent<RagdollRig>();
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();
        if (balance == null) balance = GetComponent<RoxyBalance>();

        rig.EnsureInit();
        muscles.EnsureInit();
        balance.EnsureInit();

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        _control = new Transform[ControlJoints.Length];
        for (int i = 0; i < ControlJoints.Length; i++)
            _control[i] = FindBone(transform, ControlJoints[i]);

        _parts = new Transform[BodyParts.Length];
        _partRb = new Rigidbody[BodyParts.Length];
        for (int i = 0; i < BodyParts.Length; i++)
        {
            _parts[i] = FindBone(transform, BodyParts[i]);
            _partRb[i] = _parts[i] != null ? _parts[i].GetComponent<Rigidbody>() : null;
        }

        _hips = FindBone(transform, "Hips");
        if (_hips == null && rig.pelvis != null) _hips = rig.pelvis;
        _head = FindBone(transform, "Head");
        _chest = FindBone(transform, "Chest");

        _feet = new Transform[2];
        _feet[0] = FindBone(transform, "Left Foot");
        _feet[1] = FindBone(transform, "Right Foot");
        _toes[0] = FindBone(transform, "Left Toe");
        _toes[1] = FindBone(transform, "Right Toe");
        _footRb[0] = _feet[0] != null ? _feet[0].GetComponent<Rigidbody>() : null;
        _footRb[1] = _feet[1] != null ? _feet[1].GetComponent<Rigidbody>() : null;
        _hipsRb = _hips != null ? _hips.GetComponent<Rigidbody>() : null;

        _gait = new LegGait[] { new LegGait(), new LegGait() };

        int nFound = 0;
        foreach (var p in _parts) if (p != null) nFound++;
        Debug.Log($"[WALKER] тел {nFound}/{BodyParts.Length}, управляемых суставов " +
                  $"{_control.Length}, наблюдений {ObsSize}, действий {ActionSize}, " +
                  $"целевая скорость {targetWalkingSpeed:F2} м/с");
    }

    static Transform FindBone(Transform root, string name)
    {
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name == name) return t;
        return null;
    }

    public override void OnEpisodeBegin()
    {
        _episodeIndex++;
        _episodeTime = 0f;
        _decision = 0;
        _meters = 0f;
        _maxMeters = 0f;

        if (rig.frozen) rig.SetFrozen(false);
        rig.ResetPose();
        muscles.PrepareForStance();
        Physics.SyncTransforms();

        // ---- НАЧАЛО ОТСЧЁТА ФАЗЫ ШАГА ----
        // Высота стопы ИМЕННО В СТОЙКЕ. Абсолютные координаты не годятся:
        // в разных сценах пол на разной высоте, и порог «стопа на полу»
        // пришлось бы подбирать руками. Подъём над стойкой такого порога
        // не требует.
        for (int k = 0; k < 2; k++)
            _restFootY[k] = _feet[k] != null ? _feet[k].position.y : 0f;

        foreach (var c in ControlJoints) muscles.SetActivation(c, 0f);

        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        Physics.SyncTransforms();

        _startH = PelvisHeight;
        _prevZ = _hips != null ? _hips.position.z : 0f;
        if (balance != null) balance.ResetState();

        // сброс состояния анти-вибрации
        _prevAction = null;
        _contactTime[0] = _contactTime[1] = 0f;
        _contactState[0] = _contactState[1] = false;
        ResetGait();

        if (randomizeSpeedEachEpisode)
            targetWalkingSpeed = Random.Range(0.25f, 0.8f);

        // ---- RSI: 50% Idle, 50% в движении ----
        // Idle = стойка (как ResetPose дал). В движении = таз уже едет
        // с целевой скоростью, чтобы политика видела состояние ходьбы,
        // а не только старт из нуля (иначе половина режима не исследуется).
        _walkSpawn = Random.value < walkSpawnRatio;
        if (_walkSpawn && _hipsRb != null)
            _hipsRb.linearVelocity = Vector3.forward * spawnRootSpeed;
        Physics.SyncTransforms();

        if (_episodeIndex % 25 == 1)
            Debug.Log($"[WALKER] эпизод #{_episodeIndex}: цель {targetWalkingSpeed:F2} м/с, " +
                      $"спавн {(_walkSpawn ? "ХОДЬБА" : "IDLE")}, " +
                      $"таз {_startH:F3}, падений {_fallCount}, " +
                      $"стопы в стойке {_restFootY[0]:F3}/{_restFootY[1]:F3}");
    }

    /// <summary>Сбросить состояние фазы шага под текущую позу.</summary>
    void ResetGait()
    {
        _doubleSupport = 0f;
        _stanceExtSum = 0f;
        _stanceExtN = 0;
        _idleTime = 0f;
        _zHistory.Clear();
        _lastTouchZ = _hips != null ? _hips.position.z : 0f;
        _lastStride = 0f;
        _cadenceEvents = 0;
        LastCadence = 0f;
        LastLateral = 0f;

        // ЗНАК «ВПЕРЁД» В СИСТЕМЕ ТАЗА. Фиксируем на позе стойки, потому что
        // у этого скелета up таза перевёрнут, и forward кости может смотреть
        // в спину. Без этой фиксации «шаг вперёд» мог стать шагом назад.
        _pelvisFwdSign = 1f;
        if (_hips != null)
        {
            Vector3 f = _hips.forward;
            f.y = 0f;
            if (f.sqrMagnitude > 1e-6f && Vector3.Dot(f.normalized, Vector3.forward) < 0f)
                _pelvisFwdSign = -1f;
        }
        if (_gait == null) _gait = new LegGait[] { new LegGait(), new LegGait() };

        for (int k = 0; k < 2; k++)
        {
            var g = _gait[k] = new LegGait();
            float knee = KneeFlexDeg(k);
            float hip = HipAngleDeg(k);
            float ankle = AnkleFlexDeg(k);
            g.prevKnee = knee;
            g.hipMin = g.hipMax = hip;
            g.ankleMin = g.ankleMax = ankle;
            g.prevHip = hip;
            g.prevAnkle = ankle;
            g.down = true;                 // эпизод начинается из стойки
            g.armed = false;
        }
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        // ---- как в Walker: скорости относительно направления ходьбы ----
        Vector3 forward = Vector3.forward;                 // трасса по +Z
        Vector3 velGoal = forward * targetWalkingSpeed;
        Vector3 avgVel = AvgVelocity();

        sensor.AddObservation(Vector3.Distance(velGoal, avgVel));
        sensor.AddObservation(transform.InverseTransformDirection(avgVel));
        sensor.AddObservation(transform.InverseTransformDirection(velGoal));

        // выравнивание корпуса и головы по курсу
        Vector3 hipsFwd = _hips != null ? _hips.forward : Vector3.forward;
        Vector3 headFwd = _head != null ? _head.forward : Vector3.forward;
        Vector3 hf = Vector3.ProjectOnPlane(hipsFwd, Vector3.up).normalized;
        Vector3 hdf = Vector3.ProjectOnPlane(headFwd, Vector3.up).normalized;
        Vector3 fw = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        sensor.AddObservation(Vector3.Dot(fw, hf));       // 1
        sensor.AddObservation(Vector3.Dot(fw, hdf));      // 1

        // ---- по каждому телу ----
        for (int i = 0; i < _parts.Length; i++)
        {
            var t = _parts[i];
            if (t == null || _partRb[i] == null)
            {
                for (int k = 0; k < 11; k++) sensor.AddObservation(0f);
                continue;
            }

            // контакт
            sensor.AddObservation(OnGround(t) ? 1f : 0f);

            // скорости в системе курса
            sensor.AddObservation(transform.InverseTransformDirection(_partRb[i].linearVelocity));
            sensor.AddObservation(transform.InverseTransformDirection(_partRb[i].angularVelocity));

            // позиция относительно таза
            Vector3 rel = _hips != null ? t.position - _hips.position : Vector3.zero;
            sensor.AddObservation(transform.InverseTransformDirection(rel));

            // активация мышцы (0..1), как currentStrength у Walker
            float act = RoxyMuscles.TonusFor(RoxyMuscles.GroupOf(t.name));
            sensor.AddObservation(Mathf.Clamp01(act));
        }

        sensor.AddObservation(Mathf.Clamp(PelvisHeight / 0.9f, 0f, 1.5f));
    }

    bool OnGround(Transform t)
    {
        if (t == null) return false;
        // ДЛИНА ЛУЧА = 0.2 И ЕЁ НЕЛЬЗЯ МЕНЯТЬ.
        // Этот луч входит в НАБЛЮДЕНИЯ агента. ЗАМЕР: когда я укоротил его
        // до 0.08, чтобы точнее ловить контакт, обученная модель получила
        // входы, не совпадающие с обучением, и стала падать за 1.9 с вместо
        // 15 с. Менять контракт наблюдений можно только вместе с обучением.
        // Для честного счёта «шаг или шарканье» измеритель использует
        // ВЫСОТУ стопы (LeftFootHeight/RightFootHeight), а не этот луч.
        return Physics.Raycast(t.position + Vector3.up * 0.05f, Vector3.down, 0.2f);
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        var a = actions.ContinuousActions;
        float dt = Time.fixedDeltaTime;
        _episodeTime += dt;
        _decision++;

        for (int i = 0; i < ControlJoints.Length; i++)
        {
            int b = i * 3;
            if (b + 2 >= a.Length) break;
            float fwd = Mathf.Clamp(a[b + 0], -1f, 1f) * CapFwd(i);
            float side = Mathf.Clamp(a[b + 1], -1f, 1f) * sideDeg;
            float strength = Mathf.Clamp(a[b + 2], -1f, 1f);
            muscles.SetTarget2D(ControlJoints[i], fwd, side);
            muscles.SetActivation(ControlJoints[i], strength);
        }

        // ---------- 1. РЕЗКОСТЬ ДЕЙСТВИЙ ----------
        // actionRate = sum((a_t - a_t-1)^2).
        // Делим на число каналов: без нормировки «сырая» сумма для 24 каналов
        // даёт штраф до -48 за шаг и убивает любой полезный сигнал.
        // С нормировкой вибрация (перескок канала на ~0.5 каждый шаг) стоит
        // около -0.125 за шаг, а плавное ведение — около -0.001: разница
        // в 100 раз, и именно она делает дрыганье невыгодным.
        if (_prevAction == null || _prevAction.Length != a.Length)
            _prevAction = new float[a.Length];

        float actionRate = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            float d = a[i] - _prevAction[i];
            actionRate += d * d;
            _prevAction[i] = a[i];
        }
        actionRate /= Mathf.Max(1, a.Length);
        LastActionRate = actionRate;
        AddReward(-actionRatePenalty * actionRate);

        // ---------- 2. ЭНЕРГИЯ МЫШЦ ----------
        // ЗАМЕР (первый запуск со штрафами, продолжение с 1M):
        // Mean Reward = -2762. Причина: TorqueOf возвращает момент в Н·м
        // (до ~3000), его квадрат — миллионы, и при весе 0.01 штраф достигал
        // десятков тысяч за шаг. Сеть «боялась двигаться» ровно как описано
        // в ТЗ, но по арифметике, а не по смыслу.
        //
        // Нормируем на предел мышцы: torque/cap лежит в 0..~1, где 1 —
        // мышца на пределе. Тогда сумма по 8 суставам ≤ 8, а вклад штрафа
        // сопоставим с наградой за скорость (порядка 0.1-0.5 за шаг).
        float energy = 0f;
        for (int i = 0; i < ControlJoints.Length; i++)
        {
            string bone = ControlJoints[i];
            float tq = muscles.TorqueOf(bone);
            float cap = muscles.DriveForce(RoxyMuscles.GroupOf(bone));

            // CLAMP ОБЯЗАТЕЛЕН. TorqueOf считает момент по ПРУЖИНЕ
            // (угол * positionSpring), а positionSpring у стопы 33000, поэтому
            // «момент» выходил в разы больше предела мышцы (maximumForce 825)
            // и нормированный квадрат давал до 64 на сустав. Физически мышца
            // НЕ МОЖЕТ выдать больше своего предела — привод обрезается
            // maximumForce. Значит честная нормировка: min(1, tq/cap).
            float n = Mathf.Clamp01(tq / Mathf.Max(1f, cap));
            energy += n * n;
        }
        LastEnergy = energy;
        AddReward(-energyPenalty * energy);

        // ---------- 3. ВРЕМЯ КОНТАКТА ----------
        // Награда только если стопа держится в ОДНОМ состоянии дольше
        // contactMinSeconds. При вибрации состояние переключается каждые
        // ~0.02 с, счётчик обнуляется, и награда не начисляется.
        //
        // ЗАМЕР (1M, v2): платить за факт контакта НЕЛЬЗЯ — это константа.
        // Обе стопы в опоре 100% времени = +0.2 за шаг ни за что. Награда
        // теперь только за ОДИНОЧНУЮ опору при движении (см. GaitStep),
        // а тут остаётся лишь счётчик стабильности для отчёта.
        float contact = 0f;
        for (int k = 0; k < 2; k++)
        {
            bool now = OnGround(_feet[k]);
            if (now == _contactState[k]) _contactTime[k] += dt;
            else { _contactState[k] = now; _contactTime[k] = 0f; }

            if (_contactTime[k] >= contactMinSeconds) contact += contactReward;
        }
        LastContactReward = contact;
        // Награда за контакт начисляется ТОЛЬКО в одиночной опоре и только
        // при движении — внутри GaitStep, иначе это константа за присед.

        // ---------- 4. ФАЗА ШАГА, PUSH-OFF, АМПЛИТУДЫ, ЛОДЫЖКА ----------
        GaitStep(dt, contact);

        // ---- НАГРАДА WALKER ----
        Vector3 forward = Vector3.forward;
        Vector3 velGoal = forward * targetWalkingSpeed;
        Vector3 avgVel = AvgVelocity();
        LastAvgSpeed = avgVel.magnitude;

        float matchSpeed = MatchVelocity(velGoal, avgVel);

        Vector3 headFwd = _head != null ? _head.forward : forward;
        headFwd.y = 0f;
        float lookAt = (Vector3.Dot(forward, headFwd) + 1f) * 0.5f;

        LastMatchSpeed = matchSpeed;
        LastLookAt = lookAt;
        AddReward(matchSpeed * lookAt);

        // ---------- ШТРАФ ЗА СТОЯНИЕ НА МЕСТЕ ----------
        //
        // В Walker этого нет, потому что там v_max совпадает с реальной
        // скоростью среды и matchSpeed резко падает к нулю. У нас стиль
        // требует шага, а скорость при v_max 0.8 даёт за шаг разницу
        // «стоять / идти» всего 0.68 → 1.0. Этого мало, чтобы вытащить
        // политику из приседа (замер: Mean Reward на 20k шагов -19 при
        // живом чекпоинте). Поэтому стояние явно невыгодно.
        //
        // Считается по ФАКТИЧЕСКОМУ смещению таза за окно idleWindow,
        // а не по мгновенной скорости: мгновенная скачет от балансировки.
        int idleFrames = IdleFrames;
        _zHistory.Enqueue(_hips != null ? _hips.position.z : 0f);
        while (_zHistory.Count > idleFrames) _zHistory.Dequeue();
        if (_zHistory.Count == idleFrames)
        {
            float span = 0f;
            float first = _zHistory.Peek();
            foreach (var zz in _zHistory) span = Mathf.Max(span, zz - first);
            if (span < idleMinMeters) _idleTime += dt;
            else _idleTime = 0f;
        }
        if (_idleTime > idleMinSeconds)
            AddReward(-idlePenalty * Mathf.Clamp01((_idleTime - idleMinSeconds) /
                                                  Mathf.Max(0.1f, idleRampSeconds)));

        // ALIVE BONUS: пока стоит на ногах дольше aliveAfterSeconds,
        // каждый шаг даёт фиксированную добавку. Это то, что заставляет
        // политику ценить продолжительность эпизода, а не только скорость.
        if (_episodeTime > aliveAfterSeconds) AddReward(aliveBonus * dt);

        float z = _hips != null ? _hips.position.z : 0f;
        _meters += Mathf.Max(0f, z - _prevZ);
        _prevZ = z;
        if (_meters > _maxMeters) _maxMeters = _meters;

        float h = PelvisHeight;
        if (h < _startH * fallHeightFrac || TiltDeg > maxTiltDeg)
        {
            _fallCount++;
            AddReward(-0.5f);
            if (logTelemetry && _episodeIndex % 5 == 0)
                Debug.Log($"[WALKER-FALL] эпизод #{_episodeIndex} на {_episodeTime:F2} с, " +
                          $"таз {h:F3}, наклон {TiltDeg:F1}°, метров {_maxMeters:F2}");
            WriteTelemetry("FALL");
            EndEpisode();
            return;
        }

        if (_episodeTime >= episodeSeconds)
        {
            if (_episodeIndex % 5 == 0)
                Debug.Log($"[WALKER-OK] эпизод #{_episodeIndex} дожил {_episodeTime:F1} с, " +
                          $"метров {_maxMeters:F2}, скорость {LastAvgSpeed:F2} " +
                          $"(цель {targetWalkingSpeed:F2}), шагов {Steps(0) + Steps(1)}, " +
                          $"push-off {LastPushOff:F2}, награда {GetCumulativeReward():F1}");
            WriteTelemetry("OK");
            EndEpisode();
        }
    }

    /// <summary>
    /// ТЕЛЕМЕТРИЯ В ФАЙЛ. При обучении mlagents перенаправляет stdout плеера
    /// в Player-0.log, но в этой сборке он остаётся пустым — телеметрия
    /// из консоли обучения не видна. Пишем рядом с плеером.
    /// </summary>
    void WriteTelemetry(string why)
    {
        if (!writeTelemetry) return;
        if (telemetryEveryEpisodes > 1 && _episodeIndex % telemetryEveryEpisodes != 0) return;
        try
        {
            string dir = System.IO.Path.GetDirectoryName(Application.dataPath);
            if (string.IsNullOrEmpty(dir)) dir = ".";
            string path = System.IO.Path.Combine(dir, "walker_telemetry.csv");
            if (!System.IO.File.Exists(path))
                System.IO.File.AppendAllText(path,
                    "episode,why,seconds,meters,speed,target,falls,steps," +
                    "pushOffEvents,pushOffExt,extRate,hipRange,ankleRange," +
                    "reach,doubleSupport,idle,reward\n");

            string row = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0},{1},{2:F2},{3:F2},{4:F2},{5:F2},{6},{7},{8},{9:F1},{10:F0}," +
                "{11:F1},{12:F1},{13:F3},{14:F2},{15:F2},{16:F1}",
                _episodeIndex, why, _episodeTime, _maxMeters, LastAvgSpeed,
                targetWalkingSpeed, _fallCount, Steps(0) + Steps(1),
                PushOffEvents(0) + PushOffEvents(1), MeanPushOffExtension,
                MeanExtensionRate, MeanHipRange, MeanAnkleRange,
                _lastStride, _doubleSupport, _idleTime, GetCumulativeReward());
            System.IO.File.AppendAllText(path, row + "\n");
        }
        catch (System.Exception ex) { Debug.LogWarning($"[WALKER] телеметрия: {ex.Message}"); }
    }

    /// <summary>
    /// ФАЗА ШАГА, PUSH-OFF И СТИЛЬ. Вызывается каждый шаг ДО награды Walker.
    ///
    /// ВСЁ ЗДЕСЬ — ДИФФЕРЕНЦИАЛЬНО. Прежняя версия платила за согнутое
    /// колено, за «одиночную опору» и за «настоящий шаг» В КАЖДОМ КАДРЕ,
    /// независимо от того, есть ли шаг. Суммарно до +2.4 за шаг — в разы
    /// больше награды за скорость (0.8–1.0). Политика честно выбрала
    /// статичный присед: он приносил больше, чем шаг, и не требовал
    /// отталкивания. Теперь надбавки включаются ТОЛЬКО при реальном
    /// движении вперёд и только в правильной фазе.
    ///
    /// КОНТАКТ СЧИТАЕТСЯ ПО ВЫСОТЕ СТОПЫ ОТНОСИТЕЛЬНО СТОЙКИ.
    /// OnGround() (луч 0.25 м) входит в наблюдения, менять его нельзя, но
    /// как признак фазы он слеп: считает стопу «на полу» и на высоте 15 см.
    /// Замер 1M: 0.00 переключений контакта за эпизод при колене 47.5° в
    /// «переносе» — то есть фаза по этому лучу не менялась ВООБЩЕ.
    /// </summary>
    void GaitStep(float dt, float contactRewardStable)
    {
        float lift0 = FootLift(0), lift1 = FootLift(1);

        // гистерезис: дребезг у порога не должен считаться шагом
        bool down0 = _gait[0].down ? lift0 < releaseLift : lift0 < contactLift;
        bool down1 = _gait[1].down ? lift1 < releaseLift : lift1 < contactLift;
        bool touch0 = !_gait[0].down && down0;
        bool touch1 = !_gait[1].down && down1;

        float fwdSpeed = _hipsRb != null ? _hipsRb.linearVelocity.z : 0f;

        // ГЕЙТ ДВИЖЕНИЯ: стиль платится, только если тело реально едет.
        // Без него любой стилевой компонент можно получать стоя на месте
        // (именно это и произошло с наградой за сгиб колена).
        float gate = Mathf.Clamp01(fwdSpeed / Mathf.Max(0.01f, motionGateSpeed));
        LastMotionGate = gate;

        // ДВОЙНАЯ ОПОРА. Перекат — это НЕПРЕРЫВНАЯ двойная опора, а шаг —
        // короткая (около 20% цикла). Поэтому штраф растёт со временем,
        // а не начисляется сразу: иначе он бьёт и нормальный шаг.
        if (down0 && down1 && fwdSpeed > 0.10f) _doubleSupport += dt;
        else _doubleSupport = Mathf.Max(0f, _doubleSupport - 2f * dt);

        float pushOff = 0f, flexPen = 0f, ankleRoll = 0f;
        float cheat = 0f, realStep = 0f, swing = 0f;
        float hipLow = 0f, hipGood = 0f, ankleOver = 0f, strideGood = 0f;
        float swingStepGood = 0f;
        float cadencePen = 0f, lateralPen = 0f;
        float singleSupport = (down0 != down1) ? 1f : 0f;
        float slip = 0f;

        for (int k = 0; k < 2; k++)
        {
            var g = _gait[k];
            bool down = k == 0 ? down0 : down1;
            bool otherDown = k == 0 ? down1 : down0;
            float lift = k == 0 ? lift0 : lift1;

            float knee = KneeFlexDeg(k);
            float hip = HipAngleDeg(k);
            float ankle = AnkleFlexDeg(k);

            float dKnee = g.prevKnee - knee;     // >0 = колено РАЗГИБАЕТСЯ
            float dAnkle = ankle - g.prevAnkle;

            // ========== 1. PUSH-OFF: КОЛЕНО РАЗГИБАЕТСЯ В ОПОРЕ ==========
            //
            // ПОТЕНЦИАЛЬНОЕ SHAPING (ratchet), а не плата за каждый кадр
            // разгибания. Почему так: если платить за каждое разгибание,
            // политика качает коленом в приседе и получает бесконечно
            // (замер прошлой версии: 95-160° «разгибания» за опору при
            // размахе колена 50°). Здесь платим только за НОВЫЙ максимум
            // разгибания в текущей опоре: разогнулся глубже — доплата,
            // согнулся обратно — доплата сгорает и не возвращается.
            // проекция стопы на «вперёд» таза (та же система, что у постановки)
            float relZ = (_feet[k] != null && _hips != null)
                ? Vector3.Dot(_feet[k].position - _hips.position, PelvisForward) : 0f;
            bool behind = relZ < -pushOffZone;

            if (down)
            {
                if (knee >= pushOffKneeLoadDeg) g.armed = true;
                if (knee > g.stanceMaxKnee) g.stanceMaxKnee = knee;

                // вход в зону отталкивания: от этой позы и считаем разгиб
                if (behind && !g.zoneEntered)
                {
                    g.zoneEntered = true;
                    g.zoneKnee = knee;
                    g.zoneHip = hip;
                    g.bestKneeExt = 0f;
                    g.bestHipExt = 0f;
                }

                if (behind && g.armed)
                {
                    float kExt = Mathf.Max(0f, g.zoneKnee - knee);   // колено открылось
                    float hExt = Mathf.Max(0f, hip - g.zoneHip);     // бедро разогнулось

                    // платим ТОЛЬКО за новый максимум: возврат назад ничего
                    // не даёт, повторное разгибание — тоже
                    if (kExt > g.bestKneeExt)
                    {
                        float dP = Mathf.Min(kExt, pushOffPayMaxDeg) - g.bestKneeExt;
                        if (dP > 0f) pushOff += pushOffRewardPerDeg * dP * gate;
                        g.bestKneeExt = kExt;
                    }
                    if (hExt > g.bestHipExt)
                    {
                        float dH = Mathf.Min(hExt, hipExtPayMaxDeg) - g.bestHipExt;
                        if (dH > 0f) pushOff += hipExtRewardPerDeg * dH * gate;
                        g.bestHipExt = hExt;
                    }

                    if (kExt > 0f)
                    {
                        g.extRateSum += kExt / Mathf.Max(1e-4f, dt);
                        g.extRateN++;
                    }
                }

                // ЗЕРКАЛЬНЫЙ ШТРАФ ЗА ПОДГИБ В ОПОРЕ.
                // Он больше награды (0.35 против 0.30), поэтому «качать
                // коленом в приседе» невыгодно: суммарно уходит в минус.
                // А одно настоящее разгибание на шаг (сгиб был ДО опоры,
                // в переносе) — остаётся в плюсе.
                if (knee > pushOffKneeLoadDeg && dKnee < 0f)
                    flexPen += pushOffFlexPenaltyPerDeg *
                               Mathf.Min(-dKnee, pushOffMaxFlexDegPerStep) * gate;

                // ЛОДЫЖКА ТАЩИТ ТЕЛО, А КОЛЕНО СТОИТ — это и есть перекат.
                // Штраф пропорционален: мелкая работа лодыжки на балансе
                // почти не наказывается, перекат — наказывается.
                float aMove = Mathf.Abs(dAnkle);
                if (aMove > 0.20f && Mathf.Abs(dKnee) < 0.5f * aMove)
                    ankleRoll += ankleRollPenaltyPerDeg * aMove * gate;
            }
            else
            {
                g.armed = false;             // разгибание живёт внутри опоры
                g.zoneEntered = false;
            }

            // ========== 2. ПЕРЕНОС С СОГНУТЫМ КОЛЕНОМ ==========
            // Только если стопа РЕАЛЬНО поднята И вторая стоит. Прежнее
            // условие (высота 5 см) выполнялось статичным приседом, за что
            // платились все 900 кадров эпизода.
            if (lift > swingLift && otherDown)
            {
                swing += Mathf.Clamp01(knee / Mathf.Max(1f, swingKneeTargetDeg));
                // настоящий шаг: колено или бедро работают
                if (knee >= kneeFlexMinDeg || hip >= hipFlexMinDeg) realStep += 1f;
            }

            // штраф за прямую ногу в воздухе (нога волочится)
            if (!down && knee < kneeStraightDeg) cheat += 1f;

            // пик сгиба колена в переносе — для бонуса «шаг с согнутым коленом»
            if (!down && knee > g.swingMaxKnee) g.swingMaxKnee = knee;

            // ========== 3. АМПЛИТУДЫ ЗА ШАГ ==========
            if (hip < g.hipMin) g.hipMin = hip;
            if (hip > g.hipMax) g.hipMax = hip;
            if (ankle < g.ankleMin) g.ankleMin = ankle;
            if (ankle > g.ankleMax) g.ankleMax = ankle;

            bool touch = k == 0 ? touch0 : touch1;
            if (touch)
            {
                float hipRange = Mathf.Max(0f, g.hipMax - g.hipMin);
                float ankRange = Mathf.Max(0f, g.ankleMax - g.ankleMin);
                g.lastHipRange = hipRange;
                g.lastAnkleRange = ankRange;
                g.hipRangeSum += hipRange;
                g.ankleRangeSum += ankRange;
                g.steps++;

                // первый цикл эпизода — неполный: он начинается из стойки
                if (g.steps > 1)
                {
                    // ГЕЙТ: награды за шаг платятся только при реальном
                    // движении вперёд. ЗАМЕР (200k): без гейта политика
                    // нашла идеальный чит — марш на месте: 30-40 шагов за
                    // 15 с, колено и бедро работают (33°), постановка
                    // стопы ≈ 0 см, путь 0.2-1.2 м. Все шаговые награды
                    // платились за «топтание», потому что печатались в
                    // каждом кадре, а не за перемещение тела.
                    float qg = gate;

                    // ШАГ С СОГНУТЫМ КОЛЕНОМ (ТЗ п.3): +0.2 за шаг, если
                    // колено в переносе дошло до 45° (kneeFlexMinDeg).
                    if (g.swingMaxKnee >= kneeFlexMinDeg) swingStepGood += qg;
                    g.swingMaxKnee = 0f;

                    // непрерывная шкала 0..1 от «бедро не ходит» до нормы:
                    // ступенька давала ноль градиента в середине диапазона
                    if (hipRange < hipRangeMinDeg) hipLow += 1f;
                    hipGood += qg * Mathf.Clamp01((hipRange - hipRangeMinDeg) /
                                             Mathf.Max(1f, hipRangeGoodDeg - hipRangeMinDeg));
                    if (ankRange > ankleRangeMaxDeg) ankleOver += 1f;

                    // ПОСТАНОВКА СТОПЫ ВПЕРЕДИ ТАЗА: единственный признак
                    // настоящего шага, который нельзя получить скольжением.
                    //
                    // В ЛОКАЛЬНЫХ ОСЯХ ТАЗА, а не в мировых: иначе достаточно
                    // повернуться боком, и мировая разница Z «сама» станет
                    // нужной. Плюс минус берём по pelvis.up: у этого скелета
                    // forward таза может смотреть в спину (замер: up смотрит
                    // вниз), поэтому знак «вперёд» определяется устойчиво.
                    float zNow = _hips != null ? _hips.position.z : 0f;
                    float reach = 0f, lateral = 0f;
                    if (_hips != null && _feet[k] != null)
                    {
                        Vector3 d = _feet[k].position - _hips.position;
                        // PelvisForward уже знак-скорректирован в ResetGait,
                        // повторное умножение на знак его бы отменило
                        reach = Vector3.Dot(d, PelvisForward);
                        lateral = Mathf.Abs(Vector3.Dot(d, PelvisRight));
                    }
                    _lastTouchZ = zNow;
                    _lastStride = reach;
                    float strideQ = Mathf.Clamp01((reach - strideMinMeters) /
                        Mathf.Max(0.01f, strideGoodMeters - strideMinMeters));
                    strideGood += strideQ * qg;

                    // БОКОВОЕ РАЗВЕДЕНИЕ: нельзя расширять стойку, чтобы
                    // «достать» стопой вперёд/вбок. Волна от порога: шаг
                    // наружу не запрещён, но постоянная «шпагат» — штраф.
                    if (lateral > lateralMaxMeters)
                        lateralPen += lateralPenalty * (lateral - lateralMaxMeters);

                    // КАДЕНЦИЯ: лишние шаги сверх нормы штрафуются, чтобы
                    // политика платила не за частоту, а за длину.
                    // -cadencePenalty за шаг при двукратной норме, с плавным
                    // нарастанием от нормы (ступенька дала бы дребезг).
                    _cadenceEvents++;
                    float elapsed = Mathf.Max(0.05f, _episodeTime);
                    float cadence = _cadenceEvents / elapsed;
                    LastCadence = cadence;
                    LastLateral = lateral;
                    cadencePen += cadencePenalty *
                                  Mathf.Clamp01((cadence - cadenceMaxHz) / Mathf.Max(0.1f, cadenceMaxHz));

                    // КАЧЕСТВО ШАГА. Все шаговые выплаты умножаются на него,
                    // иначе выгоднее семенить: каждый шаг платит фиксированно,
                    // а шагов в секунду можно сделать вчетверо больше.
                    _lastStrideQ = Mathf.Lerp(stepQualityFloor, 1f, strideQ);
                }

                g.hipMin = g.hipMax = hip;
                g.ankleMin = g.ankleMax = ankle;
            }

            // скольжение опоры — только по стоящим стопам
            if (down) slip = Mathf.Max(slip, FootSlipSpeed(k));

            // КОНЕЦ ОПОРЫ: фиксируем, был ли в ней настоящий толчок.
            if (g.down && !down)
            {
                // Инкременты уже выплачены по ходу опоры. Здесь только
                // учёт: состоялся ли толчок (для замера и отчёта).
                if (g.bestKneeExt > 0f) g.pushOffDeg += g.bestKneeExt;
                g.stanceNetExt = Mathf.Max(0f, g.stanceMaxKnee - knee);

                if (g.bestKneeExt >= pushOffMinExtDeg)
                {
                    g.pushOffEvents++;
                    _stanceExtSum += g.bestKneeExt;
                    _stanceExtN++;
                }
                g.stanceMaxKnee = knee;
                g.zoneKnee = knee;
                g.zoneHip = hip;
                g.bestKneeExt = 0f;
                g.bestHipExt = 0f;
                g.zoneEntered = false;
            }

            g.prevKnee = knee;
            g.prevHip = hip;
            g.prevAnkle = ankle;
            g.down = down;
        }

        // ================== ПРИМЕНЕНИЕ ==================
        LastPushOff = pushOff;
        LastFlexPenalty = flexPen;
        LastAnkleRoll = ankleRoll;
        LastHipGood = hipGood;
        LastAnkleOver = ankleOver;
        LastSwingKnee = swing;
        LastCheat = cheat;
        LastRealStep = realStep;
        LastSlip = slip;

        // ВСЕ ШАГОВЫЕ ВЫПЛАТЫ ВЗВЕШИВАЮТСЯ ДЛИНОЙ ШАГА (q).
        float q = _lastStrideQ;
        AddReward(pushOff * q);
        AddReward(-flexPen);
        AddReward(-ankleRoll);
        AddReward(-ankleCheatPenalty * cheat * gate);
        AddReward(realStepReward * realStep * gate * q);
        AddReward(singleSupportReward * singleSupport * gate * q);
        AddReward(swingKneeReward * swing * gate * q);
        AddReward(hipRangeGoodReward * hipGood * q);
        AddReward(-hipRangeLowPenalty * hipLow);
        AddReward(-ankleRangePenalty * ankleOver);
        AddReward(-cadencePen);
        AddReward(-lateralPen);
        AddReward(strideReward * strideGood);
        AddReward(0.2f * swingStepGood);   // ТЗ п.3: шаг с согнутым коленом
        LastStrideGood = strideGood;

        // контакт: только одиночная опора и только при движении
        AddReward(contactRewardStable * singleSupport * gate * q);

        // СЦЕПЛЕНИЕ: опорная стопа стоит (не едет), а тело движется вперёд.
        // При перекате/скольжении стопа едет — награда гаснет.
        float gripQ = 1f - Mathf.Clamp01((slip - gripSlipMin) /
                                         Mathf.Max(0.01f, gripSlipMax - gripSlipMin));
        AddReward(gripReward * singleSupport * gripQ * gate);

        // перекат: длинная двойная опора при движении
        if (_doubleSupport > creepMinSeconds)
        {
            float ramp = Mathf.Clamp01((_doubleSupport - creepMinSeconds) /
                                       Mathf.Max(0.05f, creepRampSeconds));
            AddReward(-creepPenalty * 0.4f * ramp * gate);
        }

        if (slip > slipThreshold)
            AddReward(-slipPenalty * (slip - slipThreshold) * gate);
    }

    float CapFwd(int i)
    {
        switch (i)
        {
            case 0: case 1: return hipFwdDeg;
            case 2: case 3: return kneeFwdDeg;
            case 4: case 5: return ankleFwdDeg;
            default: return torsoFwdDeg;
        }
    }

    /// <summary>Средняя скорость по всем телам — как GetAvgVelocity в Walker.</summary>
    public Vector3 AvgVelocity()
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        for (int i = 0; i < _partRb.Length; i++)
        {
            if (_partRb[i] == null) continue;
            sum += _partRb[i].linearVelocity;
            n++;
        }
        return n > 0 ? sum / n : Vector3.zero;
    }

    /// <summary>
    /// Точная формула Walker: (1 - (d/vmax)^2)^2.
    /// При d=0 даёт 1, при d=vmax даёт 0. Не гипербола, а сигмоидная
    /// кривая спада — это важно, чтобы «далеко от цели» не приносило
    /// почти столько же, сколько «рядом».
    /// </summary>
    float MatchVelocity(Vector3 goal, Vector3 actual)
    {
        float vmax = Mathf.Max(0.1f, maxWalkingSpeed);
        float d = Mathf.Clamp(Vector3.Distance(actual, goal), 0f, vmax);
        float x = d / vmax;
        return Mathf.Pow(1f - x * x, 2f);
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var c = actionsOut.ContinuousActions;
        for (int i = 0; i < c.Length; i++) c[i] = 0f;
    }
}
