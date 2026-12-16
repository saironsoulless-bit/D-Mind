using System.Collections.Generic;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

/// <summary>
/// AMP — ADVERSARIAL MOTION PRIORS (на скелете Roxy).
///
/// Смена подхода по решению заказчика. Предыдущая схема (Walker) давала
/// метры, но политика застревала в вибрации: 1M шагов, штрафы за энергию
/// и резкость дали падение вибрации лишь на 4% (0.4953 -> 0.4756), а метры
/// просели вдвое. Вибрация — локальный минимум, и ручные штрафы его не
/// пробивают.
///
/// ЧТО ДЕЛАЕТ AMP. Вместо ручных правил «что такое хорошо» мы обучаем
/// дискриминатор отличать движения Клона от движений Roxy и платим
/// политике ровно за то, что дискриминатор считает похожим на эталон:
///
///     r_style = styleWeight * (1 - D(s))
///     итого   = r_task + r_style
///
/// ГЛАВНОЕ ПО ТЗ: никаких штрафов за энергию и резкость. Дискриминатор
/// сам делает вибрацию бессмысленной: тряска не встречается в эталоне,
/// поэтому D(тряска) -> 0 и награда за стиль падает.
///
/// БУФЕР ДЕМОНСТРАЦИЙ строится из клипа Клона один раз в Initialize:
/// 10-20 секунд ходьбы, то есть 10-20 циклов по 1 с и 120 кадров на цикл.
/// Для каждого кадра пишется вектор состояния того же формата, что у Roxy
/// (76 значений) — иначе дискриминатор увидит разные распределения и
/// выучит не стиль, а различия форматов.
///
/// ЗАДАЧА (r_task) остаётся от Walker: скорость + ориентация. Без неё
/// AMP учит «похоже на Клон», но не учит идти вперёд — Клон тоже идёт,
/// поэтому в теории стиль тянет за собой движение, но на практике
/// подкреплять его отдельным сигналом надёжнее.
/// </summary>
public class RoxyAmpAgent : Agent
{
    [Header("Тело")]
    public RagdollRig rig;
    public RoxyMuscles muscles;
    public RoxyBalance balance;

    [Header("Эталон")]
    public RoxyClone clone;

    [Header("Задача (как у Walker)")]
    public float maxWalkingSpeed = 1.15f;
    public float targetWalkingSpeed = 0.6f;
    public bool randomizeSpeedEachEpisode = true;

    [Header("Стиль AMP")]
    [Tooltip("Вес награды дискриминатора. Если 500k даёт 0 метров — снизить до 0.5")]
    public float styleWeight = 1.0f;

    [Tooltip("Вес награды задачи (скорость + ориентация)")]
    public float taskWeight = 1.0f;

    [Tooltip("Сколько секунд ходьбы Клона положить в буфер")]
    public float demoSeconds = 15f;

    [Tooltip("Сколько образцов дискриминатора забирать за шаг физики")]
    public int discUpdatesPerStep = 2;

    [Tooltip("Скорость обучения дискриминатора. Подобрана замером: " +
             "1e-3 насыщал сеть за тысячи шагов и награда стиля " +
             "становилась константой (style=0.750 во всех эпизодах).")]
    public float discLearningRate = 3e-5f;

    [Tooltip("Сглаживание меток дискриминатора: не даёт стать абсолютно уверенным")]
    public float discLabelSmooth = 0.1f;

    [Header("Действия")]
    public float hipFwdDeg = 60f;
    public float kneeFwdDeg = 80f;
    public float ankleFwdDeg = 35f;
    public float torsoFwdDeg = 20f;
    public float sideDeg = 25f;

    [Header("Эпизод")]
    public float episodeSeconds = 15f;
    public float fallHeightFrac = 0.60f;
    public float maxTiltDeg = 60f;

    [Header("Диагностика")]
    public bool logTelemetry = true;

    public static readonly string[] ControlJoints =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    public static readonly string[] StateJoints =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    //  наблюдения: то же, что у Walker (120), минус ничего.
    //  Пересчитано по CollectObservations: 1+3+3+1+1 + 10*11 + 1 = 120
    public const int ObsSize = 120;
    public static int ActionSize => ControlJoints.Length * 3;   // 24

    // состояние для дискриминатора
    public const int StateSize = AmpDiscriminator.InSize;       // 76

    Transform[] _control, _state, _parts;
    Rigidbody[] _partRb;
    Transform _hips, _head, _chest;
    Rigidbody _hipsRb;
    Quaternion[] _rest;

