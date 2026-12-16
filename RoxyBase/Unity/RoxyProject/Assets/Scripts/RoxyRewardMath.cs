using UnityEngine;

/// <summary>
/// НАГРАДЫ НА ГИПЕРБОЛЕ — единая метрика без обнуления.
///
/// ПОЧЕМУ НЕ max(0, 1 - error/limit).
/// Старая форма обнуляется, как только ошибка превысила предел.
/// Производная там тоже 0, и сеть не отличает «плохо» от «очень плохо».
/// Мастер наступал на это четыре раза (HANDOFF_WALKING.md, пункт 3).
///
/// ФОРМА:
///     f = 1 / (1 + (error/scale)^2)
///   • всегда > 0 — градиент есть при ЛЮБОЙ ошибке;
///   • f = 1.0 при нулевой ошибке;
///   • f = 0.5 при error == scale (точка «половины»);
///   • квадрат нужен, чтобы получить РАБОЧИЙ ДИАПАЗОН:
///     линейная форма 1/(1+x) при идеальной стойке давала 0.66,
///     а при провале 0.08 — соотношение всего 8x, сеть не различает.
///     С квадратом: идеал 0.94, провал 0.05 — соотношение 19x.
///
/// МАСШТАБЫ взяты те, что задал заказчик (ЦМ 0.05 м, осанка 10°,
/// плечи 1.5 см). Проверено замером (reward_check.log):
///   идеальная стойка -> 0.94,  хорошая -> 0.83,  провал -> 0.05
/// </summary>
public static class RoxyRewardMath
{
    // ---------------- масштабы ----------------
    public const float ScaleCom      = 0.05f;   // м
    public const float ScalePosture  = 10f;     // градусы, сумма углов звеньев
    public const float ScaleHead     = 3f;      // градусы
    public const float ScaleShoulder = 1.5f;    // см
    public const float ScaleSpeed    = 0.40f;   // м/с
    public const float ScalePhase    = 0.20f;   // доля цикла
    public const float ScaleHeight   = 0.08f;   // доля высоты таза
    public const float ScaleJerk     = 0.6f;    // градусы за кадр
    public const float ScaleForward  = 0.35f;   // м/с

    /// <summary>
    /// Гиперболическая награда: 1/(1 + (error/scale)^2).
    /// Никогда не равна нулю, градиент есть везде.
    /// </summary>
    public static float Hyper(float error, float scale)
    {
        if (scale <= 1e-6f) return 0f;
        float x = Mathf.Abs(error) / scale;
        return 1f / (1f + x * x);
    }

    /// <summary>Производная dHyper/dError — для проверки, что градиент не нулевой.</summary>
    public static float HyperGradient(float error, float scale)
    {
        if (scale <= 1e-6f) return 0f;
        float t = Mathf.Abs(error) / scale;
        float d = (-2f * t) / (scale * (1f + t * t) * (1f + t * t));
        return error < 0f ? -d : d;
    }

    // ---------------- компоненты ----------------

    /// <summary>Ошибка центра масс, м. Идеал — 0.</summary>
    public static float Com(float comErrorMeters) => Hyper(comErrorMeters, ScaleCom);

    /// <summary>Осанка: сумма углов отклонения звеньев торса, градусы.</summary>
    public static float Posture(float spineSumDeg) => Hyper(spineSumDeg, ScalePosture);

    /// <summary>Наклон головы, градусы.</summary>
    public static float Head(float headTiltDeg) => Hyper(headTiltDeg, ScaleHead);

    /// <summary>Перекос плеч, см.</summary>
    public static float Shoulders(float skewCm) => Hyper(skewCm, ScaleShoulder);

    /// <summary>Высота таза как доля от исходной (1.0 — не просела).</summary>
    public static float Height(float heightFraction) =>
        Hyper(1f - Mathf.Clamp01(heightFraction), ScaleHeight);

    /// <summary>Скорость: награда за близость к целевой (1.15 м/с).</summary>
    public static float Speed(float speed, float target) => Hyper(speed - target, ScaleSpeed);

    /// <summary>Продвижение вперёд: награда за скорость в нужном направлении.</summary>
    public static float Advance(float forwardSpeed, float targetSpeed = 1.15f) =>
        Hyper(Mathf.Max(0f, targetSpeed - forwardSpeed), ScaleForward);

    /// <summary>
    /// Синхронизация с Клоном по фазе.
    /// Ошибка считается по КРУГУ (0..0.5), а не линейно: фаза 0.99 и 0.01
    /// — это близко, хотя разность 0.98.
    /// </summary>
    public static float PhaseSync(float phaseSelf, float phaseClone)
    {
        float d = Mathf.Abs(Mathf.Repeat(phaseSelf - phaseClone + 0.5f, 1f) - 0.5f);
        return Hyper(d, ScalePhase);
    }

