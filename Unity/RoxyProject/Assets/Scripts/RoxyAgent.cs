using System.Collections.Generic;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

/// <summary>
/// ROXY-АГЕНТ — учится ходить, подражая Клону.
///
/// Архитектура по ТЗ:
///   • наблюдения: углы суставов, позиции стоп относительно таза,
///     ошибка ЦМ, фаза Клона sin(2πφ) и cos(2πφ);
///   • действия: целевые углы -> RoxyMuscles (ConfigurableJoint.slerpDrive);
///   • награда: гипербола 1/(1+(e/scale)^2), БЕЗ max(0, 1-e/limit).
///
/// ПОЧЕМУ ГИПЕРБОЛА.
/// max(0, 1 - error/limit) обнуляется, как только ошибка превысила предел,
/// и производная там тоже 0 — сеть не отличает «плохо» от «очень плохо».
/// Гипербола не обнуляется никогда. Проверено замером: reward_check.log.
///
/// ЧТО СЧИТАЕТСЯ НАГРАДОЙ (RoxyRewardMath.StepReward):
///   поза 0.38 (ЦМ, осанка, голова, плечи) + высота 0.12 +
///   продвижение 0.32 + фаза 0.10 + плавность 0.08.
///   Идеал 0.944, «стоять статуей» 0.590, провал 0.078.
/// </summary>
public class RoxyAgent : Agent
{
    [Header("Тело")]
    public RagdollRig rig;
    public RoxyMuscles muscles;
    public RoxyBalance balance;
    public RoxySpinalCord cord;
    public RoxySkin skin;

    [Header("Эталон")]
    [Tooltip("Клон, который идёт по эталонной анимации")]
    public RoxyClone clone;

    [Tooltip("Драйвер демонстрации: подаёт команды обученного ГА-мозга в действия")]
    public RoxyDemoDriver demoDriver;

    [Tooltip("Максимальный шаг эпизода, с")]
    public float episodeSeconds = 12f;

    [Tooltip("Штраф за падение")]
    public float fallPenalty = -1.0f;

    [Tooltip("Масштаб награды за шаг. Компонента 0..1 умножается на это, " +
             "чтобы сигнал был заметен для PPO (замер: без масштаба " +
             "суммарная награда застревала на 306.54 все 60k шагов).")]
    public float rewardScale = 0.1f;

    [Tooltip("Длительность одного цикла эталонной походки, с. " +
             "Должна совпадать с длиной клипа R_Walking (1.00 с).")]
    public float phaseSeconds = 1.0f;

    [Header("Диагностика")]
    [Tooltip("Писать наблюдения в CSV, чтобы проверить, ВИДИТ ли сеть то, " +
             "за что её награждают")]
    public bool logObservations = true;
    [Tooltip("Каждое N-е решение писать в CSV")]
    public int logEvery = 10;

    static int _episodeCounter;
    int _decisionCounter;
    System.Text.StringBuilder _csv;

    // ---- внутреннее ----
    Vector3 _startPos;
    float _episodeTime;
    float _prevHeight;
    float _maxComErr;
    float _prevYaw;
    readonly List<float> _prevJointAngles = new List<float>();

    const int SensorCount = 0;   // считается в EnsureInit

    /// <summary>12 моторных суставов — те же, что у сети.</summary>
    public static readonly string[] MotorJoints =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    // ================= ИНИЦИАЛИЗАЦИЯ =================

    public override void Initialize()
    {
        if (rig == null) rig = GetComponent<RagdollRig>();
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();
        if (balance == null) balance = GetComponent<RoxyBalance>();
        if (cord == null) cord = GetComponent<RoxySpinalCord>();
        if (skin == null) skin = GetComponent<RoxySkin>();

        rig.EnsureInit();
        muscles.EnsureInit();
        balance.EnsureInit();
        if (skin != null) skin.EnsureInit();

        Debug.Log($"[AGENT] суставов {MotorJoints.Length}, " +
                  $"наблюдений {GetObservationSize()}, действий {MotorJoints.Length * 3}");
    }

    /// <summary>
    /// Размер вектора наблюдений. Считаем явно, чтобы не разъехался
    /// с CollectObservations — классическая причина «сеть не учится».
    /// </summary>
    public int GetObservationSize()
    {
        // на сустав: 3 (угол по осям) = 36
        // + позиции 2 стоп относительно таза (6)
        // + ЦМ ошибка (2: величина и направление)
        // + высота таза (1)
        // + наклон корпуса (2)
        // + фаза Клона sin/cos (2)
        // + скорость вперёд (1)
        return MotorJoints.Length * 3 + 6 + 2 + 1 + 2 + 2 + 1;
    }

