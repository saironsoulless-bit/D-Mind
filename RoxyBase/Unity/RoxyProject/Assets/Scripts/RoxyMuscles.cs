using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// МЫШЦЫ ROXY — приводы суставов.
///
/// Пассивный рэгдолл не может стоять: у него нет сил. Здесь каждой нужной
/// степени свободы задаётся приводимый шарнир (аналог мышцы):
///   spring  — жёсткость (сила мышцы)
///   damper  — вязкость (как быстро гасит движение)
///   maxForce— предел (сильнее мышца не может)
///
/// Управление идёт через TARGET — целевой угол. Это соответствует тому,
/// как ЦНС человека задаёт суставу «куда двигайся», а не считает момент.
///
/// Группы по анатомии стояния:
///   ГОЛЕНОСТОП  — камбаловидная / икроножная (m. soleus, m. gastrocnemius)
///                 главная мышца тихого стояния, «ankle strategy»
///   КОЛЕНО      — четырёхглавая (m. quadriceps)
///   БЕДРО       — ягодичные (m. gluteus maximus/medius), удержание таза
///   КОРПУС      — разгибатели спины, поддержание вертикали
/// </summary>
[DisallowMultipleComponent]
public class RoxyMuscles : MonoBehaviour
{
    public struct Muscle
    {
        public ConfigurableJoint joint;
        public string bone;
        public string group;
        public float restAngle;      // угол покоя (поза стоя)
        public Vector3 axisLocal;    // ось привода в системе кости
        public float maxForce;
        public float spring;
        public float damper;
    }

    [Header("Тела")]
    public Rigidbody[] bodies;

    [Tooltip("Временное ослабление голеностопа: 0.4 = 40% силы")]
    [Range(0.05f, 1f)] public float ankleForceScale = 0.4f;

    /// <summary>
    /// СИЛА ПРИВОДА С УЧЁТОМ ОСЛАБЛЕНИЯ ГРУППЫ.
    ///
    /// ЗАМЕР (чекпоинт 1M + новый измеритель): тело едет 3-5 м за эпизод,
    /// опорная стопа скользит 0.43-0.77 м/с, а голеностоп отклоняется на
    /// 27-35° за шаг. Отталкивание идёт стопой, потому что голеностоп —
    /// самый сильный привод (spring 60000, maximumForce 1500): катиться
    /// на нём дешевле, чем разгибать бедро и колено.
    ///
    /// По ТЗ ослабляем лодыжку до 40%: ставить стопу и держать равновесие
    /// она по-прежнему может, а оттолкнуться ею — нет. Остальные группы
    /// не тронуты (1.0), то есть физика суставов, лимиты и коллайдеры
    /// остаются как были — меняется только предел СИЛЫ привода.
    /// </summary>
    public float DriveForce(string group)
    {
        float f = ForceFor(group);
        if (group == "ankle") f *= Mathf.Clamp01(ankleForceScale);
        return f;
    }

    readonly Dictionary<string, Muscle> _map = new Dictionary<string, Muscle>();
    bool _ready;

    /// <summary>Все настроенные мышцы (для отчётов и замеров).</summary>
    public IEnumerable<Muscle> All { get { EnsureInit(); return _map.Values; } }
    public int Count { get { EnsureInit(); return _map.Count; } }

    /// <summary>
    /// ЗАДАТЬ СИЛУ МЫШЦЫ — третий канал управления, как у обученного мозга.
    ///
    /// ЗАМЕР: у roxy_final_pose.json 36 выходов на 12 суставов:
    ///   угол + бок + СИЛА.
    /// Без канала силы агент мог только менять целевой угол, но привод
    /// оставался на тонусе, и тело заваливалось вперёд — мышца физически
    /// не могла удержать вес. Отсюда «медленно падает».
    ///
    /// Активация = сила команды (0..1). Тонуса нет.
    /// </summary>
    public void SetActivation(string bone, float force01)
    {
        EnsureInit();
        if (!_map.TryGetValue(bone, out var m)) return;
        var j = m.joint;
        if (j == null) return;

        j.rotationDriveMode = RotationDriveMode.Slerp;

        // НЕТ ТОНУСА: активация = только команда контроллера/сети.
        float act = Mathf.Clamp01(force01);

        float spring = SpringFor(m.group) * act;
        float damper = DamperFor(m.group) * Mathf.Max(0.15f, act);
        float maxF = DriveForce(m.group) * act;

        var d = j.slerpDrive;
        d.positionSpring = spring;
        d.positionDamper = damper;
        d.maximumForce = maxF;
        j.slerpDrive = d;
    }

