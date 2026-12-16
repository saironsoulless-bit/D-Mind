using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

/// <summary>
/// ЭТАП «СПАСАТЕЛЬНЫЙ ШАГ» — равновесие при внешнем воздействии.
///
/// КОНТРАКТ СОВПАДАЕТ С ГЕЙТОМ (наблюдений 32, действий 12). Это не
/// случайность: обучение стартует с чекпоинта Гейта, а не с нуля, чтобы
/// сеть не забывала стойку. Если бы я изменил размер наблюдений, веса
/// первой сети не загрузились бы, и старт был бы с нуля — то есть
/// потеряна та самая база, которую мы берегём.
///
/// ЧТО НАДО СДЕЛАТЬ АГЕНТУ: стоять ровно (высота таза + вертикальность),
/// а когда в неё попадает шар — сделать ШАГ ногой (сгиб бедра/колена,
/// отрыв стопы), компенсировать толчок и ВЕРНУТЬСЯ в стойку.
///
/// ПОЧЕМУ ШАГ, А НЕ НАКЛОН СТОПЫ. Голеностоп ослаблен до 40% силы
/// (RoxyMuscles.ankleForceScale): ставить стопу и держать тихую стойку
/// она может, а выкрутить стопой весь толчок — нет. Значит единственный
/// оставшийся способ — шагнуть бедром и коленом.
///
/// НАГРАДЫ (по ТЗ):
///   • стойка:        + fHeight + upright, каждый шаг (в секунду)
///   • шаг-спасение:  +0.5 за удар, один раз
///   • возврат:       +1.0, если после шага таз снова ровно и обе стопы на полу
///   • падение:       -1.0 и EndEpisode
/// </summary>
public class RoxySaveAgent : Agent
{
    [Header("Тело")]
    public RagdollRig rig;
    public RoxyMuscles muscles;
    public RoxyBalance balance;
    public BallShooter shooter;

    [Header("Эпизод")]
    public float episodeSeconds = 15f;

    [Header("Терминаторы")]
    // ЗАМЕР (база Гейта под шарами): при пороге 25° эпизод рвался через
    // 0.2-0.5 с после удара — то есть ещё ДО того, как политика успевала
    // сделать шаг. Спасательный шаг требует времени, поэтому терминатор
    // наклона расширен: падением считается уже реальное падение.
    [Tooltip("Наклон корпуса от вертикали, градусы")]
    public float maxTiltDeg = 40f;

    [Tooltip("Таз ниже этой доли от стартовой высоты = падение")]
    [Range(0.3f, 0.95f)] public float fallHeightFrac = 0.65f;

    // ЗАМЕР: при 1.5 с эпизод рвался ЧЕРЕЗ 1.5 с после удара — то есть
    // ровно тогда, когда шаг только начинается, и до возврата дело не
    // доходило. Теперь этот порог ловит именно «не вернулась», а не шаг.
    [Tooltip("Стопа поднята дольше этого = не вернулась в стойку, с")]
    public float maxFootOffSeconds = 4.0f;

    [Header("Награда")]
    public float heightWeight = 1.0f;
    public float uprightWeight = 1.0f;
    // ЗАМЕР (400k, шары 3-9 кг): политика научилась НЕ падать от ударов и
    // при этом НЕ ШАГАТЬ (0 шагов на 27 попаданий). Причина в награде:
    // стойка платит и во время удара, поэтому «протерпеть» выгоднее, чем
    // шагнуть. Теперь стойка во время удара почти не платит, а если шага
    // не было — приходит штраф. Спасательный шаг стал единственным доходом
    // в окне удара.
    public float rescueStepReward = 0.5f;

    [Tooltip("Штраф, если удар пережит, а шага не было")]
    public float noStepPenalty = 0.3f;

    [Tooltip("Доля награды за стойку, которая платится в окне удара до шага")]
    [Range(0f, 1f)] public float stanceScaleDuringHit = 0.2f;
    public float recoverReward = 1.0f;
    public float fallPenalty = 1.0f;

    [Header("Что считается шагом-спасением")]
    [Tooltip("Стопа должна подняться над стойкой на столько, м")]
    public float stepLift = 0.05f;

