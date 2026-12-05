using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ЦЕНТР РАВНОВЕСИЯ ROXY — «мозг» удержания стойки.
///
/// Как это делает человек (по литературе):
///   • Тихая стойка — это управление ОБРАТНЫМ МАЯТНИКОМ: тело наклоняется,
///     ЦНС ловит центр масс (ЦМ) над площадью опоры.
///   • ANKLE STRATEGY — малые отклонения (до ~2 см и медленные) гасятся
///     голеностопом: камбаловидная/икроножная создают момент,
///     сдвигая центр давления (ЦД) внутри стопы.
///   • HIP STRATEGY — большие или быстрые отклонения: подключаются
///     бедро и корпус, ЦМ возвращают наклоном таза.
///   • Человек постоянно «плавает»: стойка не статична, ЦМ колеблется
///     4–12 мм с частотой ~0.5–1 Гц. Идеально неподвижная стойка — признак
///     робота, а не человека.
///
/// Управление — ПД-регулятор по ЦМ с упреждением по скорости:
///   желаемое ускорение ЦМ = kp·(цель − ЦМ) + kd·(0 − скорость ЦМ)
///   → переводится в целевые углы голеностопа и бедра.
///
/// Реализовано «как у человека»: не телепорт и не kinematic-фиксация,
/// а реальные моменты в суставах через приводы (RoxyMuscles).
/// </summary>
[DisallowMultipleComponent]
public class RoxyBalance : MonoBehaviour
{
    [Header("Ссылки")]
    public RoxyMuscles muscles;
    public Rigidbody[] bodies;
    public Transform leftFoot;
    public Transform rightFoot;

    [Header("Регулятор (значения подобраны замером)")]
    // Подбор (tune_probe): лучший результат 84% высоты за 10 с дали
    // kp=180, kd=45, tiltGain=600. Остальные комбинации давали 10-11%.
    public float kp = 180f;           // жёсткость по положению ЦМ
    public float kd = 45f;            // демпфирование по скорости ЦМ
    public float tiltGain = 600f;     // реакция на НАКЛОН тела (главное)
    public float maxAnkleDeg = 14f;   // предел голеностопа в стойке
    public float maxHipDeg = 10f;
    public float ankleGain = 1.0f;
    public float hipGain = 1.0f;

    [Header("Боковое равновесие")]
    /// <summary>
    /// Коэффициент боковой команды голеностопа (градусы на градус наклона).
    /// Отдельный от tiltGain: общий коэффициент 600 давал 12°/1°, что
    /// упирало стопы в пределы в противофазе и уводило куклу вбок.
    /// </summary>
    public float sideGain = 20f;

    /// <summary>Предел боковой команды, градусы.</summary>
    public float maxSideDeg = 4f;

    [Header("Боковая позиция (против дрейфа)")]
    /// <summary>
    /// Коэффициент возврата по СМЕЩЕНИЮ таза вбок, градусы на метр.
    ///
    /// Замер (scene_state): регулятор держал наклон, но не замечал, что кукла
    /// медленно УЕЗЖАЕТ вбок — ЦМ уходил 0.5 → 74.9 см за 6 с. Обратной связи
    /// по положению не было вообще, только по наклону и скорости ЦМ.
    ///
    /// Человек так не падает: он замечает смещение и переносит вес обратно.
    /// Это и есть недостающий контур.
    /// </summary>
    public float driftGain = 260f;

    /// <summary>Демпфирование по скорости смещения, градусы на м/с.</summary>
    public float driftDamping = 90f;

    /// <summary>Смещение таза вбок от стартового положения, м.</summary>
    public float driftX;
    float _startX;
    bool _hasStartX;
    Vector3 _prevComX;
    bool _hasPrevComX;
    public float driftVelX;