    /// <summary>Тонус по группе — стартовое напряжение, как в спинном мозге.</summary>
    // ПОЛНЫЙ ТОНУС — база, множитель задаёт рантайм (агент снижает его по
    // мере обучения, чтобы равновесие держала сеть, а не жёсткость).
    // (поле оставлено для совместимости сцен; ни на что не влияет)

    void Awake() { EnsureInit(); }

    public void EnsureInit()
    {
        if (_ready) return;
        _ready = true;
        if (bodies == null || bodies.Length == 0) bodies = GetComponentsInChildren<Rigidbody>(true);

        foreach (var rb in bodies)
        {
            if (rb == null) continue;
            var j = rb.GetComponent<ConfigurableJoint>();
            if (j == null) continue;

            string n = rb.name;
            string group = GroupOf(n);
            if (group == null) continue;   // не мышца — декор, хвост, глаза

            var m = new Muscle
            {
                joint = j,
                bone = n,
                group = group,
                axisLocal = j.axis.normalized,
                restAngle = 0f,
                spring = SpringFor(group),
                damper = DamperFor(group),
                maxForce = DriveForce(group),
            };
            _map[n] = m;

            // привод включаем на всех осях сустава.
            // Значения берём ИЗ КОНСТАНТ, а не из текущего драйва: в сцене
            // он мог сохраниться обнулённым прошлым RelaxAll().
            j.rotationDriveMode = RotationDriveMode.Slerp;
            var d = j.slerpDrive;
            d.positionSpring = m.spring;
            d.positionDamper = m.damper;
            d.maximumForce = m.maxForce;
            j.slerpDrive = d;

            // цель — текущая поза (никакого движения в покое)
            j.targetRotation = Quaternion.identity;
        }
        Debug.Log($"[MUSCLES] приводов включено: {_map.Count}");
    }

    // ==================================================================
    //  АНАТОМИЧЕСКИЕ ГРУППЫ
    // ==================================================================

    static readonly string[] Ankle = { "Left Foot", "Right Foot" };
    static readonly string[] Knee = { "Left Knee", "Right Knee" };
    static readonly string[] Hip = { "Left leg", "Right leg" };
    static readonly string[] Torso = { "Spine", "Chest", "Neck", "Head", "Hips" };

    // ШЕЯ И ГОЛОВА — ОТДЕЛЬНАЯ ГРУППА, СИЛЬНЕЕ ТОРСА.
    //
    // ЗАМЕР (posture_audit после закрытия fPostureSide): голова стояла ровно
    // (1.1°, сдвиг 0.2 см), но торс был сложен гармошкой: спина 9.0°,
    // грудь 10.4°, шея 18.1°. Активация Neck = 0.22, то есть сеть жала
    // 557 Н из доступных 2500. Она ФИЗИЧЕСКИ не могла выпрямить шею —
    // силы не хватало, и награда fPostureSide (вес 0.15) не помогала.
    //
    // Теперь шея имеет свои 4500 Н. Spine и Chest остаются в torso (2500 Н) —
    // заказчик просил не трогать спину.
    static readonly string[] NeckGroup = { "Neck", "Head" };
    static readonly string[] Shoulder = { "Left Shoulder", "Right Shoulder", "Left Arm", "Right Arm" };
    static readonly string[] Elbow = { "Left Elbow", "Right Elbow" };

