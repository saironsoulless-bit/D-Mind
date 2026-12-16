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

    /// <summary>Шары в сцене — только для чтения, для сенсоров спинного мозга.</summary>
    public IReadOnlyList<GameObject> Balls => _balls;

    /// <summary>
    /// БЛИЖАЙШАЯ УГРОЗА: самый опасный летящий шар.
    ///
    /// ЗАМЕР: сеть не видела шаров вообще (0 упоминаний в RoxySpinalCord),
    /// поэтому не могла выставить стопу ЗАРАНЕЕ — только реагировала на
    /// последствия удара. Заказчик: «пусть учится ловить себя ногой,
    /// выставлять её». Без знания о летящем шаре это невозможно.
    ///
    /// Выбираем шар с наименьшим временем до контакта (не просто ближайший:
    /// далёкий быстрый опаснее близкого медленного).
    /// </summary>
    public bool NearestThreat(out Vector3 relPos, out Vector3 relVel, out float ttc)
    {
        relPos = Vector3.zero;
        relVel = Vector3.zero;
        ttc = 99f;
        if (pelvis == null) return false;

        Vector3 p = pelvis.position;
        bool found = false;

        foreach (var go in _balls)
        {
            if (go == null) continue;
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) continue;

            Vector3 d = rb.position - p;
            Vector3 v = rb.linearVelocity;

            // время до сближения: проекция скорости на направление к тазу
            float closing = -Vector3.Dot(v, d.normalized);
            float t = closing > 0.1f ? d.magnitude / closing : 99f;

            if (t < ttc)
            {
                ttc = t;
                relPos = d;
                relVel = v;
                found = true;
            }
        }
        return found;
    }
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

        // ПАЛЬЦЫ: капсулы должны быть созданы ДО построения игнор-пар.
        // Замер: при обратном порядке BuildIgnorePairs видел старые
        // вырожденные коллайдеры, и ни одна пара палец-палец не попадала
        // в игнор (0 из 1378) — пальцы дрожали на 290 рад/с.
        ConfigureFingerPhysics();

        // ГАШЕНИЕ ДЕКОРА.
        // Замер (tremor): при стойке 99% сумма угловых скоростей 307 рад/с,
        // но корпус 1.2, бёдра 0.9, голени 1.2, руки 2.5 — тело стоит.
        // Трясётся только декор: jiggle 112 рад/с, хвост 56, волосы 63,
        // пальцы 141. Это не влияет на стойку, но выглядит как судороги.
        // Гасим их демпфированием — физику не отключаем.
        DampDecoration();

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

        // ПАЛЬЦЫ: коллайдеры НЕ отключаем полностью.
        // Заказчик: «пальцы проходят сквозь всё, двигаются сами по себе,
        // некоторые выгибаются не туда». Отключение коллайдеров делало их
        // призраками — они проваливались сквозь тело и пол.
        //
        // Правильный путь: аккуратные капсулы + включённые столкновения +
        // гашение (см. ConfigureFingerPhysics ниже).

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

        // ВСЕ КОЛЛАЙДЕРЫ ТЕЛА, А НЕ ОДИН.
        //
        // БАГ: здесь стояло rb.GetComponent<Collider>() — брался ТОЛЬКО ПЕРВЫЙ
        // коллайдер. А у стопы их 15 сфер!
        //
        // ЗАМЕР (ignore_audit): из 15 сфер стопы только 1 попадала в игнор-пары.
        // Остальные 14 сталкивались с MeshCollider бедра и колена. При повороте
        // бедра на +25° они упирались, и угол доходил только до 11.8° вместо 43.4°.
        //
        // Замер по частям: отключение только колена давало +22.7° (главный
        // блокер), только бедра +10.3°, только стопы +4.5°.
        //
        // Теперь каждое тело участвует ВСЕМИ своими коллайдерами.
        var byTransform = new Dictionary<Transform, List<Collider>>();
        foreach (var rb in bodies)
        {
            if (rb == null) continue;
            var cols = rb.GetComponents<Collider>();
            if (cols == null || cols.Length == 0) continue;
            var keep = new List<Collider>();
            foreach (var c in cols) if (c != null) keep.Add(c);
            if (keep.Count > 0) byTransform[rb.transform] = keep;
        }

        int byChain = 0, byOverlap = 0, byInternal = 0, overlapKept = 0;
        var list = new List<Transform>(byTransform.Keys);
        for (int i = 0; i < list.Count; i++)
        {
            for (int j = i + 1; j < list.Count; j++)
            {
                var a = list[i];
                var b = list[j];
                var colsA = byTransform[a];
                var colsB = byTransform[b];

                // Причина игнора — ОДНА на пару тел, применяем ко ВСЕМ
                // комбинациям их коллайдеров (иначе 14 из 15 сфер стопы
                // остаются сталкивающимися с бедром и коленом).
                bool ignore = false;
                int reason = 0;   // 1=цепочка, 2=внутренние, 3=перекрытие

                if (MustIgnoreByChain(a, b)) { ignore = true; reason = 1; }
                else if (IsInternal(a.name) || IsInternal(b.name)) { ignore = true; reason = 2; }
                else
                {
                    // перекрываются в стартовой позе — развести нельзя
                    foreach (var ca in colsA)
                    {
                        bool hit = false;
                        foreach (var cb in colsB)
                        {
                            if (Physics.ComputePenetration(ca, a.position, a.rotation,
                                    cb, b.position, b.rotation, out _, out float pen) && pen > 0.0005f)
                            { hit = true; break; }
                        }
                        if (hit) { ignore = true; reason = 3; break; }
                    }
                }

                // ЛЕВАЯ-ПРАВАЯ: КОЛЛИЗИЯ ВКЛЮЧЕНА ПОЛНОСТЬЮ (требование заказчика).
                //
                // ЗАМЕР (leg_collision): раньше стопа-стопа не сталкивалась
                // вообще (225 из 225 пар игнорировались) — «стопа в стопу входит».
                // Причина — плоская иерархия костей: правило «общий родитель
                // (братья)» ловило ЛЮБУЮ пару, включая левую и правую стопу.
                // Теперь левая и правая сторона сталкиваются ВСЕГДА.
                // Следствие, которого и ждёт заказчик: дефолтная стойка больше
                // не держит себя сама — стоять можно только активным
                // управлением (как у человека: без сознания он падает).
                if (OppositeSide(a.name, b.name, out _))
                {
                    ignore = false; reason = 0;
                }

                // диагностика именно для левая/правая
                {
                    bool la = a.name.StartsWith("Left") || a.name.StartsWith("Right");
                    bool lb2 = b.name.StartsWith("Left") || b.name.StartsWith("Right");
                    bool legs = (a.name.Contains("Foot") || a.name.Contains("Toe") || a.name.Contains("Knee") || a.name.Contains("leg"))
                             && (b.name.Contains("Foot") || b.name.Contains("Toe") || b.name.Contains("Knee") || b.name.Contains("leg"));
                    if (la && lb2 && legs)
                        Debug.Log($"[LEGPAIR] {a.name} <-> {b.name}: ignore={ignore} reason={reason}");
                }

                if (!ignore) continue;

                foreach (var ca in colsA)
                    foreach (var cb in colsB)
                    {
                        Physics.IgnoreCollision(ca, cb, true);
                        _ignorePairs.Add((ca, cb));
                    }

                if (reason == 1) byChain++;
                else if (reason == 2) byInternal++;
                else byOverlap++;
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

    /// <summary>
    /// Части ОДНОЙ конечности (левая нога, правая рука и т.д.).
    /// Нужно, чтобы разрешить им не сталкиваться: они соединены шарнирами
    /// и физически не могут разойтись.
    /// </summary>
    /// <summary>Противоположные стороны (Left vs Right) одной и той же части тела.</summary>
    static bool OppositeSide(string a, string b, out bool sameKind)
    {
        sameKind = false;
        string sa = a.StartsWith("Left") ? "L" : a.StartsWith("Right") ? "R" : "?";
        string sb = b.StartsWith("Left") ? "L" : b.StartsWith("Right") ? "R" : "?";
        if (sa == "?" || sb == "?" || sa == sb) return false;

        string Kind(string n)
        {
            if (n.Contains("Toe")) return "toe";
            if (n.Contains("Foot")) return "foot";
            if (n.Contains("Knee")) return "knee";
            if (n.Contains("leg")) return "leg";
            if (n.Contains("Shoulder")) return "shoulder";
            if (n.Contains(" Arm")) return "arm";
            if (n.Contains("Elbow")) return "elbow";
            if (n.Contains("Hand")) return "hand";
            return "other";
        }
        sameKind = Kind(a) == Kind(b) && Kind(a) != "other";
        return true;   // левая vs правая
    }

    static bool SameLimb(string a, string b)
    {
        string Side(string n)
        {
            if (n.StartsWith("Left") || n.StartsWith("L_")) return "L";
            if (n.StartsWith("Right") || n.StartsWith("R_")) return "R";
            return "?";
        }
        bool IsLeg(string n)
        {
            if (n.Contains("leg")) return true;
            if (n.Contains("Knee")) return true;
            if (n.Contains("Foot")) return true;
            if (n.Contains("Toe")) return true;
            if (n.Contains("UpperLeg")) return true;
            return false;
        }
        bool IsArm(string n)
        {
            if (n.Contains("Shoulder") && !n.Contains("Pad")) return true;
            if (n.Contains(" Arm")) return true;
            if (n.Contains("Elbow")) return true;
            if (n.Contains("Hand")) return true;
            if (n.Contains("Index") || n.Contains("Middle") ||
                n.Contains("Ring") || n.Contains("Pinky") || n.Contains("Thumb")) return true;
            return false;
        }
        if (Side(a) != Side(b) || Side(a) == "?") return false;
        return (IsLeg(a) && IsLeg(b)) || (IsArm(a) && IsArm(b));
    }

    bool MustIgnoreByChain(Transform a, Transform b)
    {
        // ЛЕВАЯ И ПРАВАЯ СТОРОНЫ НИКОГДА НЕ ИГНОРИРУЮТСЯ ПО ЦЕПОЧКЕ.
        // ЗАМЕР (leg_collision): Left Foot <-> Right Foot и Left Toe <-> Right Toe
        // попадали в правило «общий родитель (братья)» и навсегда выключались
        // из столкновений: ИЕРАРХИЯ КОСТЕЙ ПЛОСКАЯ, все тела — сиблинги под
        // общим корнем, поэтому ЛЮБАЯ пара выглядела «братьями». Следствие:
        // стопа проходила сквозь стопу и служила «опорой».
        if (OppositeSide(a.name, b.name, out _)) return false;

        // прямой родитель/ребёнок
        if (a.parent == b || b.parent == a) return true;
        // общий родитель (братья)
        if (a.parent != null && a.parent == b.parent) return true;

        // расстояние по цепочке ≤ 2: дед/внук и соседние фаланги одного пальца.
        // Их капсулы стыкуются вплотную, и решатель всё равно их не разведёт.
        if (ChainDistance(a, b) <= 2) return true;

        // ЧАСТИ ОДНОЙ КОНЕЧНОСТИ — ДО 3 ШАГОВ.
        //
        // ЗАМЕР (big_angle_bisect): пара Right leg <-> Right Toe НЕ попадала
        // в игнор (расстояние по цепочке = 3: бедро->колено->стопа->палец).
        // При подъёме ноги на 90° они упирались друг в друга.
        //
        // Это та же конечность: её части физически не могут разойтись,
        // они соединены шарнирами. Поэтому разрешаем им не сталкиваться.
        if (SameLimb(a.name, b.name) && ChainDistance(a, b) <= 4) return true;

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

        // ПАЛЕЦ ПРОТИВ СВОЕЙ ЛАДОНИ.
        // Замер (finger_contact): после игнора палец-палец осталась ровно
        // ОДНА активная пара — Right Index 3_end <-> Right Hand (0.73 см).
        // Кончик пальца лежит на ладони по построению: фаланги согнуты,
        // и последняя упирается в кисть. Решатель пытается их развести и
        // раскручивает палец до 27.9 рад/с — это и есть остаточное дрожание.
        //
        // Пальцу и его ладони сталкиваться незачем: они одна кисть.
        if (_fingerIgnore && IsSmallHandPart(a.name) && IsHandBone(b.name)) return true;
        if (_fingerIgnore && IsSmallHandPart(b.name) && IsHandBone(a.name)) return true;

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

    // ИГНОР «ПАЛЕЦ — ПАЛЕЦ» ВКЛЮЧЁН.
    // Замер (finger_anatomy): при выключенных коллайдерах пальцев дрожание
    // было 180°, а активных пар палец-палец — 1378. Столько пересечений
    // решатель на 160 телах развести не может и просто «трясёт» фаланги.
    //
    // Пальцы в кулаке стоят вплотную и по построению делят объём. Разрешаем
    // им не сталкиваться МЕЖДУ СОБОЙ, но столкновения с телом и полом
    // остаются включёнными — палец не пройдёт сквозь торс или пол.
    bool _fingerIgnore = true;

    /// <summary>
    /// ВЫКЛЮЧИТЬ КОЛЛАЙДЕРЫ ПАЛЬЦЕВ.
    ///
    /// Замер (finger_probe): это ЕДИНСТВЕННОЕ, что убирает дрожание.
    /// <summary>
    /// ФИЗИКА ПАЛЬЦЕВ: аккуратные капсулы + включённые столкновения + гашение.
    ///
    /// Заказчик: «пальцы проходят сквозь всё, двигаются сами по себе,
    /// некоторые выгибаются так, как не должны».
    ///
    /// Раньше я просто ОТКЛЮЧАЛ коллайдеры пальцев — они становились
    /// призраками и проваливались сквозь тело и пол. Это неверно.
    ///
    /// Правильный подход:
    ///   1. Капсула вдоль фаланги — тонкая, по реальному размеру кости.
    ///      Не сфера 4 см, а капсула радиусом 6-8 мм и длиной по фаланге.
    ///   2. Столкновения ВКЛЮЧЕНЫ — палец не пройдёт сквозь тело и пол.
    ///   3. Гашение: повышенное угловое демпфирование гасит «дрожание»
    ///      мелких лёгких тел без отключения физики.
    ///   4. Соседние фаланги ОДНОГО пальца не сталкиваются (они стыкуются
    ///      вплотную по построению), а разные пальцы — сталкиваются.
    /// </summary>
    /// <summary>
    /// ГАШЕНИЕ ДЕКОРАТИВНЫХ ЧАСТЕЙ.
    ///
    /// Замер (tremor): при устойчивой стойке (таз 99%) трясётся только
    /// декор — jiggle 112 рад/с, хвост 56, волосы 63, пальцы 141.
    /// Корпус 1.2, бёдра 0.9, голени 1.2, руки 2.5 — тело стабильно.
    ///
    /// Эти части не участвуют в опоре, но их дрожание выглядит как судороги.
    /// Гасим сильным демпфированием и ограничением угловой скорости.
    /// Физику НЕ отключаем — они продолжают реагировать на удары, просто
    /// не раскачиваются сами.
    /// </summary>
    void DampDecoration()
    {
        int n = 0;
        foreach (var rb in bodies)
        {
            if (rb == null) continue;
            string s = rb.name;

            bool decor =
                s.Contains("Jiggle") ||
                s.Contains("Hair") ||
                s.StartsWith("Tail") ||
                s.Contains("Ear") ||
                s.Contains("Index") || s.Contains("Middle") ||
                s.Contains("Ring") || s.Contains("Pinky") || s.Contains("Thumb") ||
                s.Contains("Eye") || s.Contains("LID") || s.Contains("Jaw");

            if (!decor) continue;

            rb.angularDamping = 12f;        // сильно гасим вращение
            rb.linearDamping = 4f;
            rb.maxAngularVelocity = 4f;     // не даём раскрутиться
            n++;
        }
        if (n > 0) Debug.Log($"[RAGDOLL] декор с гашением: {n} тел");
    }
    void ConfigureFingerPhysics()
    {
        int capsuleCount = 0, damped = 0;

        foreach (var rb in bodies)
        {
            if (rb == null) continue;
            string n = rb.name;
            bool finger = n.Contains("Index") || n.Contains("Middle") ||
                          n.Contains("Ring") || n.Contains("Pinky") || n.Contains("Thumb");
            if (!finger) continue;

            // ---------- 1. КАПСУЛА ПО ФАЛАНГЕ ----------
            var cols = rb.GetComponents<Collider>();

            // определить длину и толщину фаланги по её собственному мешу
            float length = 0.03f, radius = 0.007f;
            var smr = GetSkinnedRendererFor(rb.transform);
            if (smr != null)
            {
                var (len, rad) = MeasureFingerBone(smr, rb.transform);
                if (len > 0.005f) length = len;
                if (rad > 0.002f) radius = rad;
            }

            // заменить все коллайдеры одной капсулой
            foreach (var c in cols)
                if (c != null) UnityEngine.Object.DestroyImmediate(c);

            var cap = rb.gameObject.AddComponent<CapsuleCollider>();
            cap.direction = 1;                      // вдоль локальной Y
            float sc = Mathf.Max(1e-4f, Mathf.Abs(rb.transform.lossyScale.y));
            cap.radius = radius / sc;
            cap.height = Mathf.Max(length, radius * 2f) / sc;
            cap.center = Vector3.zero;
            cap.enabled = true;
            cap.material = null;   // материал наследуется от тела
            cap.contactOffset = 0.002f;
            capsuleCount++;

            // ---------- 2. ГАШЕНИЕ ----------
            // Мелкие лёгкие тела (2.5 г) при любом контакте раскручиваются.
            // Демпфирование гасит это, не отключая физику.
            rb.angularDamping = 6f;
            rb.linearDamping = 0.8f;
            rb.maxAngularVelocity = 8f;             // не даём бешено крутиться
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            damped++;
        }

        Debug.Log($"[RAGDOLL] пальцы: капсул {capsuleCount}, с гашением {damped}");
    }

    /// <summary>Найти SkinnedMeshRenderer, который рисует эту кость.</summary>
    SkinnedMeshRenderer GetSkinnedRendererFor(Transform bone)
    {
        foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr == null || smr.bones == null) continue;
            foreach (var b in smr.bones)
                if (b == bone) return smr;
        }
        return null;
    }

    /// <summary>
    /// Измерить длину и толщину фаланги по её части меша.
    /// Возвращает длину вдоль кости и радиус поперечного сечения, в МЕТРАХ.
    /// </summary>
    (float length, float radius) MeasureFingerBone(SkinnedMeshRenderer smr, Transform bone)
    {
        var mesh = smr.sharedMesh;
        if (mesh == null) return (0f, 0f);

        var weights = mesh.boneWeights;
        var verts = mesh.vertices;
        int bi = -1;
        for (int i = 0; i < smr.bones.Length; i++)
            if (smr.bones[i] == bone) { bi = i; break; }
        if (bi < 0) return (0f, 0f);

        // запечённые вершины — реальная поза
        smr.forceMatrixRecalculationPerRender = true;
        var baked = new Mesh();
        smr.BakeMesh(baked, true);
        var bv = baked.vertices;
        var mtx = smr.transform.localToWorldMatrix;

        float minY = float.MaxValue, maxY = float.MinValue;
        float maxR2 = 0f;
        int cnt = 0;

        int n = Mathf.Min(bv.Length, weights.Length);
        for (int i = 0; i < n; i++)
        {
            var bw = weights[i];
            int best = bw.boneIndex0; float bwc = bw.weight0;
            if (bw.weight1 > bwc) { bwc = bw.weight1; best = bw.boneIndex1; }
            if (bw.weight2 > bwc) { bwc = bw.weight2; best = bw.boneIndex2; }
            if (bw.weight3 > bwc) { bwc = bw.weight3; best = bw.boneIndex3; }
            if (best != bi) continue;

            Vector3 local = bone.InverseTransformPoint(mtx.MultiplyPoint3x4(bv[i]));
            minY = Mathf.Min(minY, local.y);
            maxY = Mathf.Max(maxY, local.y);
            float r2 = local.x * local.x + local.z * local.z;
            if (r2 > maxR2) maxR2 = r2;
            cnt++;
        }
        UnityEngine.Object.DestroyImmediate(baked);

        if (cnt < 4) return (0f, 0f);

        // Unity сам применит lossyScale, поэтому переводим в метры
        float s = Mathf.Abs(bone.lossyScale.y);
        float len = (maxY - minY) * s;
        float rad = Mathf.Sqrt(maxR2) * s;

        // страховка от вырожденных значений
        len = Mathf.Clamp(len, 0.01f, 0.12f);
        rad = Mathf.Clamp(rad, 0.004f, 0.020f);

        return (len, rad);
    }

    /// <summary>Стопа или палец ноги — части одной опоры.</summary>
    static bool IsFootPart(string n)
    {
        if (n == "Left Foot" || n == "Right Foot") return true;
        if (n == "Left Toe" || n == "Right Toe") return true;
        return false;
    }

    /// <summary>Сама кисть (ладонь), а не палец.</summary>
    static bool IsHandBone(string n) => n == "Left Hand" || n == "Right Hand";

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

                // ВКЛЮЧИТЬ НЕЙРОСЕТЬ — она и держит стойку.
                // Без этого демо показывало падение: мышцы расслаблены,
                // спинной мозг выключен, и кукла честно падала.
                var cord = GetComponent<RoxySpinalCord>();
                if (cord != null)
                {
                    cord.rig = this;
                    cord.muscles = _muscles;
                    cord.body = _balance;
                    cord.skin = GetComponent<RoxySkin>();
                    cord.EnsureInit();
                    cord.active = true;
                    Debug.Log($"[DEMO] нейросеть включена: сенсоров {cord.SensorCount}, " +
                              $"выходов {cord.MotorCount}");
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

    /// <summary>Ширина стойки: отведение бёдер в градусах (0 = как в модели).</summary>
    public float StanceAbduction = 12f;

    public void ResetPose()
    {
        if (_startPose == null) return;

        // ЗАПОМНИТЬ состояние фиксатора и ВОССТАНОВИТЬ его в конце.
        // Замер (fitness_verify): ResetPose оставлял фиксатор ВКЛЮЧЁННЫМ,
        // и кукла «стояла» 100% без всякой нейросети — фитнес был
        // артефактом, толчок 200 Н ничего не менял.
        bool wasFrozen = frozen;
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

        // ШИРИНА СТОЙКИ: развести бёдра, пока тела ещё заморожены.
        //
        // ЗАМЕР (stance_width): стопы 17.1 см при плечах 22.8 см — стойка
        // уже плеч. А wide_stance показал, почему это критично:
        //   как есть:     перенос 14% при наклоне таза  0.3°
        //   отведены 12°: перенос 61% при наклоне таза 50.4°
        // При узкой стойке перенести вес можно только завалившись.
        //
        // ВАЖНО: применяем ЗДЕСЬ, а не через привод. Привод не двигает
        // kinematic-тело (замер: SetTarget2D при замороженных телах давал
        // 0 см изменения ширины стоп). А localRotation меняется напрямую.
        if (StanceAbduction > 0.01f)
        {
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                string n = bones[i].name;
                if (n != "Left leg" && n != "Right leg") continue;

                float sign = n == "Left leg" ? -1f : 1f;   // знак подобран замером: +1 давал перекрест (-10.5 см)
                bones[i].localRotation = _startPose[i].localRot *
                    Quaternion.AngleAxis(StanceAbduction * sign, Vector3.forward);
            }
            Physics.SyncTransforms();
        }

        // сбросить память регулятора равновесия — иначе он считает скорость
        // от прошлого положения и выдаёт неверные команды
        if (_balance == null) _balance = GetComponent<RoxyBalance>();
        if (_balance != null) _balance.ResetState();

        // вернуть фиксатор в исходное состояние (см. комментарий в начале)
        if (!wasFrozen) SetFrozen(false);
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
        // СТАРЫЙ HUD ОТКЛЮЧЁН.
        // В Stage 16/17 актуальный интерфейс рисует RoxyStage16Demo или
        // RoxyStage17Demo — он показывает состояние нейросети.
        // ЗАМЕР (скриншот плеера 17): два HUD накладывались друг на друга —
        // каша из двух панелей, невозможно прочитать ни одну. Причина:
        // проверялся только RoxyStage16Demo, а в стадии 17 стоит 17-й.
        if (GetComponent<RoxyStage16Demo>() != null) return;
        if (GetComponent<RoxyStage17Demo>() != null) return;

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