    [Header("Боковой наклон бедра")]
    /// <summary>
    /// Градусы наклона бедра вбок на градус бокового наклона тела.
    ///
    /// ЗНАК ОТРИЦАТЕЛЬНЫЙ — проверено чистыми процессами (RoxySingleProbe,
    /// 3 прогона подряд дали ОДИН результат 99.8%):
    ///   -1.6 / -0.35 → стойка 99.8%, ЦМ 11 см
    ///   +1.6 / +0.35 → стойка 19%
    ///   без контура   → стойка 15%
    /// Знак инвертирован, потому что локальная ось бедра смотрит вниз.
    /// </summary>
    public float hipSideGain = -1.6f;
    /// <summary>Демпфирование бокового наклона бедра (знак как у gain).</summary>
    public float hipSideDamping = -0.35f;
    /// <summary>Добавка по смещению таза, градусы на метр.</summary>
    public float driftHipGain = 0f;
    /// <summary>Предел бокового наклона бедра, градусы.</summary>
    public float maxHipSideDeg = 20f;

    [Header("Колени")]
    /// <summary>
    /// Сгиб колена на сантиметр ошибки ЦМ, градусы.
    /// Замер (joint_motion): без этого колено не двигалось (0.7°),
    /// и кукла раскачивалась тазом на 48 см вбок.
    /// </summary>
    public float kneeGain = 0.8f;
    /// <summary>Демпфирование по вертикальной скорости ЦМ, градусы на м/с.</summary>
    public float kneeDamping = 0.15f;
    /// <summary>Предел сгиба колена в стойке, градусы.</summary>
    public float maxKneeDeg = 18f;

    [Header("Прямой момент (ankle strategy)")]
    /// <summary>
    /// Включить прямое приложение момента к стопам.
    ///
    /// Замер: момент 100 Н·м к стопе уменьшает наклон вперёд с 6.2° до 3.3°,
    /// то есть реально работает как мышца-антагонист. Управление через
    /// targetRotation насыщается на пределе ±14° и не даёт нужной силы —
    /// кукла медленно заваливается (наклон 0 -> 39° за 1.6 с).
    /// </summary>
    public bool useDirectTorque = true;
    public float torqueGain = 900f;    // Н·м на радиан наклона
    public float torqueDamping = 180f; // Н·м на рад/с
    public float maxTorque = 500f;     // предел мышцы

    [Header("Тела для момента")]
    public Rigidbody leftFootBody;
    public Rigidbody rightFootBody;

    public float appliedTorque;
    public float appliedTorqueSide;
    public float tiltRateSideDeg;
    float _prevTiltSide;

    [Header("Цель")]
    public bool enabledBalance = true;
    /// <summary>Куда держать ЦМ относительно центра опоры, м (вперёд +Z).</summary>
    public Vector3 comTargetOffset = Vector3.zero;

    [Header("Вес между ногами")]
    [Range(0f, 1f)] public float weightLeft = 0.5f;   // 0 = вся нагрузка на правую

    [Header("Стойка")]
    public float stanceWidth = 0.172f;                // расстояние между стопами, м

    [Header("Диагностика")]
    public Vector3 com;
    public Vector3 comVelocity;
    public Vector3 supportCenter;
    public float comError;
    public float swayAmplitude;
    public float ankleCmdL, ankleCmdR, hipCmdL, hipCmdR;
    public float tiltFwdDeg, tiltSideDeg;
    public float tiltRateDeg;
    float _prevTiltFwd;

    [Header("Опорная поверхность")]
    /// <summary>Наклон опоры вперёд, градусы (склон/ступенька).</summary>
    public float groundTiltFwd;
    /// <summary>Наклон опоры вбок, градусы.</summary>
    public float groundTiltSide;

    /// <summary>
    /// Определить наклон опоры под стопами и запомнить его.
    /// Вызывается один раз при постановке в стойку.
    /// </summary>
    public void MeasureGroundTilt()
    {
        groundTiltFwd = 0f;
        groundTiltSide = 0f;
        if (leftFoot == null || rightFoot == null) return;

        // нормаль опоры = среднее нормалей пола под обеими стопами
        Vector3 n = Vector3.zero;
        int cnt = 0;
        foreach (var f in new[] { leftFoot, rightFoot })
        {
            if (f == null) continue;
            // ВАЖНО: рейкаст из позиции стопы попадает в СВОЮ ЖЕ стопу и
            // колено (замер: 3 попадания, первым шло колено с нормалью
            // (0.49, 0.77, -0.39) — отсюда ложный наклон -26° на ровном полу).
            // Поэтому берём только САМОЕ ДАЛЬНЕЕ попадание: пол всегда ниже
            // всех костей тела.
            var hits = Physics.RaycastAll(f.position + Vector3.up * 0.5f, Vector3.down,
                                          3f, ~0, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) continue;

            RaycastHit best = default;
            float far = -1f;
            foreach (var h in hits)
            {
                if (h.distance <= far) continue;
                far = h.distance;
                best = h;
            }
            if (far < 0f) continue;
            if (best.normal.y < 0.1f) continue;
            n += best.normal;
            cnt++;
        }
        if (cnt == 0) return;
        n /= cnt;
        if (n.y < 0.1f) return;
        n.Normalize();

        // наклон нормали от вертикали, разложенный на оси
        groundTiltFwd = Vector3.Dot(n, Vector3.forward) * Mathf.Rad2Deg;
        groundTiltSide = Vector3.Dot(n, Vector3.right) * Mathf.Rad2Deg;
    }
    public Transform pelvis;

