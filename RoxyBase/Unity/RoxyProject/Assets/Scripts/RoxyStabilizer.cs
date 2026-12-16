using UnityEngine;

/// <summary>
/// АНАЛИТИЧЕСКИЙ СТАБИЛИЗАТОР СТОЙКИ (без нейросети) — «скриптовый учитель».
///
/// По требованию заказчика:
///   * входы: наклон корпуса (угол + угловая скорость), положение и скорость
///     ЦМ относительно опорной площадки стоп;
///   * режим 1 (малый наклон): ANKLE STRATEGY — коррекция лодыжками, голень
///     удерживается вертикально;
///   * режим 2 (наклон больше порога): HIP STRATEGY — таз и бёдра смещаются,
///     возвращая ЦМ над опорой;
///   * спина в любом режиме держит корпус вертикально над тазом (PD).
///   * выход: целевые углы для ВСЕХ суставов стойки (лодыжки, бёдра, колени,
///     спина, грудь) — команда в градусах для RoxyMuscles.SetTarget2D.
///
/// Коэффициенты — в настройках (подбираются по тестам). Это НЕ часть обучения:
/// в плеере/замере он не участвует, используется для дым-теста и датасета.
/// </summary>
public class RoxyStabilizer : MonoBehaviour
{
    public RoxyBalance balance;
    public RoxyMuscles muscles;

    [Header("Порог переключения ankle -> hip, градусы")]
    public float hipThreshold = 6f;

    [Header("ANKLE STRATEGY: PD по ЦМ (вперёд/назад)")]
    public float ankleKp = 120f;      // град на метр ошибки ЦМ (из работавшего учителя)
    public float ankleKd = 12f;      // град на м/с
    public float ankleTilt = -0.4f;   // град на градус наклона (знак из работавшего учителя)
    [Header("ANKLE STRATEGY: бок")]
    public float ankleSideKp = 90f;
    public float ankleSideKd = 10f;
    public float ankleSideTilt = 0.5f;

    [Header("HIP STRATEGY: PD по ЦМ")]
    // hip-стратегия: если hipAlwaysOn — работает всегда (не только выше порога)
    // hip-стратегия ВСЕГДА включена: с порогом держала 3.5 с, без порога 15 с.
    public bool hipAlwaysOn = true;
    public float hipKp = 80f;
    public float hipKd = 8f;
    public float hipTilt = 0.8f;
    public float hipSideKp = 60f;
    public float hipSideKd = 8f;
    public float hipSideTilt = 0.8f;

    [Header("СПИНА: PD по наклону корпуса (vertical over pelvis)")]
    // ЗАМЕР: спина-стабилизатор только мешает (spineKp 2 -> 4.38 с, spineKp 0 -> 15 с).
    // Корпус держат таз/бёдра (ankle+hip), спина остаётся свободной.
    public float spineKp = 0.0f;     // град на градус наклона
    public float spineKd = 0.2f;     // град на град/с

    [Header("ПРЕДЕЛЫ КОМАНД, градусы")]
    public float maxAnkleFwd = 10f, maxAnkleSide = 8f;
    public float maxHipFwd = 15f, maxHipSide = 10f;
    public float maxSpine = 12f, maxChest = 15f;

    [Header("Опорные точки")]
    public float comTargetFwd = 0.015f;

    float _tiltFwdPrev, _tiltSidePrev;
    public void EnsureInitPublic()
    {
        if (balance == null) balance = GetComponent<RoxyBalance>();
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();
        if (balance != null) balance.EnsureInit();
        if (muscles != null) muscles.EnsureInit();
    }

    public float TiltFwd { get; private set; }
    public float TiltSide { get; private set; }
    public bool HipMode { get; private set; }

    /// <summary>Только РАСЧЁТ команды (без применения к мышцам) — для разметки DAgger.</summary>
    public void ComputeCommand(float dt, float[] cmdOut)
    {
        Compute(dt, cmdOut);
    }

    /// <summary>Один шаг стабилизатора: расчёт + применение к мышцам.</summary>
    public void Step(float dt, float[] cmdOut = null)
    {
        Compute(dt, cmdOut);
        Apply(cmdOut);
    }