    AmpDiscriminator _disc;
    List<float[]> _demo = new List<float[]>();
    int _demoCursor;
    System.Random _rng = new System.Random(4242);

    float[] _stateBuf;
    float[] _prevQuat;      // предыдущие локальные повороты для угловых скоростей
    float _episodeTime;
    int _episodeIndex, _decision, _fallCount;
    float _startH;
    float _prevZ, _meters, _maxMeters;

    public float LastStyle { get; private set; }
    public float LastTask { get; private set; }
    public float LastDAcc { get; private set; }
    public float LastDReal { get; private set; }
    public int DemoCount => _demo.Count;
    public int Episodes => _episodeIndex;
    public int FallCount => _fallCount;
    public float Meters => _maxMeters;
    public float PelvisHeight => _hips != null ? _hips.position.y : 0f;
    public float PelvisZ => _hips != null ? _hips.position.z : 0f;
    public float TargetSpeed => targetWalkingSpeed;
    public float LastAvgSpeed { get; private set; }
    public float LastActionRate { get; private set; }
    public float LastEnergy { get; private set; }
    public float DiscUpdates => _disc != null ? _disc.UpdateCount : 0;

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

        _control = new Transform[ControlJoints.Length];
        for (int i = 0; i < ControlJoints.Length; i++)
            _control[i] = FindBone(transform, ControlJoints[i]);

        _state = new Transform[StateJoints.Length];
        _rest = new Quaternion[StateJoints.Length];
        for (int i = 0; i < StateJoints.Length; i++)
            _state[i] = FindBone(transform, StateJoints[i]);

        _parts = new Transform[10];
        _partRb = new Rigidbody[10];
        string[] parts = { "Hips", "Left leg", "Right leg", "Left Knee", "Right Knee",
                           "Left Foot", "Right Foot", "Spine", "Chest", "Head" };
        for (int i = 0; i < 10; i++)
        {
            _parts[i] = FindBone(transform, parts[i]);
            _partRb[i] = _parts[i] != null ? _parts[i].GetComponent<Rigidbody>() : null;
        }

        _hips = FindBone(transform, "Hips");
        if (_hips == null && rig.pelvis != null) _hips = rig.pelvis;
        _head = FindBone(transform, "Head");
        _chest = FindBone(transform, "Chest");
        _hipsRb = _hips != null ? _hips.GetComponent<Rigidbody>() : null;

        _stateBuf = new float[StateSize];
        _prevQuat = new float[StateJoints.Length * 4];

        _disc = new AmpDiscriminator();
        // Скорость обучения дискриминатора подобрана ЗАМЕРОМ: при 1e-3 он
        // насыщался за тысячи шагов и награда стиля становилась константой.
        _disc.learningRate = discLearningRate;
        _disc.labelSmooth = discLabelSmooth;
        BuildDemoBuffer();

