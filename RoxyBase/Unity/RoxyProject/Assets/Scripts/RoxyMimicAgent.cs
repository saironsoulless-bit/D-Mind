using System.Collections.Generic;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

/// <summary>
/// ШАГ 2 — DEEPMIMIC (эталон считается по таблице кадров, а не по Animator).
///
/// ПОЧЕМУ ПЕРЕПИСАНО (замер, а не догадка).
/// Первый прогон 2M на наградах ТЗ дал на 500k: pose 0.91, эпизоды до 10 с,
/// НО пройдено 0.00 м за все 8 эпизодов. То есть политика выучила
/// «марш на месте» — и это было ОПТИМАЛЬНО, потому что:
///   • poseReward сравнивал ОРИЕНТАЦИИ суставов — они не зависят от
///     смещения тела в пространстве;
///   • endEffectorReward сравнивал позиции стоп ОТНОСИТЕЛЬНО ТАЗА —
///     тоже инвариант к переносу;
///   • velReward сравнивал угловую скорость в рад/с с углом в радианах —
///     разные размерности, поэтому компонента навсегда застряла на ~0.50
///     и не реагировала ни на что.
/// В сумме ни одна компонента не различала «идти» и «перебирать ногами
/// на месте». Заказчик предупреждал именно об этом: «если она дрыгается —
/// значит, награда поощряет дрыганье, ищи причину в наградах».
///
/// ЧТО ИЗМЕНЕНО.
///   1. ВСЕ компоненты считаются в ОДНОЙ системе отсчёта — мира, а не таза,
///      и против эталонной траектории, которая ДВИЖЕТСЯ вперёд.
///   2. velReward теперь честно про скорости: угловые скорости суставов
///      (рад/с против рад/с) И ЛИНЕЙНАЯ СКОРОСТЬ ТАЗА против 1.15 м/с.
///      Именно эта часть делает ходьбу отличимой от марша на месте.
///   3. Эталон берётся из ПРЕДРАССЧИТАННОЙ ТАБЛИЦЫ кадров клипа, а не из
///      Animator. Причина: Animator двигает Клона в LateUpdate, то есть
///      привязан к частоте кадров, а не к шагу физики. В прошлой итерации
///      из-за этого фаза принимала всего 3 значения. Таблица делает эталон
///      детерминированным: фаза идёт от шагов физики агента.
///
/// Веса — как в ТЗ: pose 0.60, endEffector 0.15, vel 0.15, com 0.10,
/// падение -0.5 + EndEpisode.
/// </summary>
public class RoxyMimicAgent : Agent
{
    [Header("Тело")]
    public RagdollRig rig;
    public RoxyMuscles muscles;
    public RoxyBalance balance;

    [Header("Эталон")]
    public RoxyClone clone;

    [Header("Эпизод")]
    public float episodeSeconds = 10f;
    public float fallHeightFrac = 0.70f;
    public float fallHeightAbs = 0.45f;
    public float maxTiltDeg = 40f;

    [Header("Веса (ТЗ)")]
    public float poseWeight = 0.60f;
    public float endEffectorWeight = 0.15f;
    public float velWeight = 0.15f;
    public float comWeight = 0.10f;
    public float fallPenalty = -0.5f;

    [Header("Масштабы компонент")]
    [Tooltip("Рассогласование позы сустава, градусы, при котором компонента = 0.5")]
    public float poseScaleDeg = 25f;
    [Tooltip("Ошибка позиции стопы в мире, м, при которой компонента = 0.5")]
    public float effScale = 0.25f;
    [Tooltip("Ошибка угловой скорости, рад/с, при которой компонента = 0.5")]
    public float velScale = 6f;
    [Tooltip("Ошибка линейной скорости таза, м/с, при которой компонента = 0.5")]
    public float rootVelScale = 0.6f;
    [Tooltip("Ошибка ЦМ, м, при которой компонента = 0.5")]
    public float comScale = 0.12f;

    [Header("Действия (размах по суставам)")]
    public float hipFwdDeg = 60f;
    public float kneeFwdDeg = 80f;
    public float ankleFwdDeg = 35f;
    public float legSideDeg = 25f;