    void Compute(float dt, float[] cmdOut)
    {
        if (balance == null) balance = GetComponent<RoxyBalance>();
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();
        balance.EnsureInit(); muscles.EnsureInit();
        balance.Step(dt);   // обновляет com, comVelocity, supportCenter

        Vector3 com = balance.com, sup = balance.supportCenter, v = balance.comVelocity;
        Vector3 up = (balance.chest.position - balance.pelvis.position).normalized;

        TiltFwd = Mathf.Atan2(up.z, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
        TiltSide = Mathf.Atan2(up.x, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
        float wF = (TiltFwd - _tiltFwdPrev) / Mathf.Max(1e-4f, dt);
        float wS = (TiltSide - _tiltSidePrev) / Mathf.Max(1e-4f, dt);
        _tiltFwdPrev = TiltFwd; _tiltSidePrev = TiltSide;

        float eF = (com.z - sup.z) - comTargetFwd;
        float eS = com.x - sup.x;

        // режим
        float tiltAbs = Mathf.Max(Mathf.Abs(TiltFwd), Mathf.Abs(TiltSide));
        HipMode = tiltAbs > hipThreshold;
        float hipBlend = hipAlwaysOn ? 1f : Mathf.Clamp01((tiltAbs - hipThreshold) / 4f);

        // AS: лодыжка держит голень вертикально (коррекция ЦМ + наклон)
        float aF = -(ankleKp * eF + ankleKd * v.z) + ankleTilt * TiltFwd;
        float aS = -(ankleSideKp * eS + ankleSideKd * v.x) + ankleSideTilt * TiltSide;

        // HS: таз/бёдра возвращают ЦМ над опорой
        float hF = hipBlend * (hipKp * eF + hipKd * v.z) + hipBlend * hipTilt * TiltFwd;
        float hS = hipBlend * (hipSideKp * eS + hipSideKd * v.x) + hipBlend * hipSideTilt * TiltSide;

        // Спина: держит корпус вертикально над тазом (PD по наклону корпуса)
        float sp = -(spineKp * TiltFwd + spineKd * wF);

        aF = Mathf.Clamp(aF, -maxAnkleFwd, maxAnkleFwd);
        aS = Mathf.Clamp(aS, -maxAnkleSide, maxAnkleSide);
        hF = Mathf.Clamp(hF, -maxHipFwd, maxHipFwd);
        hS = Mathf.Clamp(hS, -maxHipSide, maxHipSide);
        sp = Mathf.Clamp(sp, -maxSpine, maxSpine);

        if (cmdOut != null && cmdOut.Length >= 20)
        {
            cmdOut[0] = hF;  cmdOut[1] = hS;
            cmdOut[2] = hF;  cmdOut[3] = -hS;
            cmdOut[4] = 0f;  cmdOut[5] = 0f;
            cmdOut[6] = 0f;  cmdOut[7] = 0f;
            cmdOut[8] = aF;  cmdOut[9] = aS;
            cmdOut[10] = aF; cmdOut[11] = -aS;
            cmdOut[12] = sp; cmdOut[13] = 0f;
            cmdOut[14] = sp * 0.5f; cmdOut[15] = 0f;
            cmdOut[16] = 0f; cmdOut[17] = 0f;
            cmdOut[18] = 0f; cmdOut[19] = 0f;
        }
        _lastA = new float[] { aF, aS, hF, hS, sp };
    }

    float[] _lastA = new float[5];

    void Apply(float[] cmdOut)
    {
        float aF = _lastA[0], aS = _lastA[1], hF = _lastA[2], hS = _lastA[3], sp = _lastA[4];
        // применяем: все суставы стойки
        muscles.SetTarget2D("Left Foot", aF, aS);
        muscles.SetTarget2D("Right Foot", aF, -aS);
        muscles.SetTarget2D("Left leg", hF, hS);
        muscles.SetTarget2D("Right leg", hF, -hS);
        muscles.SetTarget2D("Left Knee", 0f, 0f);
        muscles.SetTarget2D("Right Knee", 0f, 0f);
        muscles.SetTarget2D("Spine", sp, 0f);
        muscles.SetTarget2D("Chest", sp * 0.5f, 0f);
        muscles.SetTarget2D("Neck", 0f, 0f);
        muscles.SetTarget2D("Head", 0f, 0f);


        // АКТИВАЦИЯ = ПОЛНАЯ для управляемых суставов: команда — это целевой
        // угол, а не сила. ЗАМЕР: масштабирование активации по величине команды
        // (cmd/10) давало 10 % силы при цели 10° и стойка падала за 0.5 с.
        for (int i = 0; i < RoxyStanceAgent.LegJoints.Length; i++)
            muscles.SetActivation(RoxyStanceAgent.LegJoints[i], 1f);
    }
}