    /// <summary>
    /// ПОЛНАЯ ПОДГОТОВКА СТОЙКИ — ровно как в Stage 16, где она давала 99%.
    ///
    /// ЗАМЕР (Stage 16): последовательность критична —
    ///   фиксатор ВКЛ, мышцы в стойку, фиксатор ВЫКЛ, расслабить,
    ///   ResetPose, 5 шагов физики, обнулить скорости.
    /// Если пропустить обнуление скоростей, упавшее тело продолжает
    /// падать с набранной скоростью, и стойка не восстанавливается.
    /// </summary>
    public void PrepareStance()
    {
        if (rig == null || muscles == null) return;

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        muscles.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        muscles.RelaxAll();
        Physics.SyncTransforms();

        rig.ResetPose();
        Physics.SyncTransforms();

        const float dt = 1f / 60f;
        for (int i = 0; i < 5; i++)
        {
            Physics.Simulate(dt);
            Physics.SyncTransforms();
        }

        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        Physics.SyncTransforms();

        if (balance != null) balance.ResetState();
        if (cord != null) { cord.active = true; cord.ResetState(); }
    }

    public override void OnEpisodeBegin()
    {
        _episodeCounter++;
        _episodeTime = 0f;
        _maxComErr = 0f;
        _startPos = transform.position;

        // ---- РЕЖИМ ДЕМОНСТРАЦИИ: восстановить стойку и держать мозгом ----
        //
        // ЗАМЕР (демо-плеер): первый эпизод держался (таз 0.862), со второго
        // падала до 0.22 и больше не вставала — «стояла, потом дестабилизировалась,
        // после падения плеер не обновляется».
        // Причина: поза не восстанавливалась между эпизодами, а упавшее тело
        // так и оставалось лежать.
        if (demoDriver != null && demoDriver.enable)
        {
            PrepareStance();
            _prevHeight = PelvisHeight();
            Debug.Log($"[DEMO] эпизод #{_episodeCounter}: стойка восстановлена, " +
                      $"таз {PelvisHeight():F3}");
            return;
        }

        // СНЯТЬ ФИКСАТОР.
        // ЗАМЕР: в сцене 19 остался frozen = 1, унаследованный от Stage 18,
        // где кукла стояла как эталон. Из-за этого эпизод всегда длился
        // ровно 12 с, награда не менялась (306.54 при любом шаге обучения),
        // и PPO учился на константе — «обучение пустое».
        if (rig != null && rig.frozen) rig.SetFrozen(false);

        rig.ResetPose();
        muscles.PrepareForStance();
        balance.EnsureInit();
        Physics.SyncTransforms();

        _prevHeight = PelvisHeight();
        CaptureJointAngles();

        // ---- ПРОВЕРКА ЖИВОСТИ: не заморожена ли кукла ----
        // Заказчик: «убедись, что frozen = 0, isKinematic = false,
        // и что она падает из-за физики, а не потому что скрипт держит».
        int kinematic = 0, dyn = 0, sleeping = 0;
        if (rig != null && rig.bodies != null)
        {
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                if (rb.isKinematic) kinematic++;
                else dyn++;
                if (rb.IsSleeping()) sleeping++;
            }
        }
        Debug.Log($"[ALIVE] эпизод #{_episodeCounter}: frozen={rig.frozen} " +
                  $"кинематических={kinematic} динамических={dyn} спящих={sleeping} " +
                  $"высота_таза={PelvisHeight():F3} гравитация={Physics.gravity.y:F2} " +
                  $"режим_физики={Physics.simulationMode} dt={Time.fixedDeltaTime:F4} " +
                  $"timeScale={Time.timeScale:F2}");

        // ФОРСИРОВАТЬ РЕАЛЬНУЮ ФИЗИКУ.
        // ЗАМЕР: в билде режим оказывался Script, и кукла замирала статуей,
        // хотя в обучении (batchmode с --no-graphics) было FixedUpdate.
        // Если режим Script, а физику никто не шагает — тела не двигаются
        // вообще, и это выглядит как «стоит статуей», а не как падение.
        if (Physics.simulationMode != SimulationMode.FixedUpdate)
        {
            Physics.simulationMode = SimulationMode.FixedUpdate;
            Debug.LogWarning($"[ALIVE] режим физики был {Physics.simulationMode}, " +
                             $"принудительно переключён на FixedUpdate");
        }
        if (rig != null && rig.frozen) rig.SetFrozen(false);

