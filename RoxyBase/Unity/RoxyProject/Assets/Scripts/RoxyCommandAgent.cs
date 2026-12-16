using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

/// <summary>
/// COMMAND-BASED ПОЛИТИКА ROXY — одна сеть, много режимов, без забывания.
///
/// ИДЕЯ. Не учим задачи по очереди (стойка -> мяч -> ходьба): при таком
/// порядке сеть забывает предыдущее. Вместо этого каждый эпизод получает
/// КОМАНДУ (скорость + «в тебя бросают?»), и все режимы присутствуют в
/// каждом батче. Сеть обязана держать их одновременно.
///
/// НАБЛЮДЕНИЯ: 32 (контракт Гейта/спасения) + 2 команды = 34.
/// Две команды добавлены В КОНЕЦ, а не в середину: входной слой старого
/// чекпоинта расширяется двумя нулевыми столбцами, и при команде 0
/// поведение сети в точности прежнее. Это позволяет продолжить обучение
/// с чекпоинта «спасение» без потери весов (см. Tools/make_cmd_init.py).
///
/// ДЕЙСТВИЯ: 12 (6 суставов ног × 2 канала), как в Гейте.
///
/// РЕЖИМЫ И НАГРАДЫ:
///   Stand    : высота таза + вертикальность (за секунду)
///   Rescue   : то же + шаг-спасение (+0.5) + возврат (+1.0), штраф за
///              «перетерпела удар без шага» (−0.3), падение (−1.0)
///   Walk     : скорость по Walker-формуле + постановка стопы впереди таза
///              + амплитуда бедра + push-off коленом и бедром
///   WalkHit  : объединение Walk и Rescue
/// </summary>
public class RoxyCommandAgent : Agent
{
    [Header("Тело")]
    public RagdollRig rig;
    public RoxyMuscles muscles;
    public RoxyBalance balance;
    public BallShooter shooter;
    public RoxyCommands commands;

    [Header("Эпизод")]
    public float episodeSeconds = 15f;

    [Header("Терминаторы")]
    public float maxTiltDeg = 40f;
    [Range(0.3f, 0.95f)] public float fallHeightFrac = 0.65f;
    public float maxFootOffSeconds = 4.0f;

    [Header("Стойка")]
    public float heightWeight = 1.0f;
    public float uprightWeight = 1.0f;

    [Header("Спасение")]
    public float rescueStepReward = 0.5f;
    public float recoverReward = 1.0f;
    public float fallPenalty = 1.0f;
    public float noStepPenalty = 0.3f;
    [Range(0f, 1f)] public float stanceScaleDuringHit = 0.2f;
    public float stepLift = 0.05f;
    public float stepShift = 0.05f;
    public float rescueWindow = 2.0f;
    public float recoveredTiltDeg = 8f;
    [Range(0.5f, 1f)] public float recoveredHeightFrac = 0.95f;
    public float recoveredHoldSeconds = 0.25f;

    [Header("Ходьба")]
    public float maxWalkingSpeed = 0.8f;
    public float hipFwdDeg = 25f;
    public float kneeFwdDeg = 30f;
    public float ankleFwdDeg = 14f;
    public float hipRangeMinDeg = 15f;
    public float hipRangeGoodDeg = 30f;
    public float hipRangeLowPenalty = 0.2f;
    public float hipRangeGoodReward = 0.6f;
    public float strideReward = 1.0f;
    public float strideMinMeters = 0.04f;
    public float strideGoodMeters = 0.15f;
    public float pushOffRewardPerDeg = 0.02f;
    public float pushOffPayMaxDeg = 15f;
    public float hipExtRewardPerDeg = 0.5f;
    public float hipExtPayMaxDeg = 10f;
    public float hipExtLoadDeg = -10f;
    public float ankleRangeMaxDeg = 25f;
    public float ankleRangePenalty = 0.5f;
    public float slipPenalty = 1.2f;
    public float slipThreshold = 0.10f;
    public float gripReward = 0.25f;
    public float cadenceMaxHz = 2.0f;
    public float cadencePenalty = 0.2f;
    public float motionGateSpeed = 0.20f;

    public const int ObsSize = 34;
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
    public static int ActionSize => LegJoints.Length * 2;   // 12

