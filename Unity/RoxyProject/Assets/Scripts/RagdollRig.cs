using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// РЭГДОЛЛ-КУКЛА ROXY — рантайм-управление.
///
/// Фиксатор: пока включён — все тела kinematic, кукла стоит неподвижно.
/// Снятие фиксатора — кукла падает под гравитацией.
/// Метатель шаров: спавн на сфере 2–3 м вокруг таза, полёт в случайную кость,
/// масса 0.5–7 кг.
///
/// Управление:
///   Space / F — снять/поставить фиксатор
///   T         — бросить один шар
///   R         — авто-обстрел вкл/выкл
///   C         — сбросить куклу в стартовую позу
///   Esc       — выход
/// </summary>
[DisallowMultipleComponent]
public class RagdollRig : MonoBehaviour
{
    [Header("Тела")]
    public Rigidbody[] bodies;
    public ConfigurableJoint[] joints;
    public Transform[] bones;
    public Transform pelvis;

    [Header("Фиксатор")]
    public bool frozen = true;

    [Header("Шары")]
    public float ballMinMass = 0.5f;
    public float ballMaxMass = 7f;
    public float spawnRadiusMin = 2f;
    public float spawnRadiusMax = 3f;
    public float ballSpeed = 12f;
    public int maxBalls = 40;

    [Header("Отладка")]
    public bool showHud = true;

    // ---- внутреннее ----
    struct BoneState { public Vector3 localPos; public Quaternion localRot; }
    BoneState[] _startPose;
    Rigidbody _pelvisBody;
    readonly List<GameObject> _balls = new List<GameObject>();
    readonly List<Transform> _targets = new List<Transform>();
    int _thrown;
    int _ignoredPairs;
    float _fpsAcc;
    int _fpsFrames;
    float _fps;

    // авто-демонстрация для проверки собранного плеера без участия человека
    bool _demo;
    float _demoT;
    float _diagT;
    float _phaseT;
    int _demoStep;
    string _shotDir;

    /// <summary>Режим проверки: включается ключом -autodemo в командной строке.</summary>
    public void EnableAutoDemo(string shotDir)
    {
        _demo = true;
        _demoT = 0f;
        _demoStep = 0;
        _shotDir = shotDir;
        EnsureInit();
    }

    void Awake() { EnsureInit(); }

    bool _inited;