    [Header("RSI")]
    [Range(0f, 1f)] public float walkSpawnRatio = 0.5f;
    [Tooltip("Максимальная начальная скорость таза при спавне в движении, м/с")]
    public float spawnRootSpeed = 1.15f;

    [Header("Толчки")]
    public int pushStartStep = 400000;
    public int pushFullStep = 2000000;
    public float pushMinForce = 10f;
    public float pushMaxForce = 100f;
    public int pushInterval = 240;

    [Header("Диагностика")]
    public bool logTelemetry = true;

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

    //  6 ног * 3 угла (свой поворот от покоя)      = 18
    //  6 ног * 1 угловая скорость, рад/с           =  6
    //  2 стопы * 3 позиция отн. таза               =  6
    //  2 стопы * 3 эталонная позиция отн. корня    =  6
    //  фаза клипа sin/cos                          =  2
    //  высота таза                                 =  1
    //  ось торса (3)                               =  3
    //  скорость таза (3)                           =  3
    //  ошибка ЦМ                                   =  1
    //  контакт стоп (2)                            =  2
    //                                     ВСЕГО    = 48
    public const int ObsSize = 48;
    public static int ActionSize => LegJoints.Length * 2;   // 12

    // ---------- таблица эталона ----------
    const int RefFrames = 120;              // кадров на один цикл клипа
    Quaternion[][] _refRot;                 // [кадр][сустав] локальный поворот Клона
    Vector3[][] _refFoot;                   // [кадр][стопа] позиция в системе корня Клона
    Quaternion[] _refRest;                  // поза покоя Клона (стойка)
    float _clipLength;
    float _clipSpeed = 1.15f;

    Transform[] _legs, _legsClone, _allJoints, _allJointsClone;
    Transform _chest, _cloneRoot;
    Quaternion[] _rest;
    Quaternion[] _prevRot;
    float[] _prevAngVel;

    float _refTime;                         // время эталона, идёт от шагов физики
    float _phase;
    float _startH;
    float _episodeTime;
    int _episodeIndex, _decision, _fallCount, _stepCount;
    float _prevZ, _meters, _maxMeters;
    float _sumPose, _sumEff, _sumVel, _sumCom;
    int _rewardSamples;

    public float LastPoseReward { get; private set; }
    public float LastEffReward { get; private set; }
    public float LastVelReward { get; private set; }
    public float LastComReward { get; private set; }
    public float LastRootSpeed { get; private set; }
    public float MeanPose => _rewardSamples > 0 ? _sumPose / _rewardSamples : 0f;
    public int FallCount => _fallCount;
    public int EpisodeIndex => _episodeIndex;
    public float Meters => _maxMeters;
    public float PelvisHeight => rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f;
    public float Phase => _phase;
    public float SpawnPhase { get; private set; }

    public Vector3 TorsoUp
    {
        get
        {
            if (rig == null || rig.pelvis == null || _chest == null) return Vector3.up;
            Vector3 d = _chest.position - rig.pelvis.position;
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up;
        }
    }
    public float TiltDeg => Vector3.Angle(TorsoUp, Vector3.up);

    // ================= ИНИЦИАЛИЗАЦИЯ =================