    [Tooltip("И сдвинуться по горизонтали от исходного места на столько, м")]
    public float stepShift = 0.08f;

    [Tooltip("Сколько секунд после удара засчитывается спасение")]
    public float rescueWindow = 2.0f;

    [Header("Что считается возвратом")]
    [Tooltip("Наклон меньше этого = снова ровно, градусы")]
    public float recoveredTiltDeg = 8f;

    [Tooltip("Высота таза от стартовой, при которой стойка считается восстановленной")]
    public float recoveredHeightFrac = 0.95f;

    [Tooltip("Сколько секунд надо простоять ровно, чтобы возврат засчитался")]
    public float recoveredHoldSeconds = 0.25f;

    [Header("Размах команд ног, градусы")]
    public float legFwdDeg = 20f;
    public float legSideDeg = 14f;

    [Header("Диагностика")]
    public bool logTelemetry = true;
    public int logEvery = 60;

    public static readonly string[] LegJoints =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot",
    };

    public static readonly string[] AllJoints =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    // 6 ног * 3 угла + высота + up(3) + наклон(2) + ошибка ЦМ
    // + высота стоп(2) + контакт(2) + скорость таза(3) = 32
    // (РОВНО как у Гейта: см.шапку)
    public const int ObsSize = 32;
    public static int ActionSize => LegJoints.Length * 2;   // 12

    Transform[] _legs;
    Transform[] _toes = new Transform[2];
    readonly float[] _ankleRest = new float[2];
    Quaternion[] _rest;
    Transform _chest;
    float _startH;
    float _episodeTime;
    int _episodeIndex;
    int _falls, _success;
    float _maxHold;
    int _decision;

    // ---- состояние спасения ----
    bool _hitThisEpisode;
    float _hitTime;
    float _timeSinceHit;
    Vector3[] _footAtHit = new Vector3[2];
    bool _stepDone;              // шаг засчитан на этот удар
    bool _recoverDone;           // возврат засчитан на этот удар
    bool _noStepPenalized;       // штраф за «протерпела удар без шага» уже выдан
    float _recoverTimer;
    float _footOffTime;
    int _stepSides;              // 1 = шаг левой, 2 = правая, 3 = обе

    public float PelvisHeight => rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f;
    public int EpisodeIndex => _episodeIndex;
    public int FallCount => _falls;
    public int SuccessCount => _success;
    public float MaxHold => _maxHold;

    public bool LeftFootDown => OnGround(_legs[4]);
    public bool RightFootDown => OnGround(_legs[5]);
    public bool FootDown(int i) => OnGround(_legs[4 + i]);

    /// <summary>Высота таза в стойке на старте эпизода (база для «вернулась»).</summary>
    public float StandHeight { get; private set; }
    public float FootHeight(int i) => _legs[4 + i] != null ? _legs[4 + i].position.y : 0f;
    public Vector3 FootPos(int i) => _legs[4 + i] != null ? _legs[4 + i].position : Vector3.zero;
    public Vector3 PelvisPos => rig != null && rig.pelvis != null ? rig.pelvis.position : Vector3.zero;

    // --- углы для измерителя: доказательство, что работает бедро и колено,
    // а не только лодыжка (она ослаблена до 40%) ---

    /// <summary>Сгиб колена: угол между бедром и голенью, 0 = прямое.</summary>
    public float KneeFlexDeg(int leg)
    {
        var thigh = _legs[0 + leg];
        var knee = _legs[2 + leg];
        var foot = _legs[4 + leg];
        if (thigh == null || knee == null || foot == null) return 0f;
        Vector3 a = knee.position - thigh.position;
        Vector3 b = foot.position - knee.position;
        if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) return 0f;
        return Vector3.Angle(a, b);
    }

    /// <summary>Знаковый угол бедра от вертикали: + вперёд, − назад.</summary>
    public float HipAngleDeg(int leg)
    {
        var thigh = _legs[0 + leg];
        var knee = _legs[2 + leg];
        if (thigh == null || knee == null) return 0f;
        Vector3 d = knee.position - thigh.position;
        if (d.sqrMagnitude < 1e-8f) return 0f;
        return Mathf.Atan2(Vector3.Dot(d.normalized, Vector3.forward),
                           -d.normalized.y) * Mathf.Rad2Deg;
    }

    /// <summary>Отклонение голеностопа от стойки, градусы (0 = как стояла).</summary>
    public float AnkleDevDeg(int leg) => Mathf.Abs(AnkleFlexDeg(leg) - _ankleRest[leg]);

    /// <summary>Угол голеностопа: голень против стопы, градусы.</summary>
    public float AnkleFlexDeg(int leg)
    {
        var knee = _legs[2 + leg];
        var foot = _legs[4 + leg];
        if (knee == null || foot == null || _toes[leg] == null) return 0f;
        Vector3 a = foot.position - knee.position;
        Vector3 b = _toes[leg].position - foot.position;
        if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) return 0f;
        return Vector3.Angle(a, b);
    }

    /// <summary>Сколько было ударов в этом эпизоде.</summary>
    public int HitsThisEpisode { get; private set; }

    /// <summary>Сколько ударов завершились шагом-спасением.</summary>
    public int RescueSteps { get; private set; }

    /// <summary>Сколько ударов завершились возвратом в стойку.</summary>
    public int Recoveries { get; private set; }

    /// <summary>Максимальное горизонтальное отведение стопы от таза за эпизод, м.</summary>
    public float MaxFootAway { get; private set; }

    /// <summary>Текущий наклон торса, градусы.</summary>
    public float TiltDeg => Vector3.Angle(TorsoUp, Vector3.up);

    public Vector3 TorsoUp
    {
        get
        {
            if (rig == null || rig.pelvis == null) return Vector3.up;
            if (_chest == null)
            {
                Vector3 mu = rig.pelvis.up;
                return (mu.y < 0f ? -mu : mu).normalized;
            }
            Vector3 d = _chest.position - rig.pelvis.position;
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up;
        }
    }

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

        _legs = new Transform[LegJoints.Length];
        for (int i = 0; i < LegJoints.Length; i++) _legs[i] = FindBone(transform, LegJoints[i]);
        _rest = new Quaternion[LegJoints.Length];
        _chest = FindBone(transform, "Chest");
        _toes[0] = FindBone(transform, "Left Toe");
        _toes[1] = FindBone(transform, "Right Toe");

        if (shooter == null) shooter = FindObjectOfType<BallShooter>();
        if (shooter != null)
        {
            if (shooter.target == null) shooter.target = transform;
            shooter.OnHit += HandleBallHit;
            Debug.Log("[SAVE] шутер найден, подписка на попадания включена");
        }
        else Debug.LogWarning("[SAVE] BallShooter НЕ найден — обучение будет без ударов!");

        Debug.Log($"[SAVE] мышц {muscles.Count}, наблюдений {ObsSize}, действий {ActionSize}, " +
                  $"ослабление лодыжки {muscles.ankleForceScale:F2}, " +
                  $"физика {Physics.simulationMode}, dt {Time.fixedDeltaTime:F4}");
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

        foreach (var j in AllJoints) muscles.SetActivation(j, 0f);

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
        StandHeight = _startH;
        // база голеностопа в стойке: абсолютный угол «голень-носок» около 80°
        // даже в норме, поэтому меряем ОТКЛОНЕНИЕ от стойки
        _ankleRest[0] = AnkleFlexDeg(0);
        _ankleRest[1] = AnkleFlexDeg(1);
        if (balance != null) balance.ResetState();

        _hitThisEpisode = false;
        _timeSinceHit = 99f;
        _stepDone = false;
        _recoverDone = false;
        _recoverTimer = 0f;
        _footOffTime = 0f;
        _stepSides = 0;
        HitsThisEpisode = 0;
        RescueSteps = 0;
        Recoveries = 0;
        MaxFootAway = 0f;

        if (shooter != null) shooter.ResetForEpisode();

        if (_episodeIndex % 25 == 1)
            Debug.Log($"[SAVE] эпизод #{_episodeIndex}: таз {_startH:F3}, наклон {TiltDeg:F1}°, " +
                      $"успехов {_success}, падений {_falls}");
    }

    void HandleBallHit()
    {
        HitsThisEpisode++;
        _hitThisEpisode = true;
        _hitTime = _episodeTime;
        _timeSinceHit = 0f;
        _stepDone = false;
        _recoverDone = false;
        _recoverTimer = 0f;
        _stepSides = 0;
        _noStepPenalized = false;
        for (int i = 0; i < 2; i++) _footAtHit[i] = FootPos(i);
        if (logTelemetry)
            Debug.Log($"[SAVE] удар #{HitsThisEpisode} на {_episodeTime:F2} с, " +
                      $"наклон {TiltDeg:F1}°, таз {PelvisHeight:F3}");
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        // ТОЧНО ТА ЖЕ КОМПОЗИЦИЯ, ЧТО У ГЕЙТА (переносим обученную стойку)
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

        sensor.AddObservation(Mathf.Clamp(PelvisHeight / 0.9f, 0f, 1.5f));

        Vector3 up = TorsoUp;
        sensor.AddObservation(up.x);
        sensor.AddObservation(up.y);
        sensor.AddObservation(up.z);

        float tiltFwd = Mathf.Atan2(up.z, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
        float tiltSide = Mathf.Atan2(up.x, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
        sensor.AddObservation(Mathf.Clamp(tiltFwd / 45f, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(tiltSide / 45f, -1f, 1f));

        float comErr = balance != null ? balance.comError : 0f;
        sensor.AddObservation(Mathf.Clamp(comErr / 0.2f, 0f, 1f));

        sensor.AddObservation(Mathf.Clamp(FootHeight(0), 0f, 1f));
        sensor.AddObservation(Mathf.Clamp(FootHeight(1), 0f, 1f));

        sensor.AddObservation(LeftFootDown ? 1f : 0f);
        sensor.AddObservation(RightFootDown ? 1f : 0f);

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
        return Physics.Raycast(origin, Vector3.down, 0.16f);
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        var a = actions.ContinuousActions;
        float dt = Time.fixedDeltaTime;
        _episodeTime += dt;
        _decision++;
        _timeSinceHit += dt;

        for (int i = 0; i < LegJoints.Length; i++)
        {
            int b = i * 2;
            if (b + 1 >= a.Length) break;
            float fwd = Mathf.Clamp(a[b + 0], -1f, 1f) * legFwdDeg;
            float side = Mathf.Clamp(a[b + 1], -1f, 1f) * legSideDeg;
            muscles.SetTarget2D(LegJoints[i], fwd, side);
        }

        float h = PelvisHeight;
        float heightFrac = _startH > 0.01f ? Mathf.Clamp01(h / _startH) : 0f;
        float upright = Mathf.Clamp01(Vector3.Dot(TorsoUp, Vector3.up));

        // ---- 1. СТОЙКА: высота + вертикальность, за секунду ----
        // В окне удара (до шага) стойка почти не платит: иначе выгодно
        // просто напрячься и вытерпеть удар, что мы и увидели на 400k.
        bool inRescueWindow = _hitThisEpisode && !_stepDone && _timeSinceHit <= rescueWindow;
        float stanceScale = inRescueWindow ? stanceScaleDuringHit : 1f;
        AddReward((heightWeight * heightFrac + uprightWeight * upright) * dt * stanceScale);

        // «перетерпела удар без шага» — отдельный штраф, один раз на удар
        if (_hitThisEpisode && !_stepDone && !_noStepPenalized && _timeSinceHit > rescueWindow)
        {
            _noStepPenalized = true;
            AddReward(-noStepPenalty);
            if (logTelemetry)
                Debug.Log($"[SAVE] удар пережит БЕЗ шага (наклон {TiltDeg:F1}°), " +
                          $"штраф -{noStepPenalty:F2}");
        }

        // ---- 2. СПАСАТЕЛЬНЫЙ ШАГ ----
        // Считается один раз на удар, внутри окна после удара: стопа реально
        // поднялась И реально сдвинулась от своего места (то есть это шаг,
        // а не подъём колена на месте).
        bool leftDown = LeftFootDown;
        bool rightDown = RightFootDown;

        if (_hitThisEpisode && !_stepDone && _timeSinceHit <= rescueWindow)
        {
            for (int i = 0; i < 2; i++)
            {
                bool down = i == 0 ? leftDown : rightDown;
                if (down) continue;
                float lift = FootHeight(i) - (_startH > 0.01f ? 0.09f : 0.09f);
                Vector3 shift = FootPos(i) - _footAtHit[i];
                shift.y = 0f;
                if (lift >= stepLift && shift.magnitude >= stepShift)
                {
                    _stepDone = true;
                    _stepSides |= (i == 0 ? 1 : 2);
                    RescueSteps++;
                    AddReward(rescueStepReward);
                    if (logTelemetry)
                    {
                        string side = i == 0 ? "L" : "R";
                        Debug.Log($"[SAVE] шаг-спасение ({side}) на " +
                                  $"{_timeSinceHit:F2} с после удара, подъём {lift:F3} м, " +
                                  $"сдвиг {shift.magnitude:F3} м, награда +{rescueStepReward:F1}");
                    }
                }
            }
        }

        // ---- 3. ВОЗВРАТ В СТОЙКУ ----
        // После шага: обе стопы на полу, таз на высоте, наклон меньше порога,
        // и так продержаться recoveredHoldSeconds.
        if (_hitThisEpisode && _stepDone && !_recoverDone)
        {
            bool ok = leftDown && rightDown
                      && h >= _startH * recoveredHeightFrac
                      && TiltDeg <= recoveredTiltDeg;
            if (ok) _recoverTimer += dt; else _recoverTimer = 0f;

            if (_recoverTimer >= recoveredHoldSeconds)
            {
                _recoverDone = true;
                Recoveries++;
                AddReward(recoverReward);
                if (logTelemetry)
                    Debug.Log($"[SAVE] возврат в стойку на {_episodeTime:F2} с " +
                              $"(наклон {TiltDeg:F1}°, таз {h:F3}), награда +{recoverReward:F1}");
            }
        }

        // ---- 4. ДИАГНОСТИКА ОТВЕДЕНИЯ СТОПЫ ОТ ТАЗА ----
        Vector3 pp = PelvisPos;
        for (int i = 0; i < 2; i++)
        {
            Vector3 d = FootPos(i) - pp;
            d.y = 0f;
            if (!OnGround(_legs[4 + i]) && d.magnitude > MaxFootAway) MaxFootAway = d.magnitude;
        }

        if (logTelemetry && _decision % Mathf.Max(1, logEvery) == 0)
            Debug.Log($"[SAVE-ROW] t={_episodeTime:F2} h={h:F3} tilt={TiltDeg:F1} " +
                      $"hits={HitsThisEpisode} steps={RescueSteps} rec={Recoveries} " +
                      $"away={MaxFootAway:F3}");

        // ---- 5. ТЕРМИНАТОРЫ ----
        if (!leftDown || !rightDown) _footOffTime += dt; else _footOffTime = 0f;

        if (TiltDeg > maxTiltDeg || h < _startH * fallHeightFrac || _footOffTime > maxFootOffSeconds)
        {
            _falls++;
            AddReward(-fallPenalty);
            Debug.Log($"[SAVE-END] эпизод #{_episodeIndex} падение на {_episodeTime:F2} с " +
                      $"(наклон {TiltDeg:F1}°, таз {h:F3}, стопа без опоры {_footOffTime:F2} с), " +
                      $"ударов {HitsThisEpisode}, шагов {RescueSteps}, возвратов {Recoveries}");
            EndEpisode();
            return;
        }

        if (_episodeTime >= episodeSeconds)
        {
            _success++;
            if (_episodeTime > _maxHold) _maxHold = _episodeTime;
            Debug.Log($"[SAVE-OK] эпизод #{_episodeIndex} дожил {_episodeTime:F1} с, " +
                      $"ударов {HitsThisEpisode}, шагов {RescueSteps}, возвратов {Recoveries}, " +
                      $"награда {GetCumulativeReward():F2}");
            EndEpisode();
        }
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var c = actionsOut.ContinuousActions;
        for (int i = 0; i < c.Length; i++) c[i] = 0f;
    }
}