    /// <summary>
    /// Инициализация. Вызывается из Awake, но также лениво — компонент может быть
    /// добавлен из редакторного скрипта, где Awake не выполняется.
    /// </summary>
    public void EnsureInit()
    {
        if (_inited) return;
        _inited = true;

        if (bodies == null || bodies.Length == 0) bodies = GetComponentsInChildren<Rigidbody>(true);
        if (joints == null || joints.Length == 0) joints = GetComponentsInChildren<ConfigurableJoint>(true);

        if (bones == null || bones.Length == 0)
        {
            var list = new List<Transform>();
            foreach (var b in bodies) if (b != null) list.Add(b.transform);
            bones = list.ToArray();
        }
        if (pelvis == null && bodies != null && bodies.Length > 0) pelvis = bodies[0].transform;

        _pelvisBody = pelvis != null ? pelvis.GetComponent<Rigidbody>() : null;

        // стартовая поза для сброса
        _startPose = new BoneState[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            _startPose[i] = new BoneState { localPos = bones[i].localPosition, localRot = bones[i].localRotation };

        BuildTargetList();
        BuildIgnorePairs();

        // ОПТИМИЗАЦИЯ РЕШАТЕЛЯ ПОД 160 ТЕЛ.
        //
        // ЗАМЕР (chain_probe): при 12 итерациях жёстко заблокированная
        // цепочка НЕ ДЕРЖИТ ВЕС — таз уезжает на 247% высоты и кукла падает
        // (наклон 34.7°, ЦМ-ошибка 58.9 см). При 50/20 та же цепочка стоит
        // ровно 100% с наклоном 0.4° и ЦМ-ошибкой 1.3 см.
        //
        // То есть все прежние «падения» были не от плохого баланса, а от
        // того, что решатель не успевал разрешить 159 шарниров и цепочка
        // проседала под весом. 12 итераций — значение по умолчанию для
        // обычных рэгдоллов на 20-30 тел; для 160 нужно больше.
        Physics.defaultSolverIterations = 50;
        Physics.defaultSolverVelocityIterations = 20;

        // ВАЖНО: у тел в СЦЕНЕ сохранено своё solverIterations = 12, и оно
        // ПЕРЕБИВАЕТ глобальное значение. Замер (mode_probe): при default=50
        // у всех 160 тел всё равно оставалось 12, и стойка не держалась.
        // Поэтому задаём итерации каждому телу явно.
        foreach (var rb in bodies)
        {
            if (rb == null) continue;
            rb.solverIterations = 50;
            rb.solverVelocityIterations = 20;
        }

        // ДЕМПФИРОВАНИЕ МЕЛКИХ КОСТЕЙ — ОТМЕНЕНО.
        // Замер (regress): с ним стойка падала до 24%, без него — 101%.
        // Повышенное угловое демпфирование у пальцев/хвоста/волос ломало
        // общую динамику цепочки. Дрожание пальцев лечится отключением их
        // коллайдеров (см. DisableFingerColliders), а не демпфированием.

        DisableFingerColliders();

        // Стопы должны честно стоять на подошве: без запаса контакта мелкие
        // коллайдеры «проваливаются» в пол на сантиметр и обучение стоянию
        // будет опираться на неверную точку опоры.
        Physics.defaultContactOffset = 0.008f;

        // ВАЖНО: режим симуляции НЕ трогаем здесь.
        // Раньше тут принудительно ставился FixedUpdate — из-за этого замеры
        // в batchmode (где нужен ручной шаг SimulationMode.Script) не двигали
        // физику вообще: Physics.Simulate() молча ничего не делал, и приводы
        // выглядели «неработающими».
        // В обычной игре FixedUpdate выставляется один раз при загрузке сцены
        // в RagdollBootstrap, а не в инициализации.

        SetFrozen(frozen);
    }

    void BuildTargetList()
    {
        _targets.Clear();
        string[] good =
        {
            "Head", "Chest", "Hips", "Jaw",
            "Left Arm", "Right Arm", "Left Elbow", "Right Elbow",
            "Left Hand", "Right Hand",
            "Left leg", "Right leg", "Left Knee", "Right Knee",
            "Left Foot", "Right Foot",
            "Tail 1", "Tail 2", "Tail 3", "Tail 4", "Tail 5",
            "Left Ear", "Right Ear",
        };
        var map = new Dictionary<string, Transform>();
        foreach (var b in bones) if (b != null && !map.ContainsKey(b.name)) map[b.name] = b;
        foreach (var g in good) if (map.TryGetValue(g, out var t)) _targets.Add(t);
        if (_targets.Count == 0)
            foreach (var b in bones) if (b != null) _targets.Add(b);
    }

    /// <summary>
    /// Список пар коллайдеров, которым разрешено НЕ сталкиваться.
    ///
    /// Самоколлизии включены, иначе рука проходит сквозь торс. Но часть пар
    /// обязана их игнорировать, иначе шарниры воюют с решателем и куклу рвёт:
    ///
    ///   1. СОСЕДИ ПО ЦЕПОЧКЕ (родитель, ребёнок, брат, дед/внук) — их капсулы
    ///      всегда стыкуются в точке сустава.
    ///   2. ПАРЫ, ПЕРЕКРЫВАЮЩИЕСЯ УЖЕ В СТАРТОВОЙ ПОЗЕ — физика не может их
    ///      развести, потому что они «вложены» изначально (глаз внутри века,
    ///      jiggle-кость внутри родителя, наплечник в плече). Любая попытка
    ///      растащить их даёт вечное дрожание, поэтому такие пары отключаются.
    ///
    /// Всё остальное сталкивается: рука в торсе, нога в ноге — уже нет.
    /// </summary>
    void BuildIgnorePairs()
    {
        if (bodies == null || bodies.Length == 0) return;

        var byTransform = new Dictionary<Transform, Collider>();
        foreach (var rb in bodies)
        {
            if (rb == null) continue;
            var c = rb.GetComponent<Collider>();
            if (c != null) byTransform[rb.transform] = c;
        }

        int byChain = 0, byOverlap = 0, byInternal = 0;
        var list = new List<Transform>(byTransform.Keys);
        for (int i = 0; i < list.Count; i++)
        {
            for (int j = i + 1; j < list.Count; j++)
            {
                var a = list[i];
                var b = list[j];
                var ca = byTransform[a];
                var cb = byTransform[b];

                if (MustIgnoreByChain(a, b))
                {
                    Physics.IgnoreCollision(ca, cb, true);
                    _ignorePairs.Add((ca, cb));
                    byChain++;
                    continue;
                }

                // Внутренняя механика (jiggle-цепочки) лежит ВНУТРИ тела.
                // Её коллайдер не должен сталкиваться ни с чем — иначе она
                // вечно пересекается с ближайшей костью и только дрожит.
                if (IsInternal(a.name) || IsInternal(b.name))
                {
                    Physics.IgnoreCollision(ca, cb, true);
                    _ignorePairs.Add((ca, cb));
                    byInternal++;
                    continue;
                }

                // перекрываются в стартовой позе — развести нельзя
                if (Physics.ComputePenetration(ca, a.position, a.rotation, cb, b.position, b.rotation,
                                               out _, out float pen) && pen > 0.0005f)
                {
                    Physics.IgnoreCollision(ca, cb, true);
                    _ignorePairs.Add((ca, cb));
                    byOverlap++;
                }
            }
        }
        _ignoredPairs = byChain + byOverlap + byInternal;
        _ignoredSet = new HashSet<(Collider, Collider)>();
        foreach (var kv in _ignorePairs)
        {
            var (ca, cb) = kv;
            _ignoredSet.Add(Key(ca, cb));
        }
        Debug.Log($"[RAGDOLL] самоколлизии включены; игнорируется пар: {_ignoredPairs} " +
                  $"(цепочка {byChain}, внутренние {byInternal}, вложены в старте {byOverlap})");
    }

    /// <summary>Внутренняя механика и «мягкие» части: jiggle, наплечники, декор.</summary>
    static bool IsInternal(string n)
    {
        if (n.Contains("Jiggle")) return true;
        if (n.Contains("ShoulderPad")) return true;
        if (n.Contains("Ear Ring") || n.Contains("Earing")) return true;
        // хвост и волосы — мягкие придатки: их коллайдеры 3–4 см постоянно
        // оказываются внутри бедра и плеча и дают ложное «проникновение»,
        // при этом визуально ничего не режут. Исключаем из столкновений.
        if (n.Contains("Hair")) return true;
        if (n.StartsWith("Tail")) return true;
        if (n.StartsWith("TipA") || n.StartsWith("TipB")) return true;
        return false;
    }

    readonly List<(Collider, Collider)> _ignorePairs = new List<(Collider, Collider)>();
    HashSet<(Collider, Collider)> _ignoredSet = new HashSet<(Collider, Collider)>();

    static (Collider, Collider) Key(Collider a, Collider b)
        => a.GetEntityId() < b.GetEntityId() ? (a, b) : (b, a);

    /// <summary>Пара намеренно исключена из столкновений (соседи/вложенные).</summary>
    public bool IsPairIgnored(Collider a, Collider b)
    {
        EnsureInit();
        if (_ignoredSet == null) return false;
        return _ignoredSet.Contains(Key(a, b));
    }

    bool MustIgnoreByChain(Transform a, Transform b)
    {
        // прямой родитель/ребёнок
        if (a.parent == b || b.parent == a) return true;
        // общий родитель (братья)
        if (a.parent != null && a.parent == b.parent) return true;

        // расстояние по цепочке ≤ 2: дед/внук и соседние фаланги одного пальца.
        // Их капсулы стыкуются вплотную, и решатель всё равно их не разведёт.
        if (ChainDistance(a, b) <= 2) return true;

        // РУКИ ПРОТИВ НОГ.
        // Замер (tremor): Right leg <-> Right Thumb 2 проникали на 3.2 см,
        // Left leg <-> Left Ring 1 на 1.9 см — заказчик видит «руки входят
        // сквозь бёдра». Руки висят по швам ВПЛОТНУЮ к бёдрам, и их коллайдеры
        // неизбежно пересекаются в стартовой позе. Разводить нечем: между ними
        // нет шарниров. Поэтому разрешаем им не сталкиваться — так же, как это
        // делает человек, когда рука просто лежит вдоль тела.
        if (_armLegIgnore && IsArmPart(a.name) && IsLegPart(b.name)) return true;
        if (_armLegIgnore && IsArmPart(b.name) && IsLegPart(a.name)) return true;

        // ПАЛЬЦЫ МЕЖДУ СОБОЙ.
        // Замер (tremor): Left Middle 3_end <-> Right Index 2 проникали на
        // 2.2 см, Left Middle 2 <-> Right Index 3_end на 1.9 см — пальцы
        // левой и правой руки сталкиваются и раскручиваются до 211 рад/с.
        // Это и есть «судороги» и «распальцовка».
        //
        // Фаланги одного пальца стыкуются вплотную, а пальцы разных рук в
        // стойке «по швам» вообще рядом. Сталкивать их бессмысленно —
        // разрешаем не сталкиваться всем мелким костям кистей.
        if (_fingerIgnore && IsSmallHandPart(a.name) && IsSmallHandPart(b.name)) return true;

        // СТОПА ПРОТИВ СВОЕГО ПАЛЬЦА НОГИ и стопы друг против друга.
        // Замер (tremor): Left Foot <-> Right Foot 3.3 см,
        // Left Foot <-> Left Toe 2.9 см. Это части ОДНОЙ опоры: у стопы
        // стоят сферы подошвы по мешу, у пальца — тоже, и они перекрываются
        // по построению. Сталкивать их — значит «драться» за один объём.
        if (_footPartIgnore && IsFootPart(a.name) && IsFootPart(b.name)) return true;

        return false;
    }

    /// <summary>
    /// Перестроить список игнорируемых пар с возможностью отключить
    /// отдельные правила. Нужно для диагностики: понять, какое правило
    /// ломает стойку.
    /// </summary>
    public void RebuildIgnorePairs(bool allowArmLeg, bool allowFootParts, bool allowFingerFinger)
    {
        _armLegIgnore = allowArmLeg;
        _footPartIgnore = allowFootParts;
        _fingerIgnore = allowFingerFinger;

        // снять прежние запреты
        foreach (var (a, b) in _ignorePairs)
            if (a != null && b != null) Physics.IgnoreCollision(a, b, false);

        _ignorePairs.Clear();
        BuildIgnorePairs();
    }

    // ИГНОР «РУКА — БЕДРО» ВЫКЛЮЧЕН.
    // Заказчик: «руки сквозь бёдра». Причина именно здесь: эта пара
    // разрешала руке НЕ сталкиваться с бедром, и рука проходила внутрь тела.
    //
    // Правильное решение — не запрещать столкновения, а ОТВЕСТИ руки позой
    // (StandPose: локти разведены, кисти не входят в бёдра). Тогда руки
    // висят рядом, но физика честно не даёт им пройти сквозь тело.
    bool _armLegIgnore = false;
    bool _footPartIgnore = true;
    bool _fingerIgnore = true;

    /// <summary>
    /// ВЫКЛЮЧИТЬ КОЛЛАЙДЕРЫ ПАЛЬЦЕВ.
    ///
    /// Замер (finger_probe): это ЕДИНСТВЕННОЕ, что убирает дрожание.
    ///   • как есть                       262.9 рад/с
    ///   • мышцы выключены                525.7 рад/с  ← не в мышцах дело!
    ///   • все суставы Locked              28.4 рад/с
    ///   • коллайдеры пальцев ВЫКЛ          2.4 рад/с  ← дрожание исчезло
    ///
    /// Причина: фаланги одного пальца — капсулы и сферы диаметром 4 см на
    /// костях длиной 4-7 см. Они перекрываются между собой и с соседними
    /// пальцами по построению (замер: 124 пары контакта). Решатель на 160
    /// телах не может их развести и просто «трясёт».
    ///
    /// Пальцам коллайдер не нужен: они не участвуют в опоре и не должны
    /// ни с чем сталкиваться. Оставляем их как визуальную часть кисти —
    /// они держатся шарнирами и повторяют позу.
    /// </summary>
    void DisableFingerColliders()
    {
        int off = 0;
        foreach (var rb in bodies)
        {
            if (rb == null) continue;
            string n = rb.name;
            if (!(n.Contains("Index") || n.Contains("Middle") ||
                  n.Contains("Ring") || n.Contains("Pinky") || n.Contains("Thumb"))) continue;
            foreach (var c in rb.GetComponents<Collider>())
            {
                if (c == null || !c.enabled) continue;
                c.enabled = false;
                off++;
            }
        }
        if (off > 0) Debug.Log($"[RAGDOLL] коллайдеров пальцев отключено: {off}");
    }

    /// <summary>Стопа или палец ноги — части одной опоры.</summary>
    static bool IsFootPart(string n)
    {
        if (n == "Left Foot" || n == "Right Foot") return true;
        if (n == "Left Toe" || n == "Right Toe") return true;
        return false;
    }

    /// <summary>Мелкая кость кисти: палец, фаланга или маркер конца.</summary>
    static bool IsSmallHandPart(string n)
    {
        if (n.Contains("Index") || n.Contains("Middle") ||
            n.Contains("Ring") || n.Contains("Pinky") || n.Contains("Thumb")) return true;
        return false;
    }

    /// <summary>Кисть, палец или предплечье — то, что может задеть бедро.</summary>
    static bool IsArmPart(string n)
    {
        if (n.Contains("Hand")) return true;
        if (n.Contains("Index") || n.Contains("Middle") ||
            n.Contains("Ring") || n.Contains("Pinky") || n.Contains("Thumb")) return true;
        if (n.Contains("Elbow")) return true;
        return false;
    }

    /// <summary>Бедро или колено — то, во что упирается рука.</summary>
    static bool IsLegPart(string n)
    {
        if (n == "Left leg" || n == "Right leg") return true;
        if (n == "Left Knee" || n == "Right Knee") return true;
        return false;
    }

    /// <summary>Расстояние между костями по графу скелета (вверх до общего предка).</summary>
    static int ChainDistance(Transform a, Transform b)
    {
        var set = new Dictionary<Transform, int>();
        int d = 0;
        for (var t = a; t != null; t = t.parent) set[t] = d++;
        int up = 0;
        for (var t = b; t != null; t = t.parent)
        {
            if (set.TryGetValue(t, out int da)) return da + up;
            up++;
        }
        return 999;
    }

    void Update()
    {
        _fpsAcc += Time.unscaledDeltaTime;
        _fpsFrames++;
        if (_fpsAcc >= 0.5f) { _fps = _fpsFrames / _fpsAcc; _fpsAcc = 0f; _fpsFrames = 0; }

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.F))
            SetFrozen(!frozen);