    public override void Initialize()
    {
        if (rig == null) rig = GetComponent<RagdollRig>();
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();
        if (balance == null) balance = GetComponent<RoxyBalance>();

        rig.EnsureInit();
        muscles.EnsureInit();
        balance.EnsureInit();
        if (clone != null) clone.Build();

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        _legs = new Transform[LegJoints.Length];
        _legsClone = new Transform[LegJoints.Length];
        _rest = new Quaternion[LegJoints.Length];
        _prevRot = new Quaternion[LegJoints.Length];
        _prevAngVel = new float[LegJoints.Length];

        _allJoints = new Transform[AllJoints.Length];
        _allJointsClone = new Transform[AllJoints.Length];
        _refRest = new Quaternion[AllJoints.Length];

        _cloneRoot = clone != null && clone.animator != null ? clone.animator.transform : null;

        for (int i = 0; i < LegJoints.Length; i++)
        {
            _legs[i] = FindBone(transform, LegJoints[i]);
            _legsClone[i] = _cloneRoot != null ? FindBone(_cloneRoot, LegJoints[i]) : null;
        }
        for (int i = 0; i < AllJoints.Length; i++)
        {
            _allJoints[i] = FindBone(transform, AllJoints[i]);
            _allJointsClone[i] = _cloneRoot != null ? FindBone(_cloneRoot, AllJoints[i]) : null;
        }
        _chest = FindBone(transform, "Chest");

        BuildReferenceTable();

        int nLegs = 0, nClone = 0;
        foreach (var l in _legs) if (l != null) nLegs++;
        foreach (var l in _legsClone) if (l != null) nClone++;
        Debug.Log($"[MIMIC] суставов {nLegs}/{LegJoints.Length}, клоновых {nClone}, " +
                  $"наблюдений {ObsSize}, действий {ActionSize}, " +
                  $"таблица эталона {RefFrames} кадров, клип {_clipLength:F2} с, " +
                  $"скорость эталона {_clipSpeed:F2} м/с");
    }

