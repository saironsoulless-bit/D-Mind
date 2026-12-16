using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

/// <summary>
/// ШАГ 1 — ГЕЙТ «СРЕДА ЗДОРОВА».
///
/// Задача ровно одна: стоять 10 секунд без падений. PPO управляет ТОЛЬКО
/// НОГАМИ (6 суставов × 2 канала = 12 действий). Торс, руки, шея и голова
/// остаются на штатном тонусе — их не трогаем, чтобы среда проверялась
/// на самом простом возможном действии.
///
/// ПОЧЕМУ ИМЕННО ТАК (замер, а не предположение).
/// Перед гейтом был поставлен прямой опыт: те же приводы, те же тела,
/// действия принудительно = 0 (никакой сети). Результат — 6 эпизодов из 6
/// прожили полные 12 с, таз 0.863 м, падений 0. То есть поза «всё в нуле»
/// физически устойчива, и любая неустойчивость — это уже работа политики.
/// Поэтому гейт стартует ИЗ ЭТОЙ доказанной точки: тонус мышц штатный,
/// а сеть может только смещать цели ног. Если она не удержит стойку в
/// таких тепличных условиях, значит среда нездорова (терминаторы, контакты,
/// приводы), и DeepMimic запускать бессмысленно — ровно как требует ТЗ.
///
/// ТЕРМИНАТОРЫ (жёсткие, по ТЗ):
///   • оторвалась любая стопа от пола -> EndEpisode;
///   • наклон корпуса больше 25°      -> EndEpisode;
///   • таз просел ниже порога          -> EndEpisode;
///   • прошло episodeSeconds           -> EndEpisode (успех).
///
/// НАГРАДА: fHeight (высота таза) + uprightReward (Dot(pelvis.up, up)).
/// Обе — «за секунду», чтобы вес не зависел от частоты физики.
/// </summary>
public class RoxyGateAgent : Agent
{
    [Header("Тело")]
    public RagdollRig rig;
    public RoxyMuscles muscles;
    public RoxyBalance balance;

    [Header("Эпизод")]
    public float episodeSeconds = 15f;

    [Tooltip("Сколько секунд держать стойку, чтобы гейт считался пройденным")]
    public float targetHoldSeconds = 10f;

    [Header("Терминаторы")]
    [Tooltip("Наклон корпуса от вертикали, градусы")]
    public float maxTiltDeg = 25f;

    [Tooltip("Таз ниже этой доли от стартовой высоты = падение")]
    [Range(0.3f, 0.95f)] public float fallHeightFrac = 0.75f;

    [Tooltip("Луч вниз от стопы: короче этого = стопа на полу")]
    public float groundRayLength = 0.16f;

    [Header("Награда")]
    public float heightWeight = 1.0f;
    public float uprightWeight = 1.0f;

    [Header("Размах команд ног, градусы")]
    [Tooltip("Сагитталь (вперёд/назад). Малый размах держит исследование " +
             "внутри устойчивой зоны: при нулевых действиях стойка стоит " +
             "15 с, а команда ±30° давала случайный наклон 26° за 1.8 с.")]
    public float legFwdDeg = 8f;

    [Tooltip("Вбок")]
    public float legSideDeg = 6f;

    [Header("Диагностика")]
    public bool logTelemetry = true;
    public int logEvery = 60;