        Debug.Log($"[AMP] демонстраций {_demo.Count} кадров " +
                  $"({demoSeconds:F0} с ходьбы Клона), состояние {StateSize}, " +
                  $"наблюдений {ObsSize}, действий {ActionSize}, " +
                  $"вес стиля {styleWeight:F2}, задачи {taskWeight:F2}");
    }

    static Transform FindBone(Transform root, string name)
    {
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name == name) return t;
        return null;
    }

    /// <summary>
    /// БУФЕР ДЕМОНСТРАЦИЙ: прогоняем клип Клона и записываем вектор
    /// состояния того же формата, что у Roxy. Позы берём с Клона,
    /// угловые скорости считаем конечной разностью между соседними кадрами.
    /// </summary>
    void BuildDemoBuffer()
    {
        _demo.Clear();
        if (clone == null || clone.walkClip == null || clone.animator == null)
        {
            Debug.LogWarning("[AMP] нет клипа Клона — буфер пуст, стиль не обучится");
            return;
        }

        var root = clone.animator.transform;
        var clip = clone.walkClip;
        float len = Mathf.Max(0.01f, clip.length);
        int frames = Mathf.Max(1, Mathf.RoundToInt(demoSeconds / len * 120f));
        float dt = len / 120f;

        // поза покоя Клона
        var restClone = new Quaternion[StateJoints.Length];
        for (int i = 0; i < StateJoints.Length; i++)
        {
            var t = FindBone(root, StateJoints[i]);
            restClone[i] = t != null ? t.localRotation : Quaternion.identity;
        }

        var keep = new Dictionary<Transform, Quaternion>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            keep[t] = t.localRotation;

        var prev = new Quaternion[StateJoints.Length];
        var cur = new Quaternion[StateJoints.Length];

        for (int f = 0; f < frames; f++)
        {
            float time = (f % 120) * dt;
            clip.SampleAnimation(root.gameObject, time);

            for (int i = 0; i < StateJoints.Length; i++)
            {
                var t = FindBone(root, StateJoints[i]);
                cur[i] = t != null ? t.localRotation : Quaternion.identity;
            }

            var s = new float[StateSize];
            int k = 0;
            // углы от позы покоя
            for (int i = 0; i < StateJoints.Length; i++)
            {
                Vector3 e = (Quaternion.Inverse(restClone[i]) * cur[i]).eulerAngles;
                if (e.x > 180f) e.x -= 360f;
                if (e.y > 180f) e.y -= 360f;
                if (e.z > 180f) e.z -= 360f;
                s[k++] = e.x / 90f;
                s[k++] = e.y / 90f;
                s[k++] = e.z / 90f;
            }
            // угловые скорости (рад/с), нормированные
            for (int i = 0; i < StateJoints.Length && k + 2 < StateSize; i++)
            {
                if (f == 0)
                {
                    s[k++] = 0f; s[k++] = 0f; s[k++] = 0f;
                    continue;
                }
                Vector3 de = (Quaternion.Inverse(prev[i]) * cur[i]).eulerAngles;
                if (de.x > 180f) de.x -= 360f;
                if (de.y > 180f) de.y -= 360f;
                if (de.z > 180f) de.z -= 360f;
                s[k++] = (de.x * Mathf.Deg2Rad / dt) / 8f;
                s[k++] = (de.y * Mathf.Deg2Rad / dt) / 8f;
                s[k++] = (de.z * Mathf.Deg2Rad / dt) / 8f;
            }
            // высота таза
            if (k < StateSize) s[k++] = (FindBone(root, "Hips") != null
                ? FindBone(root, "Hips").position.y / 0.9f : 0.85f);
            // скорость таза: Клон едет вперёд с постоянной скоростью
            float v = clone.GetComponent<KinematicRootMotion>() != null
                ? clone.GetComponent<KinematicRootMotion>().speed : 1.15f;
            if (k < StateSize) s[k++] = 0f;
            if (k < StateSize) s[k++] = 0f;
            if (k < StateSize) s[k++] = v / 2f;

            _demo.Add(s);
            System.Array.Copy(cur, prev, cur.Length);
        }

        foreach (var kv in keep) if (kv.Key != null) kv.Key.localRotation = kv.Value;
        Debug.Log($"[AMP] буфер собран: {_demo.Count} кадров, период {dt:F4} с");
    }

    /// <summary>Текущее состояние Roxy в формате дискриминатора.</summary>
    float[] CurrentState(float dt)
    {
        int k = 0;
        for (int i = 0; i < StateJoints.Length; i++)
        {
            Vector3 e = Vector3.zero;
            if (_state[i] != null)
            {
                e = (Quaternion.Inverse(_rest[i]) * _state[i].localRotation).eulerAngles;
                if (e.x > 180f) e.x -= 360f;
                if (e.y > 180f) e.y -= 360f;
                if (e.z > 180f) e.z -= 360f;
            }
            _stateBuf[k++] = e.x / 90f;
            _stateBuf[k++] = e.y / 90f;
            _stateBuf[k++] = e.z / 90f;
        }

        for (int i = 0; i < StateJoints.Length && k + 2 < StateSize; i++)
        {
            int b = i * 4;
            Quaternion prevQ = new Quaternion(_prevQuat[b], _prevQuat[b + 1],
                                              _prevQuat[b + 2], _prevQuat[b + 3]);
            Quaternion curQ = _state[i] != null ? _state[i].localRotation : Quaternion.identity;

            Vector3 de = Vector3.zero;
            if (_state[i] != null)
            {
                de = (Quaternion.Inverse(prevQ) * curQ).eulerAngles;
                if (de.x > 180f) de.x -= 360f;
                if (de.y > 180f) de.y -= 360f;
                if (de.z > 180f) de.z -= 360f;
            }
            _stateBuf[k++] = (de.x * Mathf.Deg2Rad / dt) / 8f;
            _stateBuf[k++] = (de.y * Mathf.Deg2Rad / dt) / 8f;
            _stateBuf[k++] = (de.z * Mathf.Deg2Rad / dt) / 8f;

            // запомнить текущий поворот КАК ПРЕДЫДУЩИЙ для следующего шага
            _prevQuat[b] = curQ.x;
            _prevQuat[b + 1] = curQ.y;
            _prevQuat[b + 2] = curQ.z;
            _prevQuat[b + 3] = curQ.w;
        }

        if (k < StateSize) _stateBuf[k++] = PelvisHeight / 0.9f;
        Vector3 v = _hipsRb != null ? _hipsRb.linearVelocity : Vector3.zero;
        if (k < StateSize) _stateBuf[k++] = v.x / 2f;
        if (k < StateSize) _stateBuf[k++] = v.y / 2f;
        if (k < StateSize) _stateBuf[k++] = v.z / 2f;

        return _stateBuf;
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

        foreach (var c in ControlJoints) muscles.SetActivation(c, 0f);

        for (int i = 0; i < StateJoints.Length; i++)
            if (_state[i] != null) _rest[i] = _state[i].localRotation;

        for (int i = 0; i < StateJoints.Length; i++)
        {
            var q = _state[i] != null ? _state[i].localRotation : Quaternion.identity;
            int b = i * 4;
            _prevQuat[b] = q.x; _prevQuat[b + 1] = q.y;
            _prevQuat[b + 2] = q.z; _prevQuat[b + 3] = q.w;
        }

        // RSI: 50% Idle, 50% в движении
        bool walkSpawn = _rng.NextDouble() < 0.5;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        if (walkSpawn && _hipsRb != null)
            _hipsRb.linearVelocity = Vector3.forward * targetWalkingSpeed;
        Physics.SyncTransforms();

        _startH = PelvisHeight;
        _prevZ = PelvisZ;
        if (balance != null) balance.ResetState();

        if (randomizeSpeedEachEpisode)
            targetWalkingSpeed = Random.Range(0.3f, maxWalkingSpeed);

        if (_episodeIndex % 25 == 1)
            Debug.Log($"[AMP] эпизод #{_episodeIndex}: цель {targetWalkingSpeed:F2}, " +
                      $"спавн {(walkSpawn ? "ХОДЬБА" : "IDLE")}, таз {_startH:F3}, " +
                      $"обновлений D {_disc.UpdateCount}, D(Клон)={LastDReal:F3}, " +
                      $"D(Roxy)={LastDAcc:F3}, style={LastStyle:F3}, падений {_fallCount}");
    }

    // ================= НАБЛЮДЕНИЯ =================

    public override void CollectObservations(VectorSensor sensor)
    {
        Vector3 forward = Vector3.forward;
        Vector3 velGoal = forward * targetWalkingSpeed;
        Vector3 avgVel = AvgVelocity();

        sensor.AddObservation(Vector3.Distance(velGoal, avgVel));
        sensor.AddObservation(transform.InverseTransformDirection(avgVel));
        sensor.AddObservation(transform.InverseTransformDirection(velGoal));

        Vector3 hf = _hips != null
            ? Vector3.ProjectOnPlane(_hips.forward, Vector3.up).normalized : forward;
        Vector3 hdf = _head != null
            ? Vector3.ProjectOnPlane(_head.forward, Vector3.up).normalized : forward;
        sensor.AddObservation(Vector3.Dot(forward, hf));
        sensor.AddObservation(Vector3.Dot(forward, hdf));

        for (int i = 0; i < _parts.Length; i++)
        {
            if (_parts[i] == null || _partRb[i] == null)
            {
                for (int k = 0; k < 11; k++) sensor.AddObservation(0f);
                continue;
            }
            sensor.AddObservation(OnGround(_parts[i]) ? 1f : 0f);
            sensor.AddObservation(transform.InverseTransformDirection(_partRb[i].linearVelocity));
            sensor.AddObservation(transform.InverseTransformDirection(_partRb[i].angularVelocity));
            Vector3 rel = _hips != null ? _parts[i].position - _hips.position : Vector3.zero;
            sensor.AddObservation(transform.InverseTransformDirection(rel));
            sensor.AddObservation(Mathf.Clamp01(
                RoxyMuscles.TonusFor(RoxyMuscles.GroupOf(_parts[i].name))));
        }

        sensor.AddObservation(Mathf.Clamp(PelvisHeight / 0.9f, 0f, 1.5f));
    }

    bool OnGround(Transform t)
    {
        if (t == null) return false;
        return Physics.Raycast(t.position + Vector3.up * 0.05f, Vector3.down, 0.2f);
    }

    public Vector3 AvgVelocity()
    {
        Vector3 sum = Vector3.zero; int n = 0;
        for (int i = 0; i < _partRb.Length; i++)
        {
            if (_partRb[i] == null) continue;
            sum += _partRb[i].linearVelocity; n++;
        }
        return n > 0 ? sum / n : Vector3.zero;
    }

    // ================= ДЕЙСТВИЯ И НАГРАДА =================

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
            muscles.SetTarget2D(ControlJoints[i],
                Mathf.Clamp(a[b + 0], -1f, 1f) * CapFwd(i),
                Mathf.Clamp(a[b + 1], -1f, 1f) * sideDeg);
            muscles.SetActivation(ControlJoints[i], Mathf.Clamp(a[b + 2], -1f, 1f));
        }

        // диагностика вибрации (награду НЕ меняет — штрафов по ТЗ нет)
        float rate = 0f;
        if (_prevAct != null && _prevAct.Length == a.Length)
            for (int i = 0; i < a.Length; i++)
            {
                float d = a[i] - _prevAct[i];
                rate += d * d;
            }
        LastActionRate = a.Length > 0 ? rate / a.Length : 0f;
        _prevAct = new float[a.Length];
        for (int i = 0; i < a.Length; i++) _prevAct[i] = a[i];

        // ---- AMP: обучаем дискриминатор и платим за стиль ----
        float[] s = CurrentState(dt);
        float style = 0f;
        if (_demo.Count > 0 && _disc != null)
        {
            for (int u = 0; u < Mathf.Max(1, discUpdatesPerStep); u++)
            {
                var dReal = _demo[_demoCursor % _demo.Count];
                _demoCursor++;
                _disc.Train(dReal, 1f);
                _disc.Train(s, 0f);
            }
            float dOut = _disc.Forward(s);
            LastDAcc = dOut;

            // НАГРАДА СТИЛЯ.
            //
            // ЗАМЕР (первый запуск AMP): я платил style = 1 - D, считая D
            // «похожестью на Клон». Это перевёрнутая логика: D — вероятность
            // КЛОНА, значит 1 - D вознаграждает «быть НЕ Клоном». Политика
            // мгновенно нашла выгодное решение и держала style = 1.00 во всех
            // 325 эпизодах, ничего не делая.
            //
            // Правильно, как в оригинальном AMP: платим за то, что
            // дискриминатор СЧИТАЕТ образец настоящим (метка 1):
            //     style = max(0, 1 - 0.25 * (D - 1)^2)
            // Это не 0/1-ступенька: даже у уверенного D=1 награда равна 1,
            // а при D=0 она падает до 0. Насыщения нет, градиент есть.
            style = Mathf.Max(0f, 1f - 0.25f * (dOut - 1f) * (dOut - 1f));
            LastDReal = _disc.Forward(_demo[_demoCursor % _demo.Count]);
        }
        LastStyle = style;

        // ---- ЗАДАЧА ----
        Vector3 velGoal = Vector3.forward * targetWalkingSpeed;
        Vector3 avgVel = AvgVelocity();
        LastAvgSpeed = avgVel.magnitude;
        float matchSpeed = MatchVelocity(velGoal, avgVel);

        Vector3 headFwd = _head != null ? _head.forward : Vector3.forward;
        headFwd.y = 0f;
        float lookAt = (Vector3.Dot(Vector3.forward, headFwd) + 1f) * 0.5f;
        float task = matchSpeed * lookAt;
        LastTask = task;

        AddReward(taskWeight * task + styleWeight * style);

        float z = PelvisZ;
        _meters += Mathf.Max(0f, z - _prevZ);
        _prevZ = z;
        if (_meters > _maxMeters) _maxMeters = _meters;

        float h = PelvisHeight;
        if (h < _startH * fallHeightFrac || TiltDeg > maxTiltDeg)
        {
            _fallCount++;
            AddReward(-0.5f);
            if (logTelemetry && _episodeIndex % 5 == 0)
                Debug.Log($"[AMP-FALL] эпизод #{_episodeIndex} на {_episodeTime:F2} с, " +
                          $"таз {h:F3}, наклон {TiltDeg:F1}°, метров {_maxMeters:F2}, " +
                          $"style {style:F2}");
            EndEpisode();
            return;
        }

        if (_episodeTime >= episodeSeconds)
        {
            if (_episodeIndex % 5 == 0)
                Debug.Log($"[AMP-OK] эпизод #{_episodeIndex} дожил {_episodeTime:F1} с, " +
                          $"метров {_maxMeters:F2}, скорость {LastAvgSpeed:F2}, " +
                          $"style {style:F2}, награда {GetCumulativeReward():F1}");
            EndEpisode();
        }
    }

    float[] _prevAct;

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