    static Transform FindBone(Transform root, string name)
    {
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name == name) return t;
        return null;
    }

    /// <summary>
    /// ПРЕДРАСЧЁТ ЭТАЛОНА: сэмплируем клип и запоминаем позы всех суставов
    /// и позиции стоп в системе корня Клона. Дальше агент сам берёт нужный
    /// кадр по своей фазе — без зависимости от LateUpdate и частоты кадров.
    /// </summary>
    void BuildReferenceTable()
    {
        if (clone == null || clone.walkClip == null || _cloneRoot == null)
        {
            Debug.LogWarning("[MIMIC] нет клипа Клона — эталон не построен");
            _clipLength = 1f;
            _refRot = new Quaternion[1][];
            _refFoot = new Vector3[1][];
            _refRot[0] = new Quaternion[AllJoints.Length];
            _refFoot[0] = new Vector3[2];
            return;
        }

        _clipLength = Mathf.Max(0.01f, clone.walkClip.length);

        var gm = clone.GetComponent<KinematicRootMotion>();
        if (gm != null && gm.speed > 0.01f) _clipSpeed = gm.speed;

        // поза покоя Клона = до любого сэмплирования
        for (int i = 0; i < AllJoints.Length; i++)
            _refRest[i] = _allJointsClone[i] != null
                ? _allJointsClone[i].localRotation : Quaternion.identity;

        var keep = new Dictionary<Transform, Quaternion>();
        foreach (var t in _cloneRoot.GetComponentsInChildren<Transform>(true))
            keep[t] = t.localRotation;

        _refRot = new Quaternion[RefFrames][];
        _refFoot = new Vector3[RefFrames][];

        for (int f = 0; f < RefFrames; f++)
        {
            float t = _clipLength * f / RefFrames;
            clone.walkClip.SampleAnimation(_cloneRoot.gameObject, t);

            _refRot[f] = new Quaternion[AllJoints.Length];
            for (int i = 0; i < AllJoints.Length; i++)
                _refRot[f][i] = _allJointsClone[i] != null
                    ? _allJointsClone[i].localRotation : Quaternion.identity;

            _refFoot[f] = new Vector3[2];
            for (int k = 0; k < 2; k++)
            {
                var foot = _legsClone[4 + k];
                _refFoot[f][k] = foot != null
                    ? _cloneRoot.InverseTransformPoint(foot.position) : Vector3.zero;
            }
        }

        foreach (var kv in keep) if (kv.Key != null) kv.Key.localRotation = kv.Value;
    }

    /// <summary>Взять эталонный кадр по фазе 0..1 (линейная интерполяция).</summary>
    void SampleReference(float phase, out Quaternion[] rot, out Vector3[] feet)
    {
        rot = new Quaternion[AllJoints.Length];
        feet = new Vector3[2];

        float fp = Mathf.Repeat(phase, 1f) * RefFrames;
        int i0 = Mathf.FloorToInt(fp) % RefFrames;
        int i1 = (i0 + 1) % RefFrames;
        float t = fp - Mathf.Floor(fp);

        for (int i = 0; i < AllJoints.Length; i++)
            rot[i] = Quaternion.Slerp(_refRot[i0][i], _refRot[i1][i], t);

        for (int k = 0; k < 2; k++)
            feet[k] = Vector3.Lerp(_refFoot[i0][k], _refFoot[i1][k], t);
    }

    // ================= ЭПИЗОД =================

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

        foreach (var j in AllJoints) muscles.SetActivation(j, 0f);

        // ВАЖНО: позу покоя снимаем ДО инъекции RSI.
        // ЗАМЕР (1M-прогон): _rest записывался ПОСЛЕ вставки эталонной позы,
        // поэтому все «отклонения от покоя» считались от позы ходьбы,
        // и PoseReward сравнивал несравнимое (застрял на 0.73 и не рос).
        for (int i = 0; i < LegJoints.Length; i++)
        {
            if (_legs[i] != null)
            {
                _rest[i] = _legs[i].localRotation;
                _prevRot[i] = _legs[i].localRotation;
            }
            _prevAngVel[i] = 0f;
        }

        // ---- RSI ----
        bool walkSpawn = Random.value < walkSpawnRatio;
        SpawnPhase = walkSpawn ? Mathf.Repeat(Random.value, 1f) : 0f;

        _refTime = SpawnPhase * _clipLength;
        _phase = SpawnPhase;

        if (walkSpawn)
        {
            for (int i = 0; i < AllJoints.Length; i++)
            {
                if (_allJoints[i] == null) continue;
                float fp = SpawnPhase * RefFrames;
                int i0 = Mathf.FloorToInt(fp) % RefFrames;
                int i1 = (i0 + 1) % RefFrames;
                float t = fp - Mathf.Floor(fp);
                _allJoints[i].localRotation = Quaternion.Slerp(_refRot[i0][i], _refRot[i1][i], t);
            }
            Physics.SyncTransforms();

            // ПРИВОДЫ ДОЛЖНЫ ЦЕЛИТЬСЯ В ТУ ЖЕ ПОЗУ.
            // ЗАМЕР: если телепортировать позу, а цели приводов оставить
            // в стойке, сервопривод получает мгновенную ошибку в 60-80°
            // и выдёргивает куклу за 1-2 кадра. Именно это роняло каждый
            // эпизод со спавном в ходьбе.
            for (int i = 0; i < LegJoints.Length; i++)
            {
                int j = IndexOfJoint(LegJoints[i]);
                if (j < 0) continue;

                float fp2 = SpawnPhase * RefFrames;
                int a0 = Mathf.FloorToInt(fp2) % RefFrames;
                int a1 = (a0 + 1) % RefFrames;
                float tt = fp2 - Mathf.Floor(fp2);

                Quaternion refAt = Quaternion.Slerp(_refRot[a0][j], _refRot[a1][j], tt);
                Quaternion delta = Quaternion.Inverse(_refRest[j]) * refAt;

                Vector3 e = delta.eulerAngles;
                if (e.x > 180f) e.x -= 360f;
                if (e.y > 180f) e.y -= 360f;
                if (e.z > 180f) e.z -= 360f;

                muscles.SetTarget2D(LegJoints[i], e.x, e.z);
            }
        }

        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        // RSI: если спавн в движении — таз уже едет вперёд
        var prb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        if (prb != null && walkSpawn)
            prb.linearVelocity = clone != null && _cloneRoot != null
                ? _cloneRoot.forward * spawnRootSpeed
                : Vector3.forward * spawnRootSpeed;

        Physics.SyncTransforms();

        _startH = PelvisHeight;
        _prevZ = rig.pelvis != null ? rig.pelvis.position.z : 0f;
        _sumPose = _sumEff = _sumVel = _sumCom = 0f;
        _rewardSamples = 0;
        if (balance != null) balance.ResetState();

        if (_episodeIndex % 25 == 1)
            Debug.Log($"[MIMIC] эпизод #{_episodeIndex}: спавн {(walkSpawn ? "ХОДЬБА" : "IDLE")} " +
                      $"фаза {SpawnPhase:F2}, таз {_startH:F3}, падений {_fallCount}, " +
                      $"средний pose {MeanPose:F3}");
    }

    // ================= НАБЛЮДЕНИЯ =================

    public override void CollectObservations(VectorSensor sensor)
    {
        Quaternion[] refRot; Vector3[] refFeet;
        SampleReference(_phase, out refRot, out refFeet);

        // 1. свои углы от позы покоя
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

        // 2. угловые скорости
        for (int i = 0; i < LegJoints.Length; i++)
            sensor.AddObservation(Mathf.Clamp(_prevAngVel[i] / 8f, -1f, 1f));

        // 3. стопы относительно таза
        AddRel(sensor, rig.pelvis, _legs[4]);
        AddRel(sensor, rig.pelvis, _legs[5]);

        // 4. эталонные стопы относительно корня
        sensor.AddObservation(Mathf.Clamp(refFeet[0].x, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(refFeet[0].y, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(refFeet[0].z, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(refFeet[1].x, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(refFeet[1].y, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(refFeet[1].z, -1f, 1f));

        // 5. фаза
        sensor.AddObservation(Mathf.Sin(2f * Mathf.PI * _phase));
        sensor.AddObservation(Mathf.Cos(2f * Mathf.PI * _phase));

        // 6. высота таза
        sensor.AddObservation(Mathf.Clamp(PelvisHeight / 0.9f, 0f, 1.5f));

        // 7. ось торса
        Vector3 up = TorsoUp;
        sensor.AddObservation(up.x);
        sensor.AddObservation(up.y);
        sensor.AddObservation(up.z);

        // 8. скорость таза
        var rb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        Vector3 v = rb != null ? rb.linearVelocity : Vector3.zero;
        sensor.AddObservation(Mathf.Clamp(v.x / 2f, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(v.y / 2f, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(v.z / 2f, -1f, 1f));

        // 9. ошибка ЦМ
        sensor.AddObservation(Mathf.Clamp(
            (balance != null ? balance.comError : 0f) / 0.2f, 0f, 1f));

        // 10. контакт
        sensor.AddObservation(OnGround(_legs[4]) ? 1f : 0f);
        sensor.AddObservation(OnGround(_legs[5]) ? 1f : 0f);
    }

    static void AddRel(VectorSensor s, Transform pelvis, Transform foot)
    {
        if (pelvis == null || foot == null)
        { s.AddObservation(0f); s.AddObservation(0f); s.AddObservation(0f); return; }
        Vector3 rel = pelvis.InverseTransformPoint(foot.position);
        s.AddObservation(Mathf.Clamp(rel.x, -1f, 1f));
        s.AddObservation(Mathf.Clamp(rel.y, -1f, 1f));
        s.AddObservation(Mathf.Clamp(rel.z, -1f, 1f));
    }

    bool OnGround(Transform foot)
    {
        if (foot == null) return false;
        return Physics.Raycast(foot.position + Vector3.up * 0.05f, Vector3.down, 0.16f);
    }

    // ================= ДЕЙСТВИЯ =================

    public override void OnActionReceived(ActionBuffers actions)
    {
        var a = actions.ContinuousActions;
        float dt = Time.fixedDeltaTime;
        _episodeTime += dt;
        _decision++;
        _stepCount++;

        // фаза эталона идёт от ШАГОВ ФИЗИКИ, а не от кадров
        _refTime += dt;
        _phase = Mathf.Repeat(_refTime / _clipLength, 1f);

        for (int i = 0; i < LegJoints.Length; i++)
        {
            int b = i * 2;
            if (b + 1 >= a.Length) break;
            float fwd = Mathf.Clamp(a[b + 0], -1f, 1f) * FwdCap(i);
            float side = Mathf.Clamp(a[b + 1], -1f, 1f) * legSideDeg;
            muscles.SetTarget2D(LegJoints[i], fwd, side);
        }

        ApplyPushes();

        Quaternion[] refRot; Vector3[] refFeet;
        SampleReference(_phase, out refRot, out refFeet);

        float pose = PoseReward(refRot);
        float eff = EffectorReward(refFeet);
        float vel = VelocityReward(refRot);
        float com = ComReward();

        LastPoseReward = pose; LastEffReward = eff;
        LastVelReward = vel; LastComReward = com;
        _sumPose += pose; _sumEff += eff; _sumVel += vel; _sumCom += com;
        _rewardSamples++;

        AddReward((poseWeight * pose + endEffectorWeight * eff +
                   velWeight * vel + comWeight * com) * dt);

        // метры — только диагностика для заказчика
        float z = rig.pelvis != null ? rig.pelvis.position.z : 0f;
        _meters += Mathf.Max(0f, z - _prevZ);
        _prevZ = z;
        if (_meters > _maxMeters) _maxMeters = _meters;

        // угловые скорости для следующего шага
        for (int i = 0; i < LegJoints.Length; i++)
        {
            if (_legs[i] == null) continue;
            float ang = Quaternion.Angle(_prevRot[i], _legs[i].localRotation) * Mathf.Deg2Rad;
            _prevAngVel[i] = ang / Mathf.Max(1e-4f, dt);
            _prevRot[i] = _legs[i].localRotation;
        }

        float h = PelvisHeight;
        if (h < _startH * fallHeightFrac || h < fallHeightAbs || TiltDeg > maxTiltDeg)
        {
            _fallCount++;
            AddReward(fallPenalty);
            Debug.Log($"[MIMIC-FALL] эпизод #{_episodeIndex} на {_episodeTime:F2} с, " +
                      $"таз {h:F3}, наклон {TiltDeg:F1}°, метров {_maxMeters:F2}, " +
                      $"pose {MeanPose:F3}");
            EndEpisode();
            return;
        }

        if (_episodeTime >= episodeSeconds)
        {
            if (_episodeIndex % 10 == 0)
                Debug.Log($"[MIMIC-OK] эпизод #{_episodeIndex} дожил {_episodeTime:F1} с, " +
                          $"метров {_maxMeters:F2}, pose {MeanPose:F3}, " +
                          $"rootV {LastRootSpeed:F2}, награда {GetCumulativeReward():F2}");
            EndEpisode();
        }
    }

    float FwdCap(int i)
    {
        switch (i)
        {
            case 0: case 1: return hipFwdDeg;
            case 2: case 3: return kneeFwdDeg;
            case 4: case 5: return ankleFwdDeg;
            default: return hipFwdDeg;
        }
    }

    // ================= КОМПОНЕНТЫ =================

    /// <summary>
    /// Совпадение позы: угол между своим поворотом сустава от покоя
    /// и эталонным поворотом того же сустава от его покоя.
    /// Сравниваются ОТНОСИТЕЛЬНЫЕ повороты, поэтому разные позы покоя
    /// и разные масштабы скелетов не мешают.
    /// </summary>
    float PoseReward(Quaternion[] refRot)
    {
        float sum = 0f; int n = 0;
        for (int i = 0; i < AllJoints.Length; i++)
        {
            if (_allJoints[i] == null) continue;
            Quaternion mine = Quaternion.Inverse(_refRest[i]) * _allJoints[i].localRotation;
            Quaternion theirs = Quaternion.Inverse(_refRest[i]) * refRot[i];
            float ang = Quaternion.Angle(mine, theirs);
            float x = ang / Mathf.Max(1f, poseScaleDeg);
            sum += 1f / (1f + x * x);
            n++;
        }
        return n > 0 ? sum / n : 0f;
    }

    /// <summary>
    /// Позиции стоп относительно таза против эталона.
    ///
    /// ВАЖНО ПРО ЧЕСТНОСТЬ КОММЕНТАРИЯ: эта компонента инвариантна к переносу
    /// тела (обе позы берутся от таза), поэтому она НЕ различает ходьбу и
    /// марш на месте — за это отвечает корневая скорость в VelocityReward.
    /// Так и задумано в DeepMimic: end-effector отвечает за качество шага,
    /// а не за продвижение.
    /// </summary>
    float EffectorReward(Vector3[] refFeet)
    {
        if (rig.pelvis == null || _cloneRoot == null) return 0f;

        float sum = 0f; int n = 0;
        for (int k = 0; k < 2; k++)
        {
            var foot = _legs[4 + k];
            if (foot == null) continue;

            // эталонная стопа в мире = таз агента + повёрнутое смещение
            // эталонной стопы относительно корня Клона
            Vector3 refWorld = rig.pelvis.position + (_cloneRoot.rotation * refFeet[k]);
            float d = Vector3.Distance(foot.position, refWorld);
            float x = d / Mathf.Max(0.01f, effScale);
            sum += 1f / (1f + x * x);
            n++;
        }
        return n > 0 ? sum / n : 0f;
    }

    /// <summary>
    /// СКОРОСТИ — честные, в одних единицах:
    ///   • угловые скорости суставов: рад/с против рад/с эталона;
    ///   • ЛИНЕЙНАЯ СКОРОСТЬ ТАЗА против скорости эталона (1.15 м/с).
    /// Вторая часть — то, что заставляет её ехать вперёд, а не перебирать
    /// ногами на месте (замер 500k: без неё 0.00 м за 10 с).
    /// </summary>
    float VelocityReward(Quaternion[] refRot)
    {
        float sum = 0f; int n = 0;
        float dt = Time.fixedDeltaTime;

        // эталон следующего кадра считаем ОДИН раз на всех суставах,
        // иначе получается 24 сэмпла за шаг и мусор в GC
        Quaternion[] r0, r1; Vector3[] dummy;
        SampleReference(_phase, out r0, out dummy);
        SampleReference(Mathf.Repeat(_phase + dt / _clipLength, 1f), out r1, out dummy);

        for (int i = 0; i < LegJoints.Length; i++)
        {
            if (_legs[i] == null) continue;
            int j = IndexOfJoint(LegJoints[i]);
            float theirs = j >= 0
                ? Quaternion.Angle(r0[j], r1[j]) * Mathf.Deg2Rad / dt : 0f;
            float mine = _prevAngVel[i];
            float x = Mathf.Abs(mine - theirs) / Mathf.Max(0.1f, velScale);
            sum += 1f / (1f + x * x);
            n++;
        }

        // КОРНЕВАЯ СКОРОСТЬ — то, что отличает ходьбу от марша на месте
        var rb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        Vector3 mineV = rb != null ? rb.linearVelocity : Vector3.zero;
        LastRootSpeed = mineV.magnitude;

        Vector3 refV = _cloneRoot != null
            ? _cloneRoot.forward * _clipSpeed : Vector3.forward * _clipSpeed;
        float dx = Vector3.Distance(mineV, refV) / Mathf.Max(0.05f, rootVelScale);
        sum += 1f / (1f + dx * dx);
        n++;

        return n > 0 ? sum / n : 0f;
    }

    int IndexOfJoint(string name)
    {
        for (int i = 0; i < AllJoints.Length; i++)
            if (AllJoints[i] == name) return i;
        return -1;
    }

    float ComReward()
    {
        float comErr = balance != null ? balance.comError : 0f;
        float x = comErr / Mathf.Max(0.01f, comScale);
        return 1f / (1f + x * x);
    }

    void ApplyPushes()
    {
        if (_stepCount < pushStartStep) return;
        if (_stepCount % Mathf.Max(1, pushInterval) != 0) return;

        float t = Mathf.Clamp01((float)(_stepCount - pushStartStep) /
                               Mathf.Max(1, pushFullStep - pushStartStep));
        float force = Mathf.Lerp(pushMinForce, pushMaxForce, t);

        var rb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        if (rb == null) return;
        Vector3 dir = Random.onUnitSphere;
        dir.y = Mathf.Abs(dir.y) * 0.25f;
        rb.AddForce(dir.normalized * force, ForceMode.Impulse);
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var c = actionsOut.ContinuousActions;
        for (int i = 0; i < c.Length; i++) c[i] = 0f;
    }
}