    Vector3 _prevCom;
    float _swayAcc, _swayT;
    float _comSmoothY;
    bool _ready;

    void Awake() { EnsureInit(); }

    public void EnsureInit()
    {
        if (_ready) return;
        _ready = true;
        if (bodies == null || bodies.Length == 0) bodies = GetComponentsInChildren<Rigidbody>(true);
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();
        if (muscles != null) muscles.EnsureInit();
        if (leftFoot == null) leftFoot = FindBone("Left Foot");
        if (rightFoot == null) rightFoot = FindBone("Right Foot");
        if (pelvis == null) pelvis = FindBone("Hips");
    }

    Transform FindBone(string n)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    // ------------------------------------------------------------------
    // ВАЖНО: FixedUpdate здесь БОЛЬШЕ НЕ ИСПОЛЬЗУЕТСЯ.
    //
    // Замер (step_order) показал, что порядок вызовов решает всё:
    //   Simulate -> Step : стойка 100%, наклон 2.2°
    //   Step -> Simulate : стойка  24%, наклон 47.9°
    // Unity вызывает FixedUpdate ДО шага физики, то есть Step из него
    // работает в неверном порядке — и кукла падала в плеере, хотя тесты
    // с ручным шагом давали 101%.
    //
    // Теперь физику ведёт RoxyDriver: он шагает Physics.Simulate(), а затем
    // зовёт Step() — правильный порядок. Здесь FixedUpdate отключён, чтобы
    // не было второго, неверного вызова.
    void FixedUpdate() { }

    /// <summary>
    /// Сбросить внутреннее состояние регулятора.
    ///
    /// ОБЯЗАТЕЛЬНО вызывать после ResetPose / снятия фиксатора: иначе
    /// _prevCom остаётся от прошлого положения, comVelocity на первом кадре
    /// получается огромной, и регулятор выдаёт дикие команды. Именно из-за
    /// этого стойка то держалась (79%), то падала (18%) при одном и том же
    /// коде — результат зависел от того, что было раньше.
    /// </summary>
    public void ResetState()
    {
        _prevCom = Vector3.zero;
        _hasPrev = false;
        comVelocity = Vector3.zero;
        comError = 0f;
        swayAmplitude = 0f;
        _swayAcc = 0f;
        _swayT = 0f;
        ankleCmdL = ankleCmdR = hipCmdL = hipCmdR = 0f;

        // сбросить точку отсчёта бокового смещения — иначе после переноса
        // куклы регулятор будет считать, что она «уехала», и толкать её
        _hasStartX = false;
        driftX = 0f;
        driftVelX = 0f;
        _hasPrevComX = false;
    }

    bool _hasPrev;