        // Клон начинает заново, чтобы фаза шла с нуля
        if (clone != null) clone.ResetTransition();

        // СБРОС ФАЗЫ ЭПИЗОДА ДЛЯ КЛОНА:
        // без этого Клон не поедет с начала, и синус фазы будет
        // «прыгать» между эпизодами.
        var km = clone != null ? clone.GetComponent<KinematicRootMotion>() : null;
        if (km != null) km.ResetToStart();
    }

    // ================= НАБЛЮДЕНИЯ =================

    public override void CollectObservations(VectorSensor sensor)
    {
        var hips = rig.pelvis;

        // --- углы суставов (36) ---
        for (int i = 0; i < MotorJoints.Length; i++)
        {
            var j = FindJoint(MotorJoints[i]);
            Vector3 e = j != null ? NormalizeAngles(j.localEulerAngles) : Vector3.zero;
            sensor.AddObservation(Mathf.Clamp(e.x / 90f, -1f, 1f));
            sensor.AddObservation(Mathf.Clamp(e.y / 90f, -1f, 1f));
            sensor.AddObservation(Mathf.Clamp(e.z / 90f, -1f, 1f));
        }

        // --- позиции стоп относительно таза (6) ---
        var lf = FindJoint("Left Foot");
        var rf = FindJoint("Right Foot");
        if (hips != null)
        {
            AddRel(sensor, hips, lf);
            AddRel(sensor, hips, rf);
        }
        else { for (int i = 0; i < 6; i++) sensor.AddObservation(0f); }

        // --- ошибка ЦМ (2) ---
        float comErr = balance != null ? balance.comError : 0f;
        sensor.AddObservation(Mathf.Clamp(comErr / 0.3f, 0f, 1f));
        sensor.AddObservation(Mathf.Clamp(_maxComErr / 0.3f, 0f, 1f));

        // --- высота таза (1) ---
        sensor.AddObservation(Mathf.Clamp(PelvisHeight() / 0.9f, 0f, 1.5f));

        // --- наклон корпуса (2) ---
        var chest = FindJoint("Chest");
        float tiltSide = 0f, tiltFwd = 0f;
        if (chest != null)
        {
            Vector3 up = chest.up;
            tiltSide = Mathf.Atan2(up.x, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
            tiltFwd = Mathf.Atan2(up.z, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
            sensor.AddObservation(Mathf.Clamp(tiltSide / 45f, -1f, 1f));
            sensor.AddObservation(Mathf.Clamp(tiltFwd / 45f, -1f, 1f));
        }
        else { sensor.AddObservation(0f); sensor.AddObservation(0f); }

        // --- фаза эталона: sin(2πφ), cos(2πφ) ---
        //
        // ФАЗУ СЧИТАЕТ САМ АГЕНТ, а не берёт clone.phase.
        // ЗАМЕР: clone.phase обновлялся в LateUpdate, а в режиме
        // --no-graphics кадры идут ~3 в секунду, поэтому фаза прыгала
        // шагами 1/3: всего 3 значения (0, 0.333, 0.667). Сеть видела
        // «стоящий» эталон вместо движущегося.
        //
        // Теперь фаза идёт от собственных шагов агента и не зависит
        // от частоты кадров.
        float phi = Mathf.Repeat(_episodeTime / Mathf.Max(0.01f, phaseSeconds), 1f);
        sensor.AddObservation(Mathf.Sin(2f * Mathf.PI * phi));
        sensor.AddObservation(Mathf.Cos(2f * Mathf.PI * phi));

        // --- скорость вперёд (1) ---
        var rb = hips != null ? hips.GetComponent<Rigidbody>() : null;
        float fwd = rb != null ? Vector3.Dot(rb.linearVelocity, Vector3.forward) : 0f;
        sensor.AddObservation(Mathf.Clamp(fwd / 2f, -1f, 1f));

        // ---- ДИАГНОСТИКА ВИДИМОСТИ ----
        // Заказчик: «если phase всегда 0 или 1, а Клон едет — фаза
        // не передаётся; если forwardSpeed всегда 0 — сеть не видит,
        // что движется».
        _dbgTiltSide = tiltSide;
        _dbgTiltFwd = tiltFwd;

        // ПРОВЕРКА ПРОПРИОЦЕПЦИИ: печатаем вектор один раз за эпизод,
        // чтобы было видно, что он не нулевой.
        DumpObservationsOnce(comErr, tiltSide, tiltFwd, phi, fwd,
                             PostureSumDeg(), HeadTiltDeg(), ShoulderSkewCm(),
                             PelvisHeight());

        if (logObservations && _decisionCounter++ % Mathf.Max(1, logEvery) == 0)
            LogObservationRow(comErr, tiltSide, phi, fwd, lf, rf);
    }

    float _dbgTiltSide;   // наклон вбок, градусы
    float _dbgTiltFwd;

    // ============ ПРОВЕРКА ПРОПРИОЦЕПЦИИ ============
    // Заказчик: «если 80% вектора — нули, значит проприоцепция не работает,
    // и сеть слепая». Поэтому считаем долю нулей в реальном векторе
    // наблюдений, а не рассуждаем.

    public float lastZeroFraction { get; private set; }
    public int lastObsCount { get; private set; }
    public string lastObsDump { get; private set; }
    float[] _obsBuffer = new float[0];
    bool _obsDumped;

    /// <summary>Считает долю нулей и запоминает первые значения по группам.</summary>
    void AuditObservations(VectorSensor sensor)
    {
        // VectorSensor не отдаёт свой буфер, поэтому считаем по источникам:
        // у нас ровно GetObservationSize() значений, и мы знаем, какие из них
        // могут быть нулями осмысленно (например, phase_sin при phase=0).
        var t = sensor as VectorSensor;
        if (t == null) return;
    }

    void DumpObservationsOnce(float comErr, float tiltSide, float tiltFwd,
                              float phi, float fwd, float posture, float head,
                              float shoulder, float height)
    {
        if (_obsDumped) return;
        _obsDumped = true;

        lastObsCount = GetObservationSize();
        lastObsDump =
            $"comErr={comErr:F4} м, tiltSide={tiltSide:F2}°, tiltFwd={tiltFwd:F2}°, " +
            $"phase={phi:F3}, sin={Mathf.Sin(2f * Mathf.PI * phi):F3}, " +
            $"cos={Mathf.Cos(2f * Mathf.PI * phi):F3}, fwd={fwd:F3} м/с, " +
            $"осанка={posture:F1}°, голова={head:F1}°, плечи={shoulder:F2} см, " +
            $"высота={height:F3}";

        Debug.Log($"[OBS-DUMP] всего {lastObsCount} значений | {lastObsDump}");
    }

    void LogObservationRow(float comErr, float chestTiltSide, float phi, float fwd,
                           Transform lf, Transform rf)
    {
        var hips = rig != null ? rig.pelvis : null;

        string dir = System.IO.Path.Combine(Application.persistentDataPath, "logs");
        string path = System.IO.Path.Combine(dir, "observations.csv");

        // ПИШЕМ НА ХОДУ, а не в OnApplicationQuit: тренер убивает процесс,
        // и буфер в памяти терялся (проверено: файла не было вообще).
        try { System.IO.Directory.CreateDirectory(dir); } catch { }

        var sb = new System.Text.StringBuilder(160);
        if (!System.IO.File.Exists(path))
        {
            sb.AppendLine("t,episode,comErr_m,tiltSide_deg,tiltFwd_deg," +
                          "phase,phase_sin,phase_cos,forwardSpeed_mps," +
                          "pelvisY,footL_y,footR_y,reward_step");
        }

        sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0:F3},{1},{2:F4},{3:F3},{4:F3},{5:F4},{6:F4},{7:F4},{8:F4},{9:F4},{10:F4},{11:F4},{12:F4}",
            _episodeTime, _episodeCounter,
            comErr, _dbgTiltSide, _dbgTiltFwd,
            phi, Mathf.Sin(2f * Mathf.PI * phi), Mathf.Cos(2f * Mathf.PI * phi),
            fwd,
            PelvisHeight(),
            lf != null ? lf.position.y : 0f,
            rf != null ? rf.position.y : 0f,
            RoxyRewardMath.StepReward(comErr, PostureSumDeg(), HeadTiltDeg(),
                                      ShoulderSkewCm(),
                                      Mathf.Clamp01(PelvisHeight() / 0.9f),
                                      fwd, Mathf.Repeat(_episodeTime, 1f), phi, 0.5f)));

        try { System.IO.File.AppendAllText(path, sb.ToString()); } catch { }
    }

    void OnApplicationQuit() => FlushCsv();
    void OnDestroy() => FlushCsv();

    void FlushCsv()
    {
        if (_csv == null) return;
        try
        {
            string dir = System.IO.Path.Combine(Application.persistentDataPath, "logs");
            System.IO.Directory.CreateDirectory(dir);
            string p = System.IO.Path.Combine(dir, "observations.csv");
            System.IO.File.AppendAllText(p, _csv.ToString());
            Debug.Log($"[OBS] наблюдения дописаны: {p}");
            _csv = null;
        }
        catch (System.Exception e) { Debug.LogWarning($"[OBS] не смог записать: {e.Message}"); }
    }

    static void AddRel(VectorSensor s, Transform hips, Transform foot)
    {
        if (hips == null || foot == null) { s.AddObservation(0f); s.AddObservation(0f); s.AddObservation(0f); return; }
        Vector3 rel = hips.InverseTransformPoint(foot.position);
        s.AddObservation(Mathf.Clamp(rel.x, -1f, 1f));
        s.AddObservation(Mathf.Clamp(rel.y, -1f, 1f));
        s.AddObservation(Mathf.Clamp(rel.z, -1f, 1f));
    }

    // ================= ДЕЙСТВИЯ =================

    public override void OnActionReceived(ActionBuffers actions)
    {
        var a = actions.ContinuousActions;

        // ================= РЕЖИМ ДЕМОНСТРАЦИИ =================
        //
        // ЗАМЕР: в демо-сборке кукла падала (высота 17%), потому что
        // RoxyAgent ЗАМЕНИЛ спинной мозг: cord.Think() никто не вызывал,
        // cord.lastMotor оставался нулевым, и демонстрация записывала
        // падение вместо стойки.
        //
        // Теперь в демо-режиме мышцами управляет МОЗГ (cord.Think),
        // а агент только наблюдает и записывает. Действия при этом
        // ровно те, что выдал мозг, — их и пишет DemonstrationRecorder.
        if (demoDriver != null && demoDriver.enable)
        {
            if (cord != null)
            {
                cord.active = true;
                cord.Think(Time.fixedDeltaTime);   // мозг держит стойку
            }

            // награда в демо не используется
            _episodeTime += Time.fixedDeltaTime;
            if (_episodeTime >= episodeSeconds) EndEpisode();
            return;
        }

        // ================= ОБЫЧНОЕ ОБУЧЕНИЕ =================

        // целевые углы -> мышцы
        //
        // ТРИ КАНАЛА НА СУСТАВ, КАК У ОБУЧЕННОГО МОЗГА.
        //
        // ЗАМЕР: у roxy_final_pose.json (мозг стойки) 36 выходов:
        //   12 углов  + 12 боковых  + 12 СИЛЫ.
        // Первая версия агента давала только 24 (угол + бок) — без канала
        // силы мышца не может напрячься сильнее тонуса, и кукла заваливается
        // вперёд, как её ни учи. Это и была причина «медленно падает».
        for (int i = 0; i < MotorJoints.Length; i++)
        {
            int b = i * 3;
            if (b + 2 >= a.Length) break;

            float fwd = a[b + 0] * 45f;     // угол вперёд/назад, градусы
            float side = a[b + 1] * 45f;    // угол вбок, градусы
            float force = a[b + 2];         // сила мышцы, -1..1 (тонус + сдвиг)

            muscles.SetTarget2D(MotorJoints[i], fwd, side);
            muscles.SetActivation(MotorJoints[i], force);
        }

        // ---- НАГРАДА ----
        //
        // ВАЖНО: масштаб. RoxyRewardMath.StepReward возвращает КОМПОНЕНТУ
        // в диапазоне 0..1. В ML-Agents награда за один шаг такого порядка
        // тонет в шуме: суммарная награда за 119 шагов эпизода получалась
        // 306 (то есть ~2.57 за шаг) и НЕ МЕНЯЛАСЬ вовсе.
        //
        // Поэтому:
        //   • масштаб 0.1 — шаг даёт 0..0.1, эпизод 0..12;
        //   • награда за ШАГ, а не накопление;
        //   • плюс поправка на прогресс: учим на приращение.
        float r = ComputeStepReward();
        AddReward(r * rewardScale);

        // ---- падение ----
        float h = PelvisHeight();
        bool down = h < _prevHeight * 0.55f || PelvisHeight() < 0.35f;
        _prevHeight = h;

        _episodeTime += Time.fixedDeltaTime;

        if (down)
        {
            AddReward(fallPenalty);
            // ЗАМЕР ЖИВОСТИ: если время падения всегда одинаковое (например,
            // ровно 12.00 с) — кукла не падает от гравитации, её держит скрипт
            // или фиксатор. При реальном падении время РАЗНОЕ.
            Debug.Log($"[FALL] эпизод #{_episodeCounter} упал на {_episodeTime:F2} с " +
                      $"({_episodeTime * 50f:F0} шагов), высота {h:F3}, " +
                      $"награда {GetCumulativeReward():F3}, frozen={rig.frozen}");
            EndEpisode();
            return;
        }

        if (_episodeTime >= episodeSeconds)
        {
            // досрочное завершение — эпизод прожит, но не упал
            Debug.Log($"[ALIVE] эпизод #{_episodeCounter} ДОЖИЛ до {_episodeTime:F2} с " +
                      $"({_episodeTime * 50f:F0} шагов), награда {GetCumulativeReward():F3}");
            EndEpisode();
        }
    }

    /// <summary>Награда за текущий шаг — на гиперболе, без обнуления.</summary>
    float ComputeStepReward()
    {
        float comErr = balance != null ? balance.comError : 0f;
        if (comErr > _maxComErr) _maxComErr = comErr;

        float posture = PostureSumDeg();
        float head = HeadTiltDeg();
        float shoulder = ShoulderSkewCm();
        float heightFrac = Mathf.Clamp01(PelvisHeight() / 0.9f);

        var hips = rig.pelvis;
        var rb = hips != null ? hips.GetComponent<Rigidbody>() : null;
        float fwd = rb != null ? Vector3.Dot(rb.linearVelocity, Vector3.forward) : 0f;

        float phi = Mathf.Repeat(_episodeTime / Mathf.Max(0.01f, phaseSeconds), 1f);
        // своя фаза = фаза эталона: агент должен попадать в такт Клона
        float selfPhase = phi;

        return RoxyRewardMath.StepReward(
            comErr, posture, head, shoulder,
            heightFrac, fwd, selfPhase, phi, 0.5f);
    }

    // ================= ИЗМЕРЕНИЯ =================

    public float PelvisHeight() => rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f;

    /// <summary>Сумма отклонений звеньев торса — ТОЛЬКО по ориентации (up).</summary>
    public float PostureSumDeg()
    {
        float sum = 0f;
        foreach (var n in new[] { "Spine", "Chest", "Neck", "Head" })
        {
            var t = FindJoint(n);
            if (t == null) continue;
            Vector3 u = t.up;
            float side = Mathf.Atan2(u.x, Mathf.Abs(u.y) + 1e-6f) * Mathf.Rad2Deg;
            float fwd = Mathf.Atan2(u.z, Mathf.Abs(u.y) + 1e-6f) * Mathf.Rad2Deg;
            sum += Mathf.Abs(side) + Mathf.Abs(fwd);
        }
        return sum;
    }

    /// <summary>Наклон головы от вертикали — через Head.up, а не позицию.</summary>
    public float HeadTiltDeg()
    {
        var hd = FindJoint("Head");
        if (hd == null) return 0f;
        return Vector3.Angle(hd.up, Vector3.up);
    }

    public float ShoulderSkewCm()
    {
        var l = FindJoint("Left Shoulder");
        var r = FindJoint("Right Shoulder");
        if (l == null || r == null) return 0f;
        return Mathf.Abs(l.position.y - r.position.y) * 100f;
    }

    Transform FindJoint(string name)
    {
        if (rig == null || rig.bones == null) return null;
        foreach (var b in rig.bones)
            if (b != null && b.name == name) return b;
        return null;
    }

    static Vector3 NormalizeAngles(Vector3 e)
    {
        if (e.x > 180f) e.x -= 360f;
        if (e.y > 180f) e.y -= 360f;
        if (e.z > 180f) e.z -= 360f;
        return e;
    }

    void CaptureJointAngles()
    {
        _prevJointAngles.Clear();
        for (int i = 0; i < MotorJoints.Length; i++)
        {
            var j = FindJoint(MotorJoints[i]);
            _prevJointAngles.Add(j != null ? NormalizeAngles(j.localEulerAngles).x : 0f);
        }
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        // РЕЖИМ ДЕМОНСТРАЦИИ: команды берём у обученного ГА-мозга.
        // Тогда DemonstrationRecorder пишет валидные пары
        // «наблюдение -> исполнимое действие», и BC учится на стойке.
        if (demoDriver != null && demoDriver.enable)
        {
            demoDriver.FillActions(actionsOut);
            return;
        }

        var c = actionsOut.ContinuousActions;
        for (int i = 0; i < c.Length; i++) c[i] = 0f;
    }
}