    // ---- состояние ----
    class Leg
    {
        public bool down, armed;
        public float prevKnee, prevHip, prevAnkle;
        public float hipMin, hipMax, ankleMin, ankleMax;
        public float stanceMaxKnee, zoneKnee, zoneHip, bestKneeExt, bestHipExt;
        public float swingMaxKnee;
        public float lastHipRange, lastAnkleRange;
        public int steps;
        public float pushOffDeg;
        public int pushOffEvents;
    }

    Transform[] _legs, _toes;
    Quaternion[] _rest;
    Transform _chest;
    Rigidbody[] _footRb;
    Rigidbody[] _allRb;
    Leg[] _g;
    float[] _restFootY = new float[2];
    float _ankleRestL, _ankleRestR;

    float _startH, _episodeTime, _mz, _prevZ;
    int _episodeIndex, _decision;
    int _falls, _success;
    float _maxHold;

    bool _hit, _stepDone, _recoverDone, _noStepPenalized;
    float _timeSinceHit, _recoverTimer, _footOffTime;
    Vector3[] _footAtHit = new Vector3[2];
    float _cadenceEvents, _lastTouchZ, _lastReach, _lastStrideQ = 1f, _doubleSupport;

    public int HitsThisEpisode { get; private set; }
    public int RescueSteps { get; private set; }
    public int Recoveries { get; private set; }
    public int EpisodeIndex => _episodeIndex;
    public int FallCount => _falls;
    public int SuccessCount => _success;
    public float MaxHold => _maxHold;
    public float StandHeight { get; private set; }
    public float PelvisHeight => rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f;
    public Vector3 PelvisPos => rig != null && rig.pelvis != null ? rig.pelvis.position : Vector3.zero;
    public float Meters => _mz;
    public float CurrentSpeed => commands != null ? commands.desiredSpeed : 0f;
    public int ModeCode => commands != null ? (int)commands.mode : 0;
    public float TiltDeg => Mathf.Acos(Mathf.Clamp(Vector3.Dot(TorsoUp, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;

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

    public bool FootDown(int i) => OnGround(_legs[4 + i]);
    public float FootHeight(int i) => _legs[4 + i] != null ? _legs[4 + i].position.y : 0f;
    public Vector3 FootPos(int i) => _legs[4 + i] != null ? _legs[4 + i].position : Vector3.zero;
    public float HipAngleDeg(int leg) { return HipAngle(leg); }
    public float KneeFlexDeg(int leg) { return KneeFlex(leg); }
    public float AnkleDevDeg(int leg) { return Mathf.Abs(AnkleFlex(leg) - (leg == 0 ? _ankleRestL : _ankleRestR)); }

    // ---------------------------------------------------------------
    public override void Initialize()
    {
        if (rig == null) rig = GetComponent<RagdollRig>();
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();
        if (balance == null) balance = GetComponent<RoxyBalance>();
        rig.EnsureInit(); muscles.EnsureInit(); balance.EnsureInit();

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        _legs = new Transform[LegJoints.Length];
        for (int i = 0; i < LegJoints.Length; i++) _legs[i] = FindBone(transform, LegJoints[i]);
        _rest = new Quaternion[LegJoints.Length];
        _toes = new Transform[2];
        _toes[0] = FindBone(transform, "Left Toe");
        _toes[1] = FindBone(transform, "Right Toe");
        _chest = FindBone(transform, "Chest");

        _footRb = new Rigidbody[2];
        _footRb[0] = _legs[4] != null ? _legs[4].GetComponent<Rigidbody>() : null;
        _footRb[1] = _legs[5] != null ? _legs[5].GetComponent<Rigidbody>() : null;
        _allRb = rig.bodies;
        _g = new Leg[] { new Leg(), new Leg() };

        if (commands == null) commands = FindObjectOfType<RoxyCommands>();
        if (commands == null) commands = gameObject.AddComponent<RoxyCommands>();
        if (shooter == null) shooter = FindObjectOfType<BallShooter>();
        if (shooter != null)
        {
            if (shooter.target == null) shooter.target = transform;
            shooter.OnHit += HandleBallHit;
        }

        Debug.Log($"[CMD] наблюдений {ObsSize}, действий {ActionSize}, " +
                  $"мышц {muscles.Count}, лодыжка {muscles.ankleForceScale:P0}, " +
                  $"режимы: stand {commands.standWeight:P0} rescue {commands.rescueWeight:P0} " +
                  $"walk {commands.walkWeight:P0} walkHit {commands.walkHitWeight:P0}");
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

        // ---- команда на этот эпизод ----
        if (commands != null) commands.SampleMode();
        if (shooter != null)
        {
            shooter.autoFire = commands != null && commands.ballsEnabled;
            shooter.ResetForEpisode();
        }

        if (rig.frozen) rig.SetFrozen(false);
        rig.ResetPose();
        muscles.PrepareForStance();
        Physics.SyncTransforms();

        foreach (var j in AllJoints) muscles.SetActivation(j, 0f);
        for (int i = 0; i < LegJoints.Length; i++)
            if (_legs[i] != null) _rest[i] = _legs[i].localRotation;
        for (int i = 0; i < 2; i++) _restFootY[i] = FootHeight(i);

        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        Physics.SyncTransforms();

        _startH = PelvisHeight;
        StandHeight = _startH;
        _ankleRestL = AnkleFlex(0);
        _ankleRestR = AnkleFlex(1);
        if (balance != null) balance.ResetState();

        _hit = false; _stepDone = false; _recoverDone = false; _noStepPenalized = false;
        _timeSinceHit = 99f; _recoverTimer = 0f; _footOffTime = 0f;
        HitsThisEpisode = 0; RescueSteps = 0; Recoveries = 0;
        _mz = 0f; _prevZ = PelvisPos.z; _lastTouchZ = _prevZ;
        _cadenceEvents = 0; _lastReach = 0f; _lastStrideQ = 1f; _doubleSupport = 0f;

        for (int i = 0; i < 2; i++)
        {
            var g = _g[i] = new Leg();
            g.prevKnee = KneeFlex(i);
            g.prevHip = HipAngle(i);
            g.prevAnkle = AnkleFlex(i);
            g.hipMin = g.hipMax = g.prevHip;
            g.ankleMin = g.ankleMax = g.prevAnkle;
            g.down = true;
        }

        if (_episodeIndex % 20 == 1)
            Debug.Log($"[CMD] эпизод #{_episodeIndex}: режим {commands.mode} " +
                      $"(speed {commands.desiredSpeed:F2}, balls {commands.ballsEnabled}), " +
                      $"таз {_startH:F3}");
    }

    void HandleBallHit()
    {
        HitsThisEpisode++;
        _hit = true;
        _timeSinceHit = 0f;
        _stepDone = false;
        _recoverDone = false;
        _noStepPenalized = false;
        _recoverTimer = 0f;
        for (int i = 0; i < 2; i++) _footAtHit[i] = FootPos(i);
    }

    // ---------------------------------------------------------------
    public override void CollectObservations(VectorSensor sensor)
    {
        // 18: углы суставов от позы стойки (контракт Гейта)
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

        sensor.AddObservation(Mathf.Clamp((balance != null ? balance.comError : 0f) / 0.2f, 0f, 1f));

        sensor.AddObservation(Mathf.Clamp(FootHeight(0), 0f, 1f));
        sensor.AddObservation(Mathf.Clamp(FootHeight(1), 0f, 1f));
        sensor.AddObservation(FootDown(0) ? 1f : 0f);
        sensor.AddObservation(FootDown(1) ? 1f : 0f);

        var rb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        Vector3 v = rb != null ? rb.linearVelocity : Vector3.zero;
        sensor.AddObservation(Mathf.Clamp(v.x / 2f, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(v.y / 2f, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(v.z / 2f, -1f, 1f));

        // ---- КОМАНДЫ (две последние: именно они расширяют вход 32 -> 34) ----
        sensor.AddObservation(commands != null ? commands.SpeedObservation : 0f);
        sensor.AddObservation(commands != null ? commands.BallsObservation : 0f);
    }

    bool OnGround(Transform foot)
    {
        if (foot == null) return false;
        return Physics.Raycast(foot.position + Vector3.up * 0.05f, Vector3.down, 0.16f);
    }

    float FootLift(int i) => FootHeight(i) - _restFootY[i];

    float KneeFlex(int leg)
    {
        var thigh = _legs[0 + leg]; var knee = _legs[2 + leg]; var foot = _legs[4 + leg];
        if (thigh == null || knee == null || foot == null) return 0f;
        Vector3 a = knee.position - thigh.position, b = foot.position - knee.position;
        if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) return 0f;
        return Vector3.Angle(a, b);
    }

    float HipAngle(int leg)
    {
        var thigh = _legs[0 + leg]; var knee = _legs[2 + leg];
        if (thigh == null || knee == null) return 0f;
        Vector3 d = knee.position - thigh.position;
        if (d.sqrMagnitude < 1e-8f) return 0f;
        return Mathf.Atan2(Vector3.Dot(d.normalized, Vector3.forward), -d.normalized.y) * Mathf.Rad2Deg;
    }

    float AnkleFlex(int leg)
    {
        var knee = _legs[2 + leg]; var foot = _legs[4 + leg];
        if (knee == null || foot == null || _toes[leg] == null) return 0f;
        Vector3 a = foot.position - knee.position, b = _toes[leg].position - foot.position;
        if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) return 0f;
        return Vector3.Angle(a, b);
    }

    Vector3 AvgVelocity()
    {
        Vector3 s = Vector3.zero; int n = 0;
        if (_allRb == null) return Vector3.zero;
        for (int i = 0; i < _allRb.Length; i++)
        {
            if (_allRb[i] == null) continue;
            s += _allRb[i].linearVelocity; n++;
        }
        return n > 0 ? s / n : Vector3.zero;
    }

    float MatchVelocity(float goalSpeed, Vector3 actual)
    {
        Vector3 goal = Vector3.forward * goalSpeed;
        float vmax = Mathf.Max(0.1f, maxWalkingSpeed);
        float d = Mathf.Clamp(Vector3.Distance(actual, goal), 0f, vmax);
        float x = d / vmax;
        return Mathf.Pow(1f - x * x, 2f);
    }

    float CapFwd(int i)
    {
        switch (i)
        {
            case 0: case 1: return hipFwdDeg;
            case 2: case 3: return kneeFwdDeg;
            default: return ankleFwdDeg;
        }
    }

    // ---------------------------------------------------------------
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
            float fwd = Mathf.Clamp(a[b + 0], -1f, 1f) * CapFwd(i);
            muscles.SetTarget2D(LegJoints[i], fwd, 0f);
        }

        float h = PelvisHeight;
        float hFrac = _startH > 0.01f ? Mathf.Clamp01(h / _startH) : 0f;
        float upright = Mathf.Clamp01(Vector3.Dot(TorsoUp, Vector3.up));
        bool walking = commands != null && (commands.mode == RoxyCommands.Mode.Walk ||
                                            commands.mode == RoxyCommands.Mode.WalkHit);

        // ===== 1. СТОЙКА =====
        if (!walking)
        {
            bool inWindow = _hit && !_stepDone && _timeSinceHit <= rescueWindow;
            float scale = inWindow ? stanceScaleDuringHit : 1f;
            AddReward((heightWeight * hFrac + uprightWeight * upright) * dt * scale);
        }

        // ===== 2. ХОДЬБА =====
        if (walking) WalkRewards(dt);

        // ===== 3. СПАСЕНИЕ (в любом режиме, если были удары) =====
        RescueRewards(dt, h, hFrac);

        // ===== 4. ПАДЕНИЕ =====
        bool lDown = FootDown(0), rDown = FootDown(1);
        if (lDown && rDown) _footOffTime = 0f; else _footOffTime += dt;

        bool fell = TiltDeg > maxTiltDeg
                    || h < _startH * fallHeightFrac
                    || (!walking && _footOffTime > maxFootOffSeconds);

        if (fell)
        {
            _falls++;
            AddReward(-fallPenalty);
            if (_episodeIndex % 10 == 0)
                Debug.Log($"[CMD-END] #{_episodeIndex} падение {_episodeTime:F2} с " +
                          $"({commands.mode}), наклон {TiltDeg:F1}°, таз {h:F3}, " +
                          $"метров {_mz:F2}");
            EndEpisode();
            return;
        }

        float z = PelvisPos.z;
        _mz += Mathf.Max(0f, z - _prevZ);
        _prevZ = z;

        if (_episodeTime >= episodeSeconds)
        {
            _success++;
            if (_episodeTime > _maxHold) _maxHold = _episodeTime;
            if (_episodeIndex % 10 == 0)
                Debug.Log($"[CMD-OK] #{_episodeIndex} дожил {_episodeTime:F1} с " +
                          $"({commands.mode}), метров {_mz:F2}, ударов {HitsThisEpisode}, " +
                          $"шагов {RescueSteps}, возвратов {Recoveries}, " +
                          $"награда {GetCumulativeReward():F1}");
            EndEpisode();
        }
    }

    // ---------------- награды ходьбы ----------------
    void WalkRewards(float dt)
    {
        float speed = commands.desiredSpeed;
        Vector3 avg = AvgVelocity();
        float match = MatchVelocity(speed, avg);

        Vector3 headFwd = _chest != null ? _chest.forward : Vector3.forward;
        headFwd.y = 0f;
        float lookAt = (Vector3.Dot(Vector3.forward, headFwd.normalized) + 1f) * 0.5f;
        AddReward(match * lookAt);

        float fwdSpeed = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>().linearVelocity.z : 0f;
        float gate = Mathf.Clamp01(fwdSpeed / Mathf.Max(0.01f, motionGateSpeed));

        // двойная опора: перекат — это ДОЛГАЯ двойная опора
        bool d0 = FootDown(0), d1 = FootDown(1);
        if (d0 && d1 && fwdSpeed > 0.10f) _doubleSupport += dt;
        else _doubleSupport = Mathf.Max(0f, _doubleSupport - 2f * dt);

        float pushOff = 0f, hipGood = 0f, hipLow = 0f, ankleOver = 0f;
        float strideGood = 0f, cadencePen = 0f, slip = 0f, flexPen = 0f;

        for (int k = 0; k < 2; k++)
        {
            var g = _g[k];
            bool down = k == 0 ? d0 : d1;
            float knee = KneeFlex(k), hip = HipAngle(k), ankle = AnkleFlex(k);
            float dKnee = g.prevKnee - knee;

            float relFwd = Vector3.Dot(FootPos(k) - PelvisPos, Vector3.forward);
            bool behind = relFwd < -0.02f;

            if (down)
            {
                if (knee >= 18f) g.armed = true;
                if (knee > g.stanceMaxKnee) g.stanceMaxKnee = knee;
                if (behind) g.zoneKnee = Mathf.Min(g.zoneKnee, knee);

                if (behind && g.armed)
                {
                    float kExt = Mathf.Max(0f, g.zoneKnee - knee);
                    float hExt = Mathf.Max(0f, hip - hipExtLoadDeg);
                    if (kExt > g.bestKneeExt)
                    {
                        float dP = Mathf.Min(kExt, pushOffPayMaxDeg) - Mathf.Min(g.bestKneeExt, pushOffPayMaxDeg);
                        if (dP > 0f) pushOff += pushOffRewardPerDeg * dP * gate;
                        g.bestKneeExt = kExt;
                    }
                    if (hExt > g.bestHipExt)
                    {
                        float dH = Mathf.Min(hExt, hipExtPayMaxDeg) - Mathf.Min(g.bestHipExt, hipExtPayMaxDeg);
                        if (dH > 0f) pushOff += hipExtRewardPerDeg * dH * gate;
                        g.bestHipExt = hExt;
                    }
                }
                else
                {
                    g.zoneKnee = knee;
                }

                if (knee > 18f && dKnee < 0f) flexPen += 0.06f * Mathf.Min(-dKnee, 6f) * gate;

                if (down) slip = Mathf.Max(slip, _footRb[k] != null ? HorizontalSpeed(_footRb[k]) : 0f);
            }
            else
            {
                g.armed = false;
            }

            if (!down && knee > g.swingMaxKnee) g.swingMaxKnee = knee;

            if (hip < g.hipMin) g.hipMin = hip;
            if (hip > g.hipMax) g.hipMax = hip;
            if (ankle < g.ankleMin) g.ankleMin = ankle;
            if (ankle > g.ankleMax) g.ankleMax = ankle;

            bool touch = !g.down && down;
            if (touch)
            {
                float hipRange = Mathf.Max(0f, g.hipMax - g.hipMin);
                float ankRange = Mathf.Max(0f, g.ankleMax - g.ankleMin);
                g.lastHipRange = hipRange;
                g.lastAnkleRange = ankRange;
                g.steps++;

                if (g.steps > 1)
                {
                    float reach = Vector3.Dot(FootPos(k) - PelvisPos, Vector3.forward);
                    _lastReach = reach;
                    float sq = Mathf.Clamp01((reach - strideMinMeters) /
                                             Mathf.Max(0.01f, strideGoodMeters - strideMinMeters));
                    strideGood += sq * gate;
                    _lastStrideQ = Mathf.Lerp(0.25f, 1f, sq);

                    if (hipRange < hipRangeMinDeg) hipLow += 1f;
                    hipGood += gate * Mathf.Clamp01((hipRange - hipRangeMinDeg) /
                                                    Mathf.Max(1f, hipRangeGoodDeg - hipRangeMinDeg));
                    if (ankRange > ankleRangeMaxDeg) ankleOver += 1f;

                    _cadenceEvents++;
                    float cadence = _cadenceEvents / Mathf.Max(0.05f, _episodeTime);
                    if (cadence > cadenceMaxHz)
                        cadencePen += cadencePenalty * Mathf.Clamp01((cadence - cadenceMaxHz) / cadenceMaxHz);
                }
                g.hipMin = g.hipMax = hip;
                g.ankleMin = g.ankleMax = ankle;
            }

            if (g.down && !down) { g.bestKneeExt = 0f; g.bestHipExt = 0f; g.stanceMaxKnee = knee; g.zoneKnee = knee; }
            g.prevKnee = knee; g.prevHip = hip; g.prevAnkle = ankle; g.down = down;
        }

        float q = _lastStrideQ;
        AddReward(pushOff * q);
        AddReward(-flexPen);
        AddReward(strideReward * strideGood);
        AddReward(hipRangeGoodReward * hipGood * q);
        AddReward(-hipRangeLowPenalty * hipLow);
        AddReward(-ankleRangePenalty * ankleOver);
        AddReward(-cadencePen);

        if (slip > slipThreshold) AddReward(-slipPenalty * (slip - slipThreshold) * gate);
        float grip = 1f - Mathf.Clamp01((slip - 0.10f) / 0.20f);
        AddReward(gripReward * grip * gate * ((d0 != d1) ? 1f : 0f));

        if (_doubleSupport > 0.25f)
            AddReward(-0.2f * Mathf.Clamp01((_doubleSupport - 0.25f) / 0.35f) * gate);
    }

    static float HorizontalSpeed(Rigidbody rb)
    {
        Vector3 v = rb.linearVelocity; v.y = 0f; return v.magnitude;
    }

    // ---------------- награды спасения ----------------
    void RescueRewards(float dt, float h, float hFrac)
    {
        bool lDown = FootDown(0), rDown = FootDown(1);

        if (_hit && !_stepDone && _timeSinceHit <= rescueWindow)
        {
            for (int i = 0; i < 2; i++)
            {
                bool down = i == 0 ? lDown : rDown;
                if (down) continue;
                float lift = FootLift(i);
                Vector3 d = FootPos(i) - _footAtHit[i]; d.y = 0f;
                if (lift >= stepLift && d.magnitude >= stepShift)
                {
                    _stepDone = true;
                    RescueSteps++;
                    AddReward(rescueStepReward);
                }
            }
        }

        if (_hit && !_stepDone && !_noStepPenalized && _timeSinceHit > rescueWindow)
        {
            _noStepPenalized = true;
            AddReward(-noStepPenalty);
        }

        if (_hit && _stepDone && !_recoverDone)
        {
            bool ok = lDown && rDown && h >= _startH * recoveredHeightFrac && TiltDeg <= recoveredTiltDeg;
            if (ok) _recoverTimer += dt; else _recoverTimer = 0f;
            if (_recoverTimer >= recoveredHoldSeconds)
            {
                _recoverDone = true;
                Recoveries++;
                AddReward(recoverReward);
            }
        }
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var c = actionsOut.ContinuousActions;
        for (int i = 0; i < c.Length; i++) c[i] = 0f;
    }
}