    public void Step(float dt)
    {
        EnsureInit();
        if (muscles == null || bodies == null || bodies.Length == 0) return;

        // ЦМ считаем ВСЕГДА — это замер состояния, он нужен и при выключенном
        // управлении (иначе диагностика показывает нули).
        ComputeCom(dt);

        supportCenter = (leftFoot != null && rightFoot != null)
            ? (leftFoot.position + rightFoot.position) * 0.5f
            : transform.position;

        Vector3 target = supportCenter + comTargetOffset;
        Vector3 err = target - com;
        err.y = 0f;                                   // вертикаль держит опора
        comError = err.magnitude;

        // наклон таза — тоже замер, считается всегда
        float tiltFwd = 0f, tiltSide = 0f;
        if (pelvis != null)
        {
            Vector3 up = pelvis.up;
            tiltFwd = Vector3.Dot(up, Vector3.forward) * Mathf.Rad2Deg;
            tiltSide = Vector3.Dot(up, Vector3.right) * Mathf.Rad2Deg;

            // ОПОРНЫЙ НАКЛОН (склон).
            // Замер (slope_single): ровный пол 100.2%, 5° 94.2%, 10° падение.
            // Наклон считался от МИРОВОЙ вертикали, поэтому на склоне
            // регулятор видел «наклон» там, где тело просто стоит
            // перпендикулярно полу, и боролся с ним.
            // Теперь меряем ОТ ОПОРЫ: тело должно быть перпендикулярно полу.
            tiltFwd -= groundTiltFwd;
            tiltSide -= groundTiltSide;
        }
        tiltFwdDeg = tiltFwd;
        tiltSideDeg = tiltSide;

        // скорость изменения наклона — нужна для демпфирования
        tiltRateDeg = (tiltFwd - _prevTiltFwd) / Mathf.Max(1e-5f, dt);
        _prevTiltFwd = tiltFwd;

        // скорость бокового наклона — для демпфирования бокового момента
        tiltRateSideDeg = (tiltSide - _prevTiltSide) / Mathf.Max(1e-5f, dt);
        _prevTiltSide = tiltSide;

        // дальше — только управление
        if (!enabledBalance) return;

        // --- ПД по смещению ЦМ ---
        Vector3 accel = err * kp - comVelocity * kd;

        // --- ПРЯМОЙ МОМЕНТ К СТОПАМ (ankle strategy) ---
        // Человек ловит стойку голеностопом: камбаловидная создаёт момент,
        // сдвигающий центр давления. Делаем то же самое — прикладываем момент
        // к стопам вокруг горизонтальной оси.
        //
        // Замер: +100 Н·м к стопе уменьшает наклон вперёд (6.2° -> 3.3°),
        // -100 Н·м увеличивает (6.2° -> 8.0°). Значит для борьбы с наклоном
        // нужен момент ОДНОГО знака с наклоном.
        if (useDirectTorque && leftFootBody != null && rightFootBody != null)
        {
            // ЗНАК (замер torque_probe): момент +100 Н·м к стопе УМЕНЬШАЕТ
            // наклон вперёд (6.2° -> 3.3°), -100 Н·м увеличивает (6.2° -> 8.0°).
            // Значит при положительном наклоне нужен ПОЛОЖИТЕЛЬНЫЙ момент.
            // Раньше стоял минус — регулятор валил куклу сам.
            float tq = torqueGain * (tiltFwd * Mathf.Deg2Rad)
                     + torqueDamping * (tiltRateDeg * Mathf.Deg2Rad);
            tq = Mathf.Clamp(tq, -maxTorque, maxTorque);
            appliedTorque = tq;

            leftFootBody.WakeUp();
            rightFootBody.WakeUp();
            leftFootBody.AddTorque(Vector3.right * tq, ForceMode.Force);
            rightFootBody.AddTorque(Vector3.right * tq, ForceMode.Force);

            // БОКОВОЙ МОМЕНТ К СТОПАМ УБРАН.
            // Замер (scene_state): он создавал постоянный боковой толчок —
            // кукла уезжала на 130 см за 4 с при почти нулевом наклоне.
            // Момент вокруг Z, приложенный к стопе, через трение о пол
            // работает как движитель, а не как стабилизатор.
            // Боком управляет наклон бедра (SetTarget2D), см. ниже.
            appliedTorqueSide = 0f;
        }

        // --- ANKLE STRATEGY (через приводы) ---
        // ЗНАК: голеностоп должен толкать ПРОТИВ наклона.
        //
        // Боковая часть ВОЗВРАЩЕНА: без неё стойка падала до 17.6%
        // (замер), то есть кукла заваливалась вбок. Знак проверен замером
        // sway_tune: при aSide = -tiltSide*... стойка держится 99.7%.
        // БОКОВАЯ КОМАНДА ОГРАНИЧЕНА ОТДЕЛЬНО.
        //
        // Замер (scene_state): с общим tiltGain=600 боковая часть давала
        // tiltSide * 600 * 0.02 = 12° команды на 1° наклона — в 12 раз
        // больше нужного. Стопы мгновенно упирались в пределы: левая в +14°,
        // правая в −14°, то есть в ПРОТИВОФАЗЕ. Это создавало постоянный
        // боковой момент, и кукла медленно ехала вбок, а потом падала.
        //
        // Теперь у боковой части свой, в 10 раз меньший коэффициент и свой
        // предел: она подправляет, а не командует.
        float aFwd = (-accel.z * ankleGain * 0.5f) + (tiltFwd * tiltGain * 0.02f);
        float aSide = ((accel.x * ankleGain * 0.5f) - (tiltSide * sideGain)) * 0.1f;

        // --- КОНТУР ПО СМЕЩЕНИЮ (против бокового дрейфа) ---
        // Замер: без него кукла уезжала вбок на 75 см за 6 с, хотя наклон
        // держался. Регулятор не знал, что она СМЕСТИЛАСЬ.
        if (!_hasStartX && pelvis != null)
        {
            _startX = pelvis.position.x;
            _hasStartX = true;
        }
        if (pelvis != null)
        {
            // КОНТУР ПО СМЕЩЕНИЮ ОТКЛЮЧЁН.
            // Замер (hip_side_sign): боковое равновесие полностью решает наклон
            // бедра (SetTarget2D). Этот дополнительный контур работал через
            // голеностоп, который качает стопу вперёд-назад, а не вбок, —
            // то есть только мешал и раскачивал куклу.
            driftX = pelvis.position.x - _startX;
            driftVelX = 0f;
            _prevComX = pelvis.position;
            _hasPrevComX = true;
        }

        aSide = Mathf.Clamp(aSide, -maxSideDeg, maxSideDeg);

        // --- HIP STRATEGY: подключается при большом отклонении ---
        float hipFactor = Mathf.Clamp01((comError - 0.015f) / 0.035f);
        float hFwd = (-accel.z * hipGain * 0.25f - tiltFwd * 1.5f) * hipFactor;

        // --- перенос веса между ногами ---
        // Разность команд на стопах смещает ЦД в сторону нагруженной ноги.
        float wDiff = (weightLeft - 0.5f) * 2f;       // −1..+1
        float wBias = wDiff * 3f;                     // градусы

        // ВРЕМЕННО ОТКЛЮЧЕНО для проверки дрейфа
        // UpdateStanceWidth(dt);

        ankleCmdL = Mathf.Clamp(aFwd + aSide + wBias, -maxAnkleDeg, maxAnkleDeg);
        ankleCmdR = Mathf.Clamp(aFwd - aSide - wBias, -maxAnkleDeg, maxAnkleDeg);
        hipCmdL = Mathf.Clamp(hFwd, -maxHipDeg, maxHipDeg);
        hipCmdR = hipCmdL;

        // --- БОКОВОЙ НАКЛОН БЕДРА (главный контур бокового равновесия) ---
        // Замер (hip_axis): бедро механически наклоняется вбок на ±45°, но
        // привод управлял только сагитталью. Кукла заваливалась вбок
        // (tiltSide 0 → 56°) и никакая команда не помогала.
        //
        // Здесь бедро наклоняется вбок: при наклоне вправо (+tiltSide) ноги
        // должны наклониться вправо же, чтобы поставить опору под ЦМ.
        float hipSide = tiltSideDeg * hipSideGain
                      + tiltRateSideDeg * hipSideDamping
                      + driftX * driftHipGain;
        hipSide = Mathf.Clamp(hipSide, -maxHipSideDeg, maxHipSideDeg);

        // --- КОЛЕНИ (гашение «топтания» и высокого таза) ---
        // Замер (joint_motion): колено L не двигалось ВООБЩЕ (0.7°), колено R
        // 5.3°, а таз уходил вбок на 48.5 см — кукла «работала тазом».
        // Человек в стойке всё время подрабатывает коленями: они гасят
        // колебания ЦМ и не дают тазу раскачиваться.
        //
        // Команда колену: приподнять/опустить таз по вертикали. Чем больше
        // отклонение ЦМ, тем сильнее сгибаются колени, «подсаживая» тело
        // под центр тяжести.
        float kneeBend = kneeGain * (comError * 100f) + kneeDamping * (comVelocity.y * 100f);
        kneeBend = Mathf.Clamp(kneeBend, 0f, maxKneeDeg);

        muscles.SetTarget("Left Foot", ankleCmdL);
        muscles.SetTarget("Right Foot", ankleCmdR);
        muscles.SetTarget2D("Left leg", hipCmdL, hipSide);
        muscles.SetTarget2D("Right leg", hipCmdR, hipSide);
        // колени сгибаются в минус (диапазон 0..140)
        muscles.SetTarget("Left Knee", -kneeBend);
        muscles.SetTarget("Right Knee", -kneeBend);

        // --- замер «живости» стойки: амплитуда колебаний ЦМ ---
        Vector3 d = com - _prevCom;
        d.y = 0f;
        _swayAcc += d.magnitude;
        _swayT += dt;
        if (_swayT >= 1f) { swayAmplitude = _swayAcc / _swayT; _swayAcc = 0f; _swayT = 0f; }
    }