    public static readonly string[] LegJoints =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot",
    };

    /// <summary>Все 12 моторных суставов: ногами управляем, остальным даём тонус.</summary>
    public static readonly string[] AllJoints =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    //  6 ног * 3 угла                       = 18
    //  высота таза                          =  1
    //  pelvis.up (x,y,z)                    =  3
    //  наклон вперёд/вбок                   =  2
    //  ошибка ЦМ                            =  1
    //  высота стоп (L,R)                    =  2
    //  контакт стоп (L,R)                   =  2
    //  скорость таза (x,y,z)                =  3
    //                              ВСЕГО    = 32
    public const int ObsSize = 32;
    public static int ActionSize => LegJoints.Length * 2;   // 12

    Transform[] _legs;
    Quaternion[] _rest;
    float _startH;
    float _episodeTime;
    int _episodeIndex;
    int _falls;
    int _success;
    float _maxHold;
    int _decision;

    /// <summary>Кость груди: нужна, чтобы мерить наклон по ОСИ ТОРСА.</summary>
    public Transform chest;

    public bool GatePassed => _maxHold >= targetHoldSeconds;
    public float MaxHold => _maxHold;
    public int SuccessCount => _success;
    public int FallCount => _falls;
    public int EpisodeIndex => _episodeIndex;
    public float PelvisHeight => rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f;

    /// <summary>
    /// ОСЬ ТОРСА «вверх» — от таза к груди.
    ///
    /// ЗАМЕР (проверка среды нулями): у этой модели pelvis.up указывает ВНИЗ,
    /// поэтому Vector3.Angle(pelvis.up, Vector3.up) давал ровно 180° при
    /// полностью правильной стойке (таз 0.866 м), и терминатор наклона
    /// обрывал каждый эпизод через 0.02 с. Гейт поймал это до обучения —
    /// именно для этого он и делался.
    /// Направление таз->грудь не зависит от того, как ориентирована
    /// локальная ось кости, и при прямой спине даёт ровно «вверх».
    /// </summary>
    public Vector3 TorsoUp
    {
        get
        {
            if (rig == null || rig.pelvis == null) return Vector3.up;
            if (chest == null)
            {
                Vector3 mu = rig.pelvis.up;
                return (mu.y < 0f ? -mu : mu).normalized;   // запасной путь: развернуть ось
            }
            Vector3 d = chest.position - rig.pelvis.position;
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

        // Academy шагает физику. Скриптовый режим = тело замерло бы,
        // и это выглядело бы как идеальная стойка (ловушка прошлых итераций).
        Physics.simulationMode = SimulationMode.FixedUpdate;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        _legs = new Transform[LegJoints.Length];
        for (int i = 0; i < LegJoints.Length; i++) _legs[i] = FindBone(transform, LegJoints[i]);
        _rest = new Quaternion[LegJoints.Length];

        if (chest == null) chest = FindBone(transform, "Chest");

        int found = 0;
        foreach (var l in _legs) if (l != null) found++;
        Debug.Log($"[GATE] найдено суставов {found}/{LegJoints.Length}, " +
                  $"мышц {muscles.Count}, наблюдений {ObsSize}, действий {ActionSize}, " +
                  $"грудь={(chest != null)}, физика {Physics.simulationMode}, dt {Time.fixedDeltaTime:F4}");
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

        if (rig.frozen) rig.SetFrozen(false);

        rig.ResetPose();
        muscles.PrepareForStance();
        Physics.SyncTransforms();

        // ШТАТНЫЙ ТОНУС НА ВСЕ 12 СУСТАВОВ.
        // SetActivation(bone, 0) даёт act = TonusFor(group): бедро 0.30,
        // колено 0.20, стопа 0.55. Именно эта конфигурация в прямом опыте
        // (нулевые действия) держала стойку 12 с из 12 без падений.
        foreach (var j in AllJoints) muscles.SetActivation(j, 0f);

        // поза покоя ног — относительно неё сеть задаёт смещения
        for (int i = 0; i < LegJoints.Length; i++)
            if (_legs[i] != null) _rest[i] = _legs[i].localRotation;

        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        Physics.SyncTransforms();

        _startH = PelvisHeight;
        if (balance != null) balance.ResetState();

        if (_episodeIndex % 25 == 1)
            Debug.Log($"[GATE] эпизод #{_episodeIndex}: таз {_startH:F3}, " +
                      $"наклон {TiltDeg:F1}°, успехов {_success}, падений {_falls}, " +
                      $"лучший холд {_maxHold:F1} с");
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        // 1. углы ног от позы покоя, 6*3
        for (int i = 0; i < LegJoints.Length; i++)
        {
            Vector3 e = Vector3.zero;
            if (_legs[i] != null)
            {
                e = (Quaternion.Inverse(_rest[i]) * _legs[i].localRotation).eulerAngles;
                if (e.x > 180f) e.x -= 360f;
                if (e.y > 180f) e.y -= 360f;
                if (e.z > 180f) e.z -= 360f;
            }
            sensor.AddObservation(Mathf.Clamp(e.x / 90f, -1f, 1f));
            sensor.AddObservation(Mathf.Clamp(e.y / 90f, -1f, 1f));
            sensor.AddObservation(Mathf.Clamp(e.z / 90f, -1f, 1f));
        }

        // 2. высота таза
        sensor.AddObservation(Mathf.Clamp(PelvisHeight / 0.9f, 0f, 1.5f));

        // 3. ось торса «вверх» — главный признак вертикальности
        // (НЕ pelvis.up: у этой модели он смотрит вниз, замер 180°)
        Vector3 up = TorsoUp;
        sensor.AddObservation(up.x);
        sensor.AddObservation(up.y);
        sensor.AddObservation(up.z);

        // 4. наклон
        float tiltFwd = 0f, tiltSide = 0f;
        tiltSide = Mathf.Atan2(up.x, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
        tiltFwd = Mathf.Atan2(up.z, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
        sensor.AddObservation(Mathf.Clamp(tiltFwd / 45f, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(tiltSide / 45f, -1f, 1f));

        // 5. ошибка ЦМ
        float comErr = balance != null ? balance.comError : 0f;
        sensor.AddObservation(Mathf.Clamp(comErr / 0.2f, 0f, 1f));

        // 6. высота стоп
        sensor.AddObservation(Mathf.Clamp(_legs[4] != null ? _legs[4].position.y : 0f, 0f, 1f));
        sensor.AddObservation(Mathf.Clamp(_legs[5] != null ? _legs[5].position.y : 0f, 0f, 1f));

        // 7. контакт стоп (1 = на полу)
        sensor.AddObservation(OnGround(_legs[4]) ? 1f : 0f);
        sensor.AddObservation(OnGround(_legs[5]) ? 1f : 0f);

        // 8. скорость таза
        var rb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        Vector3 v = rb != null ? rb.linearVelocity : Vector3.zero;
        sensor.AddObservation(Mathf.Clamp(v.x / 2f, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(v.y / 2f, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(v.z / 2f, -1f, 1f));
    }

    bool OnGround(Transform foot)
    {
        if (foot == null) return false;
        Vector3 origin = foot.position + Vector3.up * 0.05f;
        return Physics.Raycast(origin, Vector3.down, groundRayLength);
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        var a = actions.ContinuousActions;
        float dt = Time.fixedDeltaTime;
        _episodeTime += dt;
        _decision++;

        // ТОЛЬКО НОГИ: 6 суставов × 2 канала (вперёд, вбок).
        // Канал силы не трогаем — мышцы остаются на штатном тонусе,
        // доказанно удерживающем стойку. Сеть может лишь смещать цели.
        for (int i = 0; i < LegJoints.Length; i++)
        {
            int b = i * 2;
            if (b + 1 >= a.Length) break;
            float fwd = Mathf.Clamp(a[b + 0], -1f, 1f) * legFwdDeg;
            float side = Mathf.Clamp(a[b + 1], -1f, 1f) * legSideDeg;
            muscles.SetTarget2D(LegJoints[i], fwd, side);
        }

        // ---- НАГРАДА: высота + вертикальность ----
        float h = PelvisHeight;
        float heightFrac = _startH > 0.01f ? Mathf.Clamp01(h / _startH) : 0f;
        float upright = Mathf.Clamp01(Vector3.Dot(TorsoUp, Vector3.up));

        AddReward((heightWeight * heightFrac + uprightWeight * upright) * dt);

        if (logTelemetry && _decision % Mathf.Max(1, logEvery) == 0)
            Debug.Log($"[GATE-ROW] t={_episodeTime:F2} h={h:F3} hFrac={heightFrac:F3} " +
                      $"upright={upright:F3} tilt={TiltDeg:F1} com={balance?.comError:F4} " +
                      $"footL={(OnGround(_legs[4]) ? 1 : 0)} footR={(OnGround(_legs[5]) ? 1 : 0)}");

        // ---- ТЕРМИНАТОРЫ ----
        bool leftDown = OnGround(_legs[4]);
        bool rightDown = OnGround(_legs[5]);

        if (!leftDown || !rightDown)
        {
            _falls++;
            AddReward(-0.5f);
            Debug.Log($"[GATE-END] эпизод #{_episodeIndex} стопа оторвалась на {_episodeTime:F2} с " +
                      $"(L={leftDown} R={rightDown}), h={h:F3}, hold={_maxHold:F1} с");
            EndEpisode();
            return;
        }

        if (TiltDeg > maxTiltDeg)
        {
            _falls++;
            AddReward(-0.5f);
            Debug.Log($"[GATE-END] эпизод #{_episodeIndex} наклон {TiltDeg:F1}° > {maxTiltDeg:F0}° " +
                      $"на {_episodeTime:F2} с, h={h:F3}");
            EndEpisode();
            return;
        }

        if (h < _startH * fallHeightFrac)
        {
            _falls++;
            AddReward(-0.5f);
            Debug.Log($"[GATE-END] эпизод #{_episodeIndex} таз просел {h:F3} " +
                      $"(< {(_startH * fallHeightFrac):F3}) на {_episodeTime:F2} с");
            EndEpisode();
            return;
        }

        if (_episodeTime >= episodeSeconds)
        {
            _success++;
            if (_episodeTime > _maxHold) _maxHold = _episodeTime;
            Debug.Log($"[GATE-OK] эпизод #{_episodeIndex} дожил {_episodeTime:F1} с " +
                      $"(порог {targetHoldSeconds:F0} с), награда {GetCumulativeReward():F2}, " +
                      $"падет={GatePassed}");
            EndEpisode();
        }
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var c = actionsOut.ContinuousActions;
        for (int i = 0; i < c.Length; i++) c[i] = 0f;
    }
}
