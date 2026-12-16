using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// КОМАНДЫ ДЛЯ COMMAND-BASED ПОЛИТИКИ.
///
/// Зачем это вообще. Последовательное обучение (стойка -> мяч -> ходьба)
/// приводит к катастрофическому забыванию: веса перезаписываются под
/// последнюю задачу. Решение — одна сеть, которая получает КОМАНДУ и
/// учится на ВСЕХ режимах в каждом батче.
///
/// Режимы:
///   • Stand   — стоять (speed = 0, no balls)
///   • Rescue  — стоять и реагировать на удары (speed = 0, balls on)
///   • Walk    — идти с заданной скоростью (speed = 0.15 .. 0.8, no balls)
///   • WalkHit — идти И держать удары (speed > 0, balls on)
///
/// Сетка вероятностей задаётся весами в RoxyCommandAgent (30/30/40 + бонус).
/// Пока задание одно — мяч и ходьба, — режимы WalkHit можно держать на нуле.
/// </summary>
[DisallowMultipleComponent]
public class RoxyCommands : MonoBehaviour
{
    public enum Mode { Stand = 0, Rescue = 1, Walk = 2, WalkHit = 3 }

    [Header("Распределение режимов по эпизодам")]
    [Range(0f, 1f)] public float standWeight = 0.30f;
    [Range(0f, 1f)] public float rescueWeight = 0.30f;
    [Range(0f, 1f)] public float walkWeight = 0.40f;
    [Range(0f, 1f)] public float walkHitWeight = 0.00f;

    [Header("Скорость ходьбы в режиме Walk")]
    public float walkSpeedMin = 0.15f;
    public float walkSpeedMax = 0.80f;

    [Header("Текущий эпизод")]
    public Mode mode = Mode.Stand;
    public float desiredSpeed;
    public bool ballsEnabled;

    float[] _cum;   // накопительные веса для честного выбора

    void Awake() { RebuildCdf(); }

    void RebuildCdf()
    {
        _cum = new float[4];
        float s = standWeight + rescueWeight + walkWeight + walkHitWeight;
        if (s <= 1e-4f) s = 1f;
        _cum[0] = standWeight / s;
        _cum[1] = _cum[0] + rescueWeight / s;
        _cum[2] = _cum[1] + walkWeight / s;
        _cum[3] = 1f;
    }

    /// <summary>Выбрать режим на новый эпизод. Возвращает скорость для команды.</summary>
    public float SampleMode()
    {
        RebuildCdf();
        float r = Random.value;
        if (r <= _cum[0]) mode = Mode.Stand;
        else if (r <= _cum[1]) mode = Mode.Rescue;
        else if (r <= _cum[2]) mode = Mode.Walk;
        else mode = Mode.WalkHit;

        switch (mode)
        {
            case Mode.Walk:
            case Mode.WalkHit:
                desiredSpeed = Random.Range(walkSpeedMin, walkSpeedMax);
                break;
            default:
                desiredSpeed = 0f;
                break;
        }

        ballsEnabled = (mode == Mode.Rescue || mode == Mode.WalkHit);
        return desiredSpeed;
    }

    /// <summary>Нормированное значение для наблюдений (0..1).</summary>
    public float SpeedObservation => Mathf.Clamp01(desiredSpeed / 0.8f);

    /// <summary>Команда «мячи включены»: 1 = в этом эпизоде в неё бросают.</summary>
    public float BallsObservation => ballsEnabled ? 1f : 0f;
}