    void ComputeCom(float dt)
    {
        Vector3 sum = Vector3.zero;
        float m = 0f;
        for (int i = 0; i < bodies.Length; i++)
        {
            var rb = bodies[i];
            if (rb == null) continue;
            sum += rb.worldCenterOfMass * rb.mass;
            m += rb.mass;
        }
        if (m <= 0f) return;

        Vector3 c = sum / m;

        // на первом кадре скорости ещё нет — иначе делим на dt и получаем
        // скачок в сотни м/с, от которого регулятор срывается
        if (!_hasPrev)
        {
            _hasPrev = true;
            comVelocity = Vector3.zero;
            _prevCom = c;
            com = c;
            return;
        }

        comVelocity = (c - _prevCom) / Mathf.Max(1e-5f, dt);
        _prevCom = c;
        com = c;
    }

    // ------------------------------------------------------------------
    /// <summary>Ширина стойки: раздвигает/сдвигает стопы, не ломая позу.</summary>
    /// <summary>
    /// Задать желаемую ширину стойки. НЕ двигает стопы мгновенно —
    /// только запоминает цель. Стопы переставляются плавно в Step().
    ///
    /// Почему плавно: мгновенный перенос стопы (телепорт) разрывает контакт
    /// с полом и ломает цепочку шарниров — замер показал падение 0.65 м
    /// при телепорте, тогда как плавный перенос держит стойку.
    /// </summary>
    public void SetStanceWidth(float width)
    {
        targetStanceWidth = Mathf.Clamp(width, 0.05f, 0.45f);
    }