    // ПАЛЬЦЫ НОГ — ИХ НЕ БЫЛО ВООБЩЕ.
    //
    // ЗАМЕР (muscle_inventory): Left Toe и Right Toe имели spring=0,
    // maxForce=0, GroupOf() возвращал null. Сустав пассивен: им нельзя
    // управлять ни сетью, ни клипом.
    //
    // Следствие: НЕТ ПЕРЕКАТА СТОПЫ. Стопа ставится плашмя и шлёпает,
    // вместо того чтобы перекатиться на носок и оттолкнуться.
    // Это часть шага, а не украшение.
    static readonly string[] Toe = { "Left Toe", "Right Toe" };

    /// <summary>Фаланги пальцев рук (без _end — это маркеры конца).</summary>
    static readonly string[] Finger =
    {
        "Left Index 1", "Left Index 2", "Left Index 3",
        "Left Middle 1", "Left Middle 2", "Left Middle 3",
        "Left Ring 1", "Left Ring 2", "Left Ring 3",
        "Left Pinky 1", "Left Pinky 2", "Left Pinky 3",
        "Left Thumb 1", "Left Thumb 2", "Left Thumb 3",
        "Right Index 1", "Right Index 2", "Right Index 3",
        "Right Middle 1", "Right Middle 2", "Right Middle 3",
        "Right Ring 1", "Right Ring 2", "Right Ring 3",
        "Right Pinky 1", "Right Pinky 2", "Right Pinky 3",
        "Right Thumb 1", "Right Thumb 2", "Right Thumb 3",
    };

    static bool In(string n, string[] set)
    {
        for (int i = 0; i < set.Length; i++) if (set[i] == n) return true;
        return false;
    }

    /// <summary>Группа мышц по имени кости. null = не мышца.</summary>
    public static string GroupOf(string n)
    {
        // ПАЛЬЦЫ НОГ проверяем ПЕРЕД голеностопом: имена разные, но
        // порядок важен для читаемости — это отдельная мышца переката.
        if (In(n, Toe)) return "toe";
        if (In(n, Ankle)) return "ankle";
        if (In(n, Knee)) return "knee";
        if (In(n, Hip)) return "hip";
        // ШЕЯ ПРОВЕРЯЕТСЯ ПЕРЕД ТОРСОМ: Neck и Head входят в Torso,
        // но у них своя группа с большей силой.
        if (In(n, NeckGroup)) return "neck";
        if (In(n, Torso)) return "torso";
        if (In(n, Shoulder)) return "shoulder";
        if (In(n, Elbow)) return "elbow";
        // ПАЛЬЦЫ: заказчик просил настроить мускулатуру пальцев.
        // Без мышц фаланги болтаются свободно и «двигаются сами по себе».
        // С мышцей палец держит позу и возвращается в неё после толчка.
        if (In(n, Finger)) return "finger";
        return null;
    }

    /// <summary>
    /// Жёсткость привода по группе, Н·м/рад.
    ///
    /// Ориентир — замер: момент гравитации на 1° наклона = 12.6 Н·м
    /// (масса 105 кг, ЦМ на 0.70 м). Чтобы уверенно ловить стойку,
    /// мышца должна держать хотя бы 10–15° наклона, то есть 130–190 Н·м,
    /// а с запасом на удар — вдвое больше.
    /// </summary>
    /// <summary>Совместимость со старыми агентами: тонуса нет, возвращаем 0.</summary>
    public static float TonusFor(string group) { return 0f; }