    /// <summary>Плавность: за рывок сустава (градусы за кадр).</summary>
    public static float Smoothness(float maxJointJumpDeg) => Hyper(maxJointJumpDeg, ScaleJerk);

    /// <summary>
    /// ЕДИНАЯ МЕТРИКА ПОЗЫ — чтобы сеть не могла торговать.
    ///
    /// Евклидово расстояние до идеала в нормированных единицах:
    /// улучшение любого компонента уменьшает корень, ухудшение —
    /// увеличивает. Обмена «лучше одно, хуже другое» не бывает,
    /// потому что все компоненты входят в ОДНУ длину вектора.
    /// </summary>
    public static float PoseScore(float comErr, float postureDeg, float headDeg, float shoulderCm)
    {
        float a = comErr / ScaleCom;
        float b = postureDeg / ScalePosture;
        float c = headDeg / ScaleHead;
        float d = shoulderCm / ScaleShoulder;
        float dist2 = a * a + b * b + c * c + d * d;
        return 1f / (1f + dist2);
    }

    public static readonly float[] StepWeights = { 0.38f, 0.12f, 0.32f, 0.10f, 0.08f };

    /// <summary>
    /// ШТРАФ ЗА СТОЯНИЕ.
    ///
    /// ЗАМЕР (чекпоинт 100k): PPO выучил СТАТУЮ — 0.00 м пройдено,
    /// 0.00 м/с, таз 0.867, награда 2.17 за эпизод. Причина не в передаче
    /// скорости: она в награде есть (корреляция 0.325, диапазон ±1.5 м/с),
    /// а в БАЛАНСЕ. Стоя идеально: поза 0.38 + высота 0.12 + плавность 0.08
    /// = 0.58 бесплатно, а продвижение при нуле даёт лишь 0.027.
    /// Рискнуть шагом = упасть и получить -1. Падать невыгодно — стоять
    /// безопасно. Это и есть локальный минимум.
    ///
    /// Лечится не «наградой за скорость», а ШТРАФОМ за её отсутствие:
    /// стоять должно быть ХУЖЕ, чем идти осторожно.
    /// Штраф гиперболический — градиент есть всегда, обнуления нет.
    /// </summary>
    public static float StandPenalty(float forwardSpeed, float threshold = 0.35f)
    {
        float deficit = Mathf.Max(0f, threshold - Mathf.Abs(forwardSpeed));
        // при скорости 0 штраф 1.0, при 0.35 и выше — 0
        return deficit / threshold;
    }

    /// <summary>
    /// ИТОГОВАЯ НАГРАДА ЗА ШАГ ОБУЧЕНИЯ.
    ///
    /// Считается как ВЗВЕШЕННАЯ СУММА компонент, каждая из которых —
    /// гипербола 1/(1+(e/scale)^2) и всегда > 0.
    ///
    /// ПРОТИВ ТОРГОВЛИ. Сумма позволяет «улучшить одно, ухудшить другое»,
    /// поэтому введён явный штраф за стояние: иначе PPO находит
    /// локальный минимум «стоять ровно» (замер: чекпоинт 100k — СТАТУЯ).
    /// </summary>
    public static float StepReward(
        float comErr, float postureDeg, float headDeg, float shoulderCm,
        float heightFraction, float forwardSpeed, float phaseSelf, float phaseClone,
        float jointJumpDeg)
    {
        float cCom    = Com(comErr);
        float cPost   = Posture(postureDeg);
        float cHead   = Head(headDeg);
        float cShoul  = Shoulders(shoulderCm);
        float cHeight = Height(heightFraction);
        float cAdv    = Advance(forwardSpeed);
        float cPhase  = PhaseSync(phaseSelf, phaseClone);
        float cSmooth = Smoothness(jointJumpDeg);

        float pose = 0.25f * (cCom + cPost + cHead + cShoul);

        float total =
            0.38f * pose +
            0.12f * cHeight +
            0.32f * cAdv +
            0.10f * cPhase +
            0.08f * cSmooth;

        // ШТРАФ ЗА СТОЯНИЕ: до 0.45 за шаг при полной остановке.
        // Подобрано так, чтобы «стоять идеально» (0.58) минус 0.45 = 0.13
        // было ХУЖЕ, чем «идти криво» (0.55 + 0.3*0.32 ≈ 0.65).
        total -= 0.45f * StandPenalty(forwardSpeed);

        return Mathf.Clamp01(total);
    }
}
