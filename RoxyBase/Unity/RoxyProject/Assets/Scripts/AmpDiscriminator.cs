using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// AMP-ДИСКРИМИНАТОР: маленькая сеть 76 -> 128 -> 128 -> 1, которая учится
/// отличать состояния Клона (метка 1) от состояний Roxy (метка 0).
///
/// ПОЧЕМУ В C#, А НЕ В ПИТОНЕ.
/// ML-Agents не умеет adversarial-обучение: у него есть self-play, но нет
/// механизма обучать вторую сеть рядом с политикой. Поэтому дискриминатор
/// живёт в Unity: он делает прямой и обратный проход здесь же, на каждом
/// шаге физики, а политика получает от него награду через обычный AddReward.
/// Для сети 76-128-128-1 это доли микросекунды, на обучение не влияет.
///
/// ЧТО ИМЕННО ОН ВИДИТ (вектор состояния, 76 значений):
///   12 суставов * 3 угла смещения от позы покоя   = 36
///   12 суставов * 3 угловые скорости              = 36
///   высота таза                                   =  1
///   скорость таза (x,y,z)                         =  3
///                                          ВСЕГО = 76
/// Угловые скорости здесь принципиальны: именно они отличают шаг от
/// вибрации. Поза при вибрации почти не меняется, а скорости скачут.
///
/// ОБУЧЕНИЕ: логистическая потеря, обычный SGD с моментом, входы
/// нормируются скользящим средним/дисперсией. Без нормировки сеть
/// расходится за несколько тысяч шагов, потому что углы (~1) и скорости
/// (~10 рад/с) в разных масштабах.
/// </summary>
public class AmpDiscriminator
{
    public const int InSize = 76;
    const int H1 = 128, H2 = 128;

    // веса
    readonly float[,] _w1 = new float[H1, InSize];
    readonly float[] _b1 = new float[H1];
    readonly float[,] _w2 = new float[H2, H1];
    readonly float[] _b2 = new float[H2];
    readonly float[] _w3 = new float[H2];
    float _b3;

    // градиенты с моментом
    readonly float[,] _mW1 = new float[H1, InSize];
    readonly float[] _mB1 = new float[H1];
    readonly float[,] _mW2 = new float[H2, H1];
    readonly float[] _mB2 = new float[H2];
    readonly float[] _mW3 = new float[H2];
    float _mB3;

    // нормировка входов
    readonly float[] _mean = new float[InSize];
    readonly float[] _var = new float[InSize];
    int _normCount;

    public float learningRate = 3e-5f;
    public float momentum = 0.9f;
    public float l2 = 1e-5f;

    /// <summary>
    /// СГЛАЖИВАНИЕ МЕТОК (label smoothing).
    ///
    /// ЗАМЕР (запуски AMP #1 и #2): дискриминатор насыщался за считанные
    /// тысячи обновлений — D(реальное) уходило в 1, D(Roxy) в 0, и награда
    /// стиля становилась КОНСТАНТОЙ (в логе style=0.750 во всех 350
    /// эпизодах). Причина: распределения разделимы почти линейно, и
    /// логистическая потеря уводит веса в бесконечность.
    /// Метки 0.9/0.1 ограничивают уверенность и оставляют градиент живым.
    /// </summary>
    public float labelSmooth = 0.1f;

    public int UpdateCount { get; private set; }
    public float LastLoss { get; private set; }

    // буферы активаций
    readonly float[] _x = new float[InSize];
    readonly float[] _h1 = new float[H1];
    readonly float[] _h2 = new float[H2];

    public AmpDiscriminator()
    {
        var rng = new System.Random(12345);
        float s1 = Mathf.Sqrt(2f / InSize);
        float s2 = Mathf.Sqrt(2f / H1);
        float s3 = Mathf.Sqrt(2f / H2);
        for (int i = 0; i < H1; i++)
        {
            for (int j = 0; j < InSize; j++) _w1[i, j] = Gauss(rng) * s1;
            _b1[i] = 0f;
        }
        for (int i = 0; i < H2; i++)
        {
            for (int j = 0; j < H1; j++) _w2[i, j] = Gauss(rng) * s2;
            _b2[i] = 0f;
        }
        for (int i = 0; i < H2; i++) _w3[i] = Gauss(rng) * s3;
        _b3 = 0f;
    }