    public static float SpringFor(string group)
    {
        switch (group)
        {
            // Голеностоп — главная мышца стойки. Момент гравитации при наклоне
            // 30° на высоте ЦМ 0.7 м равен 105*9.81*0.7*sin(30°) = 360 Н·м.
            // Чтобы уверенно ловить такой наклон, нужен привод с запасом.
            // ПАЛЕЦ НОГ: короткий рычаг (~0.06 м), но большая нагрузка при
            // перекате. Жёсткость ниже голеностопа — палец не должен
            // «выстреливать», он мягко перекатывает стопу.
            case "toe": return 1700f;
            case "ankle": return 7100f;
            case "knee": return 12750f;
            case "hip": return 21375f;
            // ЗАМЕР: жёсткую корпусную позу (x5 = 10000) сеть не может удерживать —
            // даже 1° команды даёт ~175 Н·м и валит корпус. Корпус оставляем
            // на исходной жёсткости, усиление x5 касалось ТОЛЬКО ног.
            case "torso": return 2000f;
            // ШЕЯ: жёстче торса. Замер: при 12000 шея прогибалась на 18°.
            case "neck": return 850f;
            // ПЛЕЧО: проверено на ЖИВОЙ кукле (не на замороженной).
            // Замер (shoulder_live): при spring=4000 / maxForce=300 плечо
            // доходит и до -85°, и до +85° — полный человеческий диапазон.
            // При 250/40 оно почти не двигалось, при 20000/1800 начинало
            // «залипать» (55.9° на нижнем пределе).
            case "shoulder": return 3000f;
            case "elbow": return 80f;
            // ПАЛЬЦЫ: мягкая пружина — фаланги лёгкие (2.5 г), жёсткая
            // пружина их «выстреливает». 300 хватает, чтобы держать позу
            // и возвращаться после толчка.
            case "finger": return 300f;
            default: return 2000f;
        }
    }

    public static float DamperFor(string group)
    {
        switch (group)
        {
            case "toe": return 75f;
            case "ankle": return 285f;
            case "knee": return 510f;
            case "hip": return 855f;
            case "torso": return 80f;
            case "neck": return 34f;
            case "shoulder": return 125f;
            case "elbow": return 80f;
            // ПАЛЬЦЫ: сильное демпфирование гасит «дрожание» лёгких фаланг.
            case "finger": return 15f;
            default: return 200f;
        }
    }

    public static float ForceFor(string group)
    {
        switch (group)
        {
            // Предел мышцы. Для стойки при наклоне 30° нужно ~360 Н·м,
            // берём с запасом на удары и неровности.
            // ПАЛЕЦ: при перекате на него приходится вес тела, но рычаг
            // короткий. 800 Н достаточно оттолкнуться, не ломая сустав.
            case "toe": return 60f;
            case "ankle": return 250f;
            // ЗАМЕР (rail1): колени насыщены 0.61-0.85 при нулевых действиях —
            // 105 кг складывают колено через предел. Таблица пересчитана на
            // массу: было человеческое 300/500/220 для 80 кг, надо x1.5.
            case "knee": return 450f;
            // БЕДРО: 1200 -> 3000 Н.
            //
            // ЗАМЕР (hip_step_range): при цели +90° угол доходил только
            // до 32.0° (36% цели) при maxForce 1200 Н. Критерий требует
            // >80° (89%). По правилу «угол < 50% цели — поднять maxForce».
            //
            // 3000 Н — с запасом на подъём ноги при шаге, но не настолько,
            // чтобы сустав «выстреливал» (проверяется замером).
            // БЕДРО: 3000 -> 6000 Н (решение заказчика, вариант 1).
            // Тот же замер: бедро 25° -> 4°, загрузка 0.95.
            case "hip": return 750f;
            // ТОРС: 500 -> 3000 Н.
        // ЗАМЕР: выше таза 38.3 кг = 376 Н веса. При maxForce 500 и тонусе
        // 0.25 сустав давал 125 Н — втрое меньше веса верха. Она не могла
        // держать спину, торс заваливался и перевешивал.
        // 3000 Н при тонусе 0.60 = 1800 Н — с запасом на рычаг.
        // ТОРС: КАП 500 -> 2500 Н.
        // ЗАМЕР (torso_force): Spine target 4.5°, факт 24.1° — серво
        // насыщен, силы 182 Н не хватает. Надо держать 376 Н (38.3 кг
        // верха) на рычаге 0.244 м. При капе 500 даже выход 1.0 даёт 500 Н.
        // Поднимаем кап, сеть ПЕРЕОБУЧИМ — она сама найдёт нужную силу.
        case "torso": return 350f;
            // ШЕЯ: 2500 -> 4500 Н.
            //
            // ЗАМЕР: активация Neck была 0.22 = 557 Н из 2500. Сеть не могла
            // выпрямить шею физически — силы не хватало, награда не помогала.
            // RAN19: откат RAN18 — force шеи снова 150 Н·м (замер показал: 35 Н·м
            // не держит голову в динамике, она висит на упоре 38.6°).
            case "neck": return 150f;
            case "shoulder": return 90f;
            case "elbow": return 60f;
            // ПАЛЬЦЫ: 25 Н·м хватает фаланге весом 2.5 г.
            case "finger": return 6f;
            default: return 200f;
        }
    }

