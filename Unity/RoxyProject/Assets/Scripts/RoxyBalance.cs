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

    [Header("Регулятор (по умолчанию — человеческие значения)")]
    public float kp = 180f;           // жёсткость по положению ЦМ
    public float kd = 45f;            // демпфирование по скорости ЦМ
    public float tiltGain = 220f;     // реакция на НАКЛОН тела (главное для стойки)
    public float maxAnkleDeg = 14f;   // предел голеностопа в стойке
    public float maxHipDeg = 10f;
    public float ankleGain = 1.0f;
    public float hipGain = 1.0f;

    [Header("Цель")]
    /// <summary>
    /// СКРИПТОВОЕ УПРАВЛЕНИЕ ОТКЛЮЧЕНО.
    ///
    /// По ТЗ сознание не думает, какие мышцы напрягать, — это делает
    /// спинной мозг (нейросеть, RoxySpinalCord). Скриптовых ПД-регуляторов
    /// в управлении быть не должно.
    ///
    /// Этот компонент оставлен ТОЛЬКО как источник сенсоров: он считает ЦМ,
    /// скорость ЦМ, наклон и центр опоры. Он НИЧЕГО не командует мышцам.
    /// </summary>
    public bool enabledBalance = false;

    // Мышцы включены (RestoreAll) — иначе SetTarget не тянет.
    bool _musclesEnabled;
    /// <summary>Куда держать ЦМ относительно центра опоры, м (вперёд +Z).</summary>
    public Vector3 comTargetOffset = Vector3.zero;

    [Header("Совместимость (не используется для управления)")]
    public bool useDirectTorque = false;
    public float tiltRateDeg;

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
    public Transform pelvis;

    Vector3 _prevCom;
    float _swayAcc, _swayT;
    float _comSmoothY;
    bool _ready;

    /// <summary>Сбросить память сенсоров (не управление — его тут нет).</summary>
    public void ResetState()
    {
        _prevCom = Vector3.zero;
        _swayAcc = 0f;
        _swayT = 0f;
        comVelocity = Vector3.zero;
        comError = 0f;
        swayAmplitude = 0f;
    }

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
    // В обычной игре контроллер крутится в FixedUpdate. В batchmode редактора
    // физика идёт ручным шагом (SimulationMode.Script), и FixedUpdate НЕ
    // вызывается — поэтому логика вынесена в Step(), который тест зовёт сам.
    //
    // ЗАМЕР (плеер 17): когда физику ведёт демо (RoxyStage17Demo), FixedUpdate
    // тоже срабатывает — и Step() вызывается ДВАЖДЫ за шаг. Кукла уходила
    // на 111 см назад и падала до 18%, хотя в тесте тот же мозг стоит 99%.
    // Управляется флагом externalStep: демо выставляет его в true.
    public bool externalStep;

    void FixedUpdate()
    {
        if (externalStep) return;   // физику ведёт демо — не дублируем
        Step(Time.fixedDeltaTime);
    }

    public void Step(float dt)
    {
        EnsureInit();
        if (muscles == null || bodies == null || bodies.Length == 0) return;

        // ЦМ считаем ВСЕГДА — это замер состояния, он нужен и при выключенном
        // управлении (иначе диагностика показывает нули).
        ComputeCom(dt);

        // читаем через Rigidbody.position, а не Transform.position:
        // Transform.position при autoSyncTransforms=false может дёрнуть
        // синхронизацию и внести разброс (замер step_probe: остаток 10%).
        supportCenter = (leftFoot != null && rightFoot != null)
            ? (RBPos(leftFoot) + RBPos(rightFoot)) * 0.5f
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
        }
        tiltFwdDeg = tiltFwd;
        tiltSideDeg = tiltSide;

        // дальше — только управление
        if (!enabledBalance) return;

        // --- ПД по смещению ЦМ ---
        Vector3 accel = err * kp - comVelocity * kd;

        // --- ANKLE STRATEGY ---
        float aFwd = (-accel.z * ankleGain * 0.5f) + (-tiltFwd * tiltGain * 0.02f);
        float aSide = (accel.x * ankleGain * 0.5f) + (tiltSide * tiltGain * 0.02f);

        // --- HIP STRATEGY: подключается при большом отклонении ---
        float hipFactor = Mathf.Clamp01((comError - 0.015f) / 0.035f);
        float hFwd = (-accel.z * hipGain * 0.25f - tiltFwd * 1.5f) * hipFactor;

        // --- перенос веса между ногами ---
        // Разность команд на стопах смещает ЦД в сторону нагруженной ноги.
        float wDiff = (weightLeft - 0.5f) * 2f;       // −1..+1
        float wBias = wDiff * 3f;                     // градусы

        ankleCmdL = Mathf.Clamp(aFwd + aSide + wBias, -maxAnkleDeg, maxAnkleDeg);
        ankleCmdR = Mathf.Clamp(aFwd - aSide - wBias, -maxAnkleDeg, maxAnkleDeg);
        hipCmdL = Mathf.Clamp(hFwd, -maxHipDeg, maxHipDeg);
        hipCmdR = hipCmdL;

        // ВКЛЮЧИТЬ МЫШЦЫ ПЕРЕД ПОДАЧЕЙ ЦЕЛИ.
        //
        // ЗАМЕР (clip_balance): «только баланс» падал на 0.4 с, хотя
        // балансировщик подаёт углы. Причина: после RelaxAll() сила мышц
        // НУЛЕВАЯ, а SetTarget() задаёт только ЦЕЛЬ — пружины не тянут.
        // Сеть в стойке держала потому, что Think() каждый шаг заново
        // выставлял spring/damper/maxForce. Без сети этого никто не делал.
        if (!_musclesEnabled)
        {
            muscles.RestoreAll();
            _musclesEnabled = true;
        }

        muscles.SetTarget("Left Foot", ankleCmdL);
        muscles.SetTarget("Right Foot", ankleCmdR);
        muscles.SetTarget("Left leg", hipCmdL);
        muscles.SetTarget("Right leg", hipCmdR);

        // --- замер «живости» стойки: амплитуда колебаний ЦМ ---
        Vector3 d = com - _prevCom;
        d.y = 0f;
        _swayAcc += d.magnitude;
        _swayT += dt;
        if (_swayT >= 1f) { swayAmplitude = _swayAcc / _swayT; _swayAcc = 0f; _swayT = 0f; }
    }

    /// <summary>Позиция тела без обращения к Transform (не дёргает синхронизацию).</summary>
    static Vector3 RBPos(Transform t)
    {
        var rb = t.GetComponent<Rigidbody>();
        return rb != null ? rb.position : t.position;
    }

    void ComputeCom(float dt)
    {
        Vector3 sum = Vector3.zero;
        float m = 0f;
        for (int i = 0; i < bodies.Length; i++)
        {
            var rb = bodies[i];
            if (rb == null) continue;

            // ВАЖНО: не worldCenterOfMass!
            //
            // ЗАМЕР (step_probe): с вызовом body.Step() разброс высоты был
            // 89% (11%, 12%, 100%), без него — 1.1% (22%, 22%, 23%).
            // Сам Step ничего не пишет в физику, но ломал детерминизм.
            //
            // Причина: worldCenterOfMass — вычисляемое свойство, Unity
            // пересчитывает инерцию и может дёрнуть решатель. Читаем позу
            // напрямую: position + повёрнутый centerOfMass. Это чистое
            // чтение и не влияет на симуляцию.
            sum += (rb.position + rb.rotation * rb.centerOfMass) * rb.mass;
            m += rb.mass;
        }
        if (m <= 0f) return;

        Vector3 c = sum / m;
        comVelocity = (c - _prevCom) / Mathf.Max(1e-5f, dt);
        _prevCom = c;
        com = c;
    }

    // ------------------------------------------------------------------
    /// <summary>Ширина стойки: раздвигает/сдвигает стопы, не ломая позу.</summary>
    public void SetStanceWidth(float width)
    {
        stanceWidth = Mathf.Clamp(width, 0.05f, 0.45f);
        if (leftFoot == null || rightFoot == null) return;
        float half = stanceWidth * 0.5f;
        var hips = FindBone("Hips");
        float cx = hips != null ? hips.position.x : 0f;
        // сдвигаем только по X относительно таза
        var lp = leftFoot.position; lp.x = cx - half;
        var rp = rightFoot.position; rp.x = cx + half;
        leftFoot.position = lp;
        rightFoot.position = rp;
        Physics.SyncTransforms();
    }
}