    static float Gauss(System.Random r)
    {
        double u1 = 1.0 - r.NextDouble();
        double u2 = r.NextDouble();
        return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) *
                       System.Math.Cos(2.0 * System.Math.PI * u2));
    }

    /// <summary>Прямой проход: вероятность «это Клон».</summary>
    public float Forward(float[] state)
    {
        Normalize(state);
        for (int i = 0; i < H1; i++)
        {
            float s = _b1[i];
            for (int j = 0; j < InSize; j++) s += _w1[i, j] * _x[j];
            _h1[i] = s > 0f ? s : 0f;
        }
        for (int i = 0; i < H2; i++)
        {
            float s = _b2[i];
            for (int j = 0; j < H1; j++) s += _w2[i, j] * _h1[j];
            _h2[i] = s > 0f ? s : 0f;
        }
        float o = _b3;
        for (int i = 0; i < H2; i++) o += _w3[i] * _h2[i];
        return Sigmoid(o);
    }

    static float Sigmoid(float z)
    {
        if (z > 30f) return 1f;
        if (z < -30f) return 0f;
        return 1f / (1f + Mathf.Exp(-z));
    }

    void Normalize(float[] state)
    {
        for (int i = 0; i < InSize; i++) _x[i] = state[i];

        // НОРМИРОВКА ВСЕГДА, с самого первого образца.
        // ЗАМЕР (первый запуск AMP): пока _normCount < 200 входы шли «как есть»,
        // а угловые скорости там порядка 10 рад/с. Сеть от такого масштаба
        // насыщалась в 0 или 1 на первой же тысяче обновлений, и награда
        // стиля становилась константой (в логе style=1.00 во всех эпизодах).
        // Пол по дисперсии не даёт делить на ~0 на старте.
        for (int i = 0; i < InSize; i++)
        {
            float sd = Mathf.Sqrt(Mathf.Max(0.01f, _var[i]));
            _x[i] = (_x[i] - _mean[i]) / sd;
        }
    }

    /// <summary>Обновить статистику входов (вызывать на каждом образце).</summary>
    public void ObserveInput(float[] state)
    {
        _normCount++;
        float a = 1f / Mathf.Min(_normCount, 2000);
        for (int i = 0; i < InSize; i++)
        {
            float d = state[i] - _mean[i];
            _mean[i] += a * d;
            _var[i] += a * (d * d - _var[i]);
        }
    }

    /// <summary>Один шаг обучения на одном образце.</summary>
    public void Train(float[] state, float label)
    {
        ObserveInput(state);

        // сглаженная метка: не даём сети стать абсолютно уверенной
        float soft = Mathf.Lerp(labelSmooth * 0.5f, 1f - labelSmooth * 0.5f, label);

        float p = Forward(state);
        float err = p - soft;                       // dL/dlogit
        LastLoss = -(soft * Mathf.Log(p + 1e-6f) + (1f - soft) * Mathf.Log(1f - p + 1e-6f));

        // градиенты выходного слоя
        for (int i = 0; i < H2; i++) _mW3[i] = momentum * _mW3[i] - learningRate * (err * _h2[i]);
        _mB3 = momentum * _mB3 - learningRate * err;

        // обратный проход по H2
        float[] dh2 = new float[H2];
        for (int i = 0; i < H2; i++)
            dh2[i] = _h2[i] > 0f ? err * _w3[i] : 0f;

        for (int i = 0; i < H2; i++)
        {
            for (int j = 0; j < H1; j++)
                _mW2[i, j] = momentum * _mW2[i, j] - learningRate * (dh2[i] * _h1[j]);
            _mB2[i] = momentum * _mB2[i] - learningRate * dh2[i];
        }

        // обратный проход по H1
        float[] dh1 = new float[H1];
        for (int j = 0; j < H1; j++)
        {
            if (_h1[j] <= 0f) continue;
            float s = 0f;
            for (int i = 0; i < H2; i++) s += dh2[i] * _w2[i, j];
            dh1[j] = s;
        }

        for (int i = 0; i < H1; i++)
        {
            for (int j = 0; j < InSize; j++)
                _mW1[i, j] = momentum * _mW1[i, j] - learningRate * (dh1[i] * _x[j]);
            _mB1[i] = momentum * _mB1[i] - learningRate * dh1[i];
        }

        // применить
        for (int i = 0; i < H2; i++)
        {
            _w3[i] += _mW3[i] - l2 * _w3[i];
            for (int j = 0; j < H1; j++) _w2[i, j] += _mW2[i, j] - l2 * _w2[i, j];
        }
        _b3 += _mB3;
        for (int i = 0; i < H2; i++) _b2[i] += _mB2[i];

        for (int i = 0; i < H1; i++)
        {
            for (int j = 0; j < InSize; j++) _w1[i, j] += _mW1[i, j] - l2 * _w1[i, j];
            _b1[i] += _mB1[i];
        }

        UpdateCount++;
    }
}