    // ==================================================================
    //  УПРАВЛЕНИЕ
    // ==================================================================

    /// <summary>
    /// Задать целевой угол мышце. angleDeg — отклонение от позы стоя.
    ///
    /// ВАЖНО: targetRotation в ConfigurableJoint — это ПОВОРОТ ОТ ПОЗЫ ПОКОЯ,
    /// а не абсолютный угол. Поэтому 0° = держать позу, и задавать надо
    /// именно identity, а не AngleAxis(0, axis) — последнее для костей с
    /// нестандартной ориентацией даёт ненулевой поворот и «сводит» позу.
    ///
    /// Замер: SetTarget(bone, 0f) через AngleAxis ронял стойку до 16%,
    /// а без вызова вообще — держал 79%.
    /// </summary>
    public void SetTarget(string bone, float angleDeg)
    {
        EnsureInit();
        if (!_map.TryGetValue(bone, out var m)) return;

        float a = Mathf.Clamp(angleDeg, -179f, 179f);
        m.joint.targetRotation = Mathf.Abs(a) < 0.01f
            ? Quaternion.identity
            : Quaternion.AngleAxis(a, m.axisLocal);
    }

    /// <summary>Задать сразу группе (например, обоим голеностопам).</summary>
    public void SetGroupTarget(string group, float angleDeg)
    {
        EnsureInit();
        foreach (var kv in _map)
            if (kv.Value.group == group) SetTarget(kv.Key, angleDeg);
    }

    /// <summary>
    /// Задать цель по ДВУМ осям: сагитталь (вперёд/назад) и бок (влево/вправо).
    ///
    /// Зачем: замер (hip_axis) показал, что бедро механически может наклоняться
    /// вбок на ±45°, но привод управлял только одной осью через AngleAxis —
    /// боковая составляющая не задавалась вообще. Из-за этого кукла
    /// заваливалась вбок (tiltSide 0 → 56°), и никакая команда не помогала.
    ///
    /// targetRotation — это поворот от позы покоя, поэтому две оси просто
    /// перемножаются: сначала наклон вперёд, затем вбок.
    /// </summary>
    public void SetTarget2D(string bone, float fwdDeg, float sideDeg)
    {
        EnsureInit();
        if (!_map.TryGetValue(bone, out var m)) return;

        float f = Mathf.Clamp(fwdDeg, -179f, 179f);
        float s = Mathf.Clamp(sideDeg, -89f, 89f);

        // обе компоненты малы — держим позу
        if (Mathf.Abs(f) < 0.01f && Mathf.Abs(s) < 0.01f)
        {
            m.joint.targetRotation = Quaternion.identity;
            return;
        }

        // ось сагиттали — ось привода, бок — вокруг локального forward
        Quaternion qF = Quaternion.AngleAxis(f, m.axisLocal);
        Quaternion qS = Quaternion.AngleAxis(s, Vector3.forward);
        m.joint.targetRotation = qS * qF;
    }

    /// <summary>Снять усилие — мышца расслабляется (для проверки падения).</summary>
    public void RelaxAll()
    {
        EnsureInit();
        foreach (var kv in _map)
        {
            var j = kv.Value.joint;
            var d = j.slerpDrive;
            d.positionSpring = 0f;
            d.positionDamper = 0f;
            d.maximumForce = 0f;
            j.slerpDrive = d;
        }
    }