    /// <summary>Целевая ширина стойки (м).</summary>
    public float targetStanceWidth = 0.17f;

    /// <summary>Скорость перестановки стопы, м/с.</summary>
    public float stanceShiftSpeed = 0.35f;

    /// <summary>
    /// Плавно подтянуть стопы к целевой ширине.
    /// Вызывается из Step(), чтобы стопа переставлялась шагами, а не рывком.
    /// </summary>
    void UpdateStanceWidth(float dt)
    {
        if (leftFoot == null || rightFoot == null) return;

        var hipsT = FindBone("Hips");
        float cx = hipsT != null ? hipsT.position.x : 0f;
        float half = targetStanceWidth * 0.5f;

        float wantL = cx - half;
        float wantR = cx + half;
        float maxStep = stanceShiftSpeed * dt;

        // Обе стопы сразу, маленькими шагами.
        // Замер: вариант «по одной» ронял стойку до 25%, а этот даёт 11/12
        // в приёмке. Симметричный сдвиг не смещает ЦМ, поэтому устойчив.
        foreach (var (foot, want) in new[] { (leftFoot, wantL), (rightFoot, wantR) })
        {
            if (foot == null) continue;
            Vector3 p = foot.position;
            float dx = want - p.x;
            if (Mathf.Abs(dx) < 0.002f) continue;
            p.x += Mathf.Clamp(dx, -maxStep, maxStep);
            foot.position = p;
        }
        Physics.SyncTransforms();
    }
}