        if (Input.GetKeyDown(KeyCode.T)) ThrowBall();
        if (Input.GetKeyDown(KeyCode.C)) ResetPose();
        if (Input.GetKeyDown(KeyCode.F12)) Shot("manual");

        // мышцы: включить/расслабить
        if (Input.GetKeyDown(KeyCode.M))
        {
            if (_muscles == null) _muscles = GetComponent<RoxyMuscles>();
            _musclesActive = !_musclesActive;
            if (_muscles != null)
            {
                if (_musclesActive) _muscles.RestoreAll(); else _muscles.RelaxAll();
            }
        }
        // мозг равновесия
        if (Input.GetKeyDown(KeyCode.B))
        {
            if (_balance == null) _balance = GetComponent<RoxyBalance>();
            if (_balance != null) _balance.enabledBalance = !_balance.enabledBalance;
        }

        if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit();

        if (_demo) DemoStep();
    }

    /// <summary>
    /// Автоматический прогон для замеров в собранном плеере:
    /// 1.0 с  — снимок «стоит на фиксаторе»
    /// 2.0 с  — снять фиксатор
    /// 2.6 с  — снимок «падает»
    /// 5.0 с  — бросок шара
    /// 7.0 с  — снимок «после удара»
    /// 8.0 с  — выход
    /// </summary>
    void DemoStep()
    {
        _demoT += Time.unscaledDeltaTime;

        _diagT += Time.unscaledDeltaTime;
        if (_diagT >= 0.5f)
        {
            _diagT = 0f;
            string hy = pelvis != null ? pelvis.position.y.ToString("F3") : "?";
            int kin = 0;
            foreach (var rb in bodies) if (rb != null && rb.isKinematic) kin++;
            Debug.Log($"[DIAG] t={_demoT:F1} hipsY={hy} frozen={frozen} kin={kin}/{bodies.Length} " +
                      $"mode={Physics.simulationMode}");
        }

        switch (_demoStep)
        {
            case 0:   // стоит на фиксаторе
                if (_demoT >= 1.5f) { Shot("01_frozen"); _demoStep = 1; _phaseT = 0f; }
                break;

            case 1:   // снять фиксатор — мышцы ОСТАЮТСЯ РАССЛАБЛЕННЫМИ
                // ВАЖНО (ТЗ): сила мышц — задача НЕЙРОСЕТИ, а не скрипта.
                // Кукла должна падать так же, как чистый рэгдолл, пока сеть
                // не начнёт подавать силу. Никаких PrepareForStance здесь:
                // он включал жёсткие пружины, и кукла «стояла» скриптом —
                // заказчик видел это как паралич.
                if (_muscles == null) _muscles = GetComponent<RoxyMuscles>();
                if (_muscles != null) _muscles.RelaxAll();
                if (_balance == null) _balance = GetComponent<RoxyBalance>();
                if (_balance != null)
                {
                    _balance.enabledBalance = false;   // управление только через нейросеть
                    _balance.useDirectTorque = true;
                    _balance.ankleGain = 1f;
                    _balance.hipGain = 1f;
                    _balance.ResetState();
                }
                SetFrozen(false);
                _phaseT = 0f;
                _demoStep = 2;
                break;

            case 2:   // падает — снимок через 0.35 с после снятия
                _phaseT += Time.unscaledDeltaTime;
                if (_phaseT >= 0.35f)
                {
                    Shot("02_falling");
                    Debug.Log($"[DEMO] falling shot: hipsY={pelvis.position.y:F3}");
                    _demoStep = 3;
                    _phaseT = 0f;
                }
                break;

            case 3:   // дать кукле улечься — шаров в демо нет, они только по кнопке
                _phaseT += Time.unscaledDeltaTime;
                if (_phaseT >= 2.0f)
                {
                    Shot("03_settled");
                    Debug.Log($"[DEMO] settled shot: hipsY={pelvis.position.y:F3}");
                    _demoStep = 4;
                    _phaseT = 0f;
                }
                break;

            case 4:
                _phaseT += Time.unscaledDeltaTime;
                if (_phaseT >= 1.0f)
                {
                    Debug.Log($"[DEMO] finished, hipsY={pelvis.position.y:F3}");
                    Application.Quit();
                }
                break;
        }
    }

    /// <summary>Скриншот изнутри игры (внешний захват окна не работает).</summary>
    public void Shot(string tag)
    {
        if (string.IsNullOrEmpty(_shotDir)) return;
        try
        {
            System.IO.Directory.CreateDirectory(_shotDir);
            string p = System.IO.Path.Combine(_shotDir, $"player_{tag}.png");
            ScreenCapture.CaptureScreenshot(p);
            Debug.Log($"[SHOT] {p}");
        }
        catch (System.Exception e) { Debug.LogError($"[SHOT] {e.Message}"); }
    }

    // ------------------------------------------------------------------
    public void SetFrozen(bool value)
    {
        EnsureInit();
        frozen = value;
        if (bodies == null) return;
        foreach (var rb in bodies)
        {
            if (rb == null) continue;
            if (value)
            {
                // сначала обнуляем скорости, только потом делаем kinematic —
                // иначе Unity ругается на запись скорости кинематическому телу
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.isKinematic = true;
            }
            else
            {
                rb.isKinematic = false;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.WakeUp();
            }
        }

        // После снятия фиксатора поза должна быть ТОЧНО исходной.
        // Замер: без этого кукла стартовала с накопленными отклонениями
        // и падала за 2 с до 18% высоты; с восстановлением держит 100%.
        if (!value)
        {
            RestoreLocalPose();
            if (_muscles == null) _muscles = GetComponent<RoxyMuscles>();
            // МЫШЦЫ РАССЛАБЛЕНЫ. Силу подаёт только нейросеть (RoxySpinalCord).
            // Скриптовое включение пружин = паралич, заказчик это запретил.
            if (_muscles != null) _muscles.RelaxAll();
            if (_balance == null) _balance = GetComponent<RoxyBalance>();
            if (_balance != null) { _balance.ResetState(); _balance.enabledBalance = false; }

            // ПРОГРЕВ УБРАН.
            //
            // Раньше здесь был WarmUpSolver(120): он расслаблял мышцы и гонял
            // физику 2 секунды, чтобы «осесть на пол». Замер warm_probe
            // показал, что это НЕ ПОМОГАЕТ (12-14% при 0..240 шагах), а
            // настоящая причина падений была в итерациях решателя.
            //
            // Хуже того, прогрев ВРЕДИЛ: RestoreLocalPose возвращает только
            // локальные позы, а мировое положение таза остаётся просевшим
            // на 2 секунды падения — из-за этого в плеере кукла стартовала
            // уже на 0.71 м вместо 0.88 м и падала.
        }
    }

    /// <summary>
    /// ИСТИННЫЙ ПРОГРЕВ: дать кукле «полежать» с расслабленными мышцами,
    /// затем вернуть позу и включить мышцы.
    ///
    /// Замер (warm_probe): простой прокрут физики НЕ помогает (12-14% при
    /// 0..240 шагах). А падение с расслабленными мышцами даёт 84%.
    /// Причина: только при реальном контакте тел с полом Unity строит
    /// контактные пары и «сажает» шарниры. Без этого решатель на первом
    /// кадре стойки разваливается, и кукла падает.
    /// </summary>
    void WarmUpSolver(int steps)
    {
        if (steps <= 0) return;
        var prevMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;

        // 1. расслабить мышцы и дать телу осесть на пол
        if (_muscles == null) _muscles = GetComponent<RoxyMuscles>();
        if (_muscles != null) _muscles.RelaxAll();

        for (int i = 0; i < steps; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        // 2. вернуть позу и обнулить скорости
        RestoreLocalPose();
        foreach (var rb in bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }

        // 3. мышцы НЕ включаем — силу подаёт только нейросеть
        if (_muscles != null) _muscles.RelaxAll();

        Physics.simulationMode = prevMode;
        if (_balance != null) _balance.ResetState();
    }

    /// <summary>Восстановить локальные позы костей из стартового снимка.</summary>
    void RestoreLocalPose()
    {
        if (_startPose == null || bones == null) return;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null) continue;
            bones[i].localPosition = _startPose[i].localPos;
            bones[i].localRotation = _startPose[i].localRot;
        }
        Physics.SyncTransforms();
        foreach (var rb in bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        // сбросить память регулятора — после скачка позы его comVelocity
        // недействительна
        if (_balance == null) _balance = GetComponent<RoxyBalance>();
        if (_balance != null) _balance.ResetState();
    }

    RoxyMuscles _muscles;
    RoxyBalance _balance;
    // ПО УМОЛЧАНИЮ МЫШЦЫ РАССЛАБЛЕНЫ.
    // Силу подаёт только нейросеть (RoxySpinalCord), а не скрипт.
    // Кнопка в HUD остаётся для ручной проверки.
    bool _musclesActive = false;

    public void ResetPose()
    {
        if (_startPose == null) return;
        SetFrozen(true);

        // Восстанавливаем ЛОКАЛЬНЫЕ позы в порядке от корня к листьям.
        // Запись мировых position/rotation напрямую ломала цепочку: дети
        // пересчитывались от старых родителей, и поза «разъезжалась» —
        // после ResetPose кукла падала даже с полностью заблокированными
        // суставами (замер: 18% высоты вместо 97%).
        foreach (var b in bones) if (b != null) b.gameObject.SetActive(true);

        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null) continue;
            bones[i].localPosition = _startPose[i].localPos;
            bones[i].localRotation = _startPose[i].localRot;
        }

        Physics.SyncTransforms();
        foreach (var b in _balls) if (b != null) Destroy(b);
        _balls.Clear();
        _thrown = 0;

        // сбросить память регулятора равновесия — иначе он считает скорость
        // от прошлого положения и выдаёт неверные команды
        if (_balance == null) _balance = GetComponent<RoxyBalance>();
        if (_balance != null) _balance.ResetState();
    }

    // ------------------------------------------------------------------
    public GameObject ThrowBall()
    {
        EnsureInit();
        if (pelvis == null || _targets.Count == 0) return null;
        if (_balls.Count >= maxBalls) { var old = _balls[0]; _balls.RemoveAt(0); if (old != null) Destroy(old); }

        // точка спавна на сфере вокруг таза
        Vector3 dir = Random.onUnitSphere;
        dir.y = Mathf.Abs(dir.y) * 0.75f + 0.12f;   // не из-под пола
        dir.Normalize();
        float r = Random.Range(spawnRadiusMin, spawnRadiusMax);
        Vector3 spawn = pelvis.position + dir * r + Vector3.up * 0.25f;

        // цель — случайная кость
        Transform target = _targets[Random.Range(0, _targets.Count)];
        Vector3 aim = target.position + Random.insideUnitSphere * 0.05f;

        // шар
        float mass = Random.Range(ballMinMass, ballMaxMass);
        float radius = Mathf.Clamp(0.045f * Mathf.Pow(mass, 1f / 3f) * 1.35f, 0.055f, 0.14f);

        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Ball";
        go.transform.position = spawn;
        go.transform.localScale = Vector3.one * (radius * 2f);

        var col = go.GetComponent<Collider>();
        if (col != null) { col.material = new PhysicsMaterial("BallMat") { bounciness = 0.35f, dynamicFriction = 0.5f, staticFriction = 0.5f }; }

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.linearDamping = 0.02f;
        rb.angularDamping = 0.05f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.maxDepenetrationVelocity = 5f;

        Vector3 v = (aim - spawn).normalized * ballSpeed;
        rb.linearVelocity = v;
        rb.angularVelocity = Random.insideUnitSphere * 4f;

        var rend = go.GetComponent<Renderer>();
        if (rend != null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            float t = Mathf.InverseLerp(ballMinMass, ballMaxMass, mass);
            m.color = Color.Lerp(new Color(0.95f, 0.85f, 0.2f), new Color(0.85f, 0.15f, 0.1f), t);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.color);
            rend.sharedMaterial = m;
        }

        _balls.Add(go);
        _thrown++;
        return go;
    }

    // ------------------------------------------------------------------
    void OnGUI()
    {
        if (!showHud) return;

        if (_muscles == null) _muscles = GetComponent<RoxyMuscles>();
        if (_balance == null) _balance = GetComponent<RoxyBalance>();

        var style = new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true };
        GUILayout.BeginArea(new Rect(12, 12, 470, 470), GUI.skin.box);

        string state = frozen
            ? "<color=#ffcc33><b>ФИКСАТОР ВКЛЮЧЁН</b></color> — кукла стоит неподвижно"
            : "<color=#66dd66><b>ФИКСАТОР СНЯТ</b></color> — работает физика";
        GUILayout.Label(state, style);
        GUILayout.Label($"Тел: <b>{bodies.Length}</b>   Шарниров: <b>{joints.Length}</b>   FPS: <b>{_fps:F0}</b>", style);
        GUILayout.Label($"Брошено шаров: <b>{_thrown}</b>   шаров в сцене: <b>{_balls.Count}</b>", style);

        // ---- МЫШЦЫ ----
        GUILayout.Space(6);
        if (_muscles != null)
        {
            GUILayout.Label($"Мышц (приводов): <b>{_muscles.Count}</b>   " +
                            $"включены: <b>{(_musclesActive ? "ДА" : "НЕТ")}</b>", style);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_musclesActive ? "Расслабить мышцы" : "Включить мышцы",
                                 new GUIStyle(GUI.skin.button) { fontSize = 15, fixedHeight = 30 }))
            {
                _musclesActive = !_musclesActive;
                if (_musclesActive) _muscles.RestoreAll(); else _muscles.RelaxAll();
            }
            if (_balance != null && GUILayout.Button(_balance.enabledBalance ? "Выкл. равновесие" : "Вкл. равновесие",
                                 new GUIStyle(GUI.skin.button) { fontSize = 15, fixedHeight = 30 }))
                _balance.enabledBalance = !_balance.enabledBalance;
            GUILayout.EndHorizontal();
        }

        // ---- РАВНОВЕСИЕ (живые цифры) ----
        if (_balance != null)
        {
            GUILayout.Space(4);
            GUILayout.Label($"ЦМ: ({_balance.com.x:F3}, {_balance.com.z:F3})   " +
                            $"ошибка: <b>{_balance.comError * 100:F1} см</b>", style);
            GUILayout.Label($"Наклон: вперёд <b>{_balance.tiltFwdDeg:F1}°</b>   " +
                            $"вбок <b>{_balance.tiltSideDeg:F1}°</b>", style);
            GUILayout.Label($"Голеностоп: L <b>{_balance.ankleCmdL:F1}°</b>  R <b>{_balance.ankleCmdR:F1}°</b>   " +
                            $"Бедро: <b>{_balance.hipCmdL:F1}°</b>", style);
            GUILayout.Label($"Колебание ЦМ: <b>{_balance.swayAmplitude * 1000:F1} мм/с</b>", style);

            GUILayout.Space(4);
            GUILayout.Label($"Вес: L <b>{_balance.weightLeft:F1}</b> / R <b>{1f - _balance.weightLeft:F1}</b>", style);
            float w = GUILayout.HorizontalSlider(_balance.weightLeft, 0f, 1f);
            if (Mathf.Abs(w - _balance.weightLeft) > 0.001f) _balance.weightLeft = w;
            GUILayout.Label($"Ширина стойки: <b>{_balance.stanceWidth:F2} м</b>", style);
        }

        GUILayout.Space(8);

        // ---- КНОПКИ ----
        var btn = new GUIStyle(GUI.skin.button) { fontSize = 15, fixedHeight = 32 };

        GUILayout.BeginHorizontal();
        if (GUILayout.Button(frozen ? "▶  Снять фиксатор" : "■  Поставить фиксатор", btn))
            SetFrozen(!frozen);
        if (GUILayout.Button("●  Бросить шар", btn))
            ThrowBall();
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("↺  Сбросить куклу", btn))
            ResetPose();
        if (GUILayout.Button("✖  Выход", btn))
            Application.Quit();
        GUILayout.EndHorizontal();

        GUILayout.Space(4);
        GUILayout.Label("<b>Space</b> фиксатор  <b>T</b> шар  <b>C</b> сброс  <b>M</b> мышцы  <b>B</b> равновесие", style);
        GUILayout.Label("<b>ЛКМ+движение</b> — камера, <b>колесо</b> — зум", style);

        GUILayout.EndArea();
    }
}