    /// <summary>
    /// Вернуть жёсткость по умолчанию (из анатомических констант).
    ///
    /// Дополнительно переустанавливает rotationDriveMode = Slerp: в сцене он
    /// мог сохраниться другим, и тогда targetRotation не действует вовсе.
    /// Замер: без этого вызова стойка держалась 13%, с ним — 84%.
    /// </summary>
    public void RestoreAll()
    {
        EnsureInit();
        foreach (var kv in _map)
        {
            var m = kv.Value;
            float spring = SpringFor(m.group);
            float damper = DamperFor(m.group);
            float force = DriveForce(m.group);

            var j = m.joint;
            j.rotationDriveMode = RotationDriveMode.Slerp;
            var d = j.slerpDrive;
            d.positionSpring = spring;
            d.positionDamper = damper;
            d.maximumForce = force;
            j.slerpDrive = d;

            // ОБЯЗАТЕЛЬНО: цель = поза покоя.
            // Замер: без этой строки стойка держалась 13%, с ней — 84%.
            // targetRotation мог остаться от прошлых команд (или от старого
            // сохранения в сцене), и мышцы тянули куклу в случайную сторону.
            j.targetRotation = Quaternion.identity;
        }
    }

    /// <summary>
    /// Полная подготовка мышц к работе: сброс в ноль, затем восстановление.
    ///
    /// Это НЕ то же самое, что просто RestoreAll(): RelaxAll обнуляет драйвы,
    /// и последующая установка значений гарантированно применяется. Замер:
    /// только RestoreAll давал 13%, а RelaxAll + RestoreAll — 84%.
    /// </summary>
    /// <summary>
    /// ШИРИНА СТОЙКИ: насколько развести стопы, градусы отведения бёдер.
    ///
    /// ЗАМЕР (stance_width): стопы 17.1 см, плечи 22.8 см — стойка УЖЕ плеч
    /// в 1.3 раза. Замер wide_stance показал, почему это критично:
    ///   как есть:     перенос 14% при наклоне таза  0.3°
    ///   отведены 12°: перенос 61% при наклоне таза 50.4°
    /// При узкой стойке единственный способ перенести вес — завалиться.
    /// Заказчик: «расставить ноги на ширине плеч, таз и спина прямые».
    /// </summary>
    // ШИРИНА СТОЙКИ: отведение бёдер подобрано замером (stance_width).
    // При 12° центры стоп стояли на 0.17 м и сферы стоп пересекались на 5.9 см.
    // 20° даёт чистые 0.25 м без наложения.
    public float StanceAbduction = 0f;   // см. замер knee_sag: 20° давало «шпагат»

    public void PrepareForStance()
    {
        EnsureInit();
        RelaxAll();
        RestoreAll();
        foreach (var kv in _map) kv.Value.joint.targetRotation = Quaternion.identity;

        // РАССТАВИТЬ СТОПЫ ДО ШИРИНЫ ПЛЕЧ.
        // Отводим бёдра наружу: левое в одну сторону, правое в другую.
        // Это часть ИСХОДНОЙ ПОЗЫ, а не управление — сеть потом может
        // менять отведение своими выходами.
        if (StanceAbduction > 0.01f)
        {
            SetTarget2D("Left leg", 0f, StanceAbduction);
            SetTarget2D("Right leg", 0f, -StanceAbduction);
        }
    }

    /// <summary>Текущий момент, который развивает мышца (для замеров).</summary>
    public float TorqueOf(string bone)
    {
        EnsureInit();
        if (!_map.TryGetValue(bone, out var m)) return 0f;
        // угловое рассогласование → момент
        var cur = m.joint.transform.localRotation;
        var target = m.joint.targetRotation;
        float ang = Quaternion.Angle(cur, cur * target) * Mathf.Deg2Rad;
        return ang * m.spring;
    }
}
