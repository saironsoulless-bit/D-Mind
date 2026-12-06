using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// НЕЙРОСЕТЬ УПРАВЛЕНИЯ МЫШЦАМИ.
///
/// Задача (ТЗ): сознание НЕ думает, какие мышцы и на сколько напрягать.
/// Сознание просто «стоит». Всё остальное — спинной мозг.
///
/// Здесь «спинной мозг» — это нейросеть. Она получает состояние тела
/// (сенсоры) и выдаёт целевые углы суставов (моторные команды).
/// Никаких ПД-регуляторов, никаких правил «если наклон, то команда».
/// Только нейросеть.
///
/// АРХИТЕКТУРА:
///   вход  (сенсоры)  → скрытый слой (tanh) → выход (моторные команды)
///
/// СЕНСОРЫ (что «чувствует» спинной мозг):
///   • положение ЦМ относительно опоры (X, Z)         — 2
///   • скорость ЦМ (X, Z)                             — 2
///   • наклон корпуса вперёд/вбок                     — 2
///   • скорость наклона                               — 2
///   • высота таза над опорой                         — 1
///   • вертикальная скорость таза                     — 1
///   • угол каждого управляемого сустава              — N
///   • скорость каждого сустава                       — N
///
/// МОТОРНЫЕ КОМАНДЫ (что «посылает» спинной мозг):
///   • целевой угол каждого управляемого сустава      — N
///
/// Обучение: эволюционное (CMA-ES-подобное), потому что физика
/// недифференцируема. Фитнес = сколько секунд продержалась стойка
/// с минимальной ошибкой ЦМ.
/// </summary>
[Serializable]
public class RoxyBrain
{
    // ---------- размерности ----------
    public int nIn;       // сенсоров
    public int nHidden;   // нейронов скрытого слоя
    public int nOut;      // моторных команд

    // ---------- веса ----------
    public float[] w1;    // [nHidden * nIn]
    public float[] b1;    // [nHidden]
    public float[] w2;    // [nOut * nHidden]
    public float[] b2;    // [nOut]

    // ---------- состояние ----------
    [NonSerialized] public float[] lastInput;
    [NonSerialized] public float[] lastHidden;
    [NonSerialized] public float[] lastOutput;

    public RoxyBrain() { }

    public RoxyBrain(int nIn, int nHidden, int nOut)
    {
        this.nIn = nIn;
        this.nHidden = nHidden;
        this.nOut = nOut;
        Allocate();
    }

    public void Allocate()
    {
        w1 = new float[nHidden * nIn];
        b1 = new float[nHidden];
        w2 = new float[nOut * nHidden];
        b2 = new float[nOut];
        lastInput = new float[nIn];
        lastHidden = new float[nHidden];
        lastOutput = new float[nOut];
    }

    public int WeightCount =>
        (w1?.Length ?? 0) + (b1?.Length ?? 0) + (w2?.Length ?? 0) + (b2?.Length ?? 0);

    /// <summary>Собрать все веса в один массив (для эволюции).</summary>
    public float[] GetWeights()
    {
        var all = new float[WeightCount];
        int k = 0;
        foreach (var v in w1) all[k++] = v;
        foreach (var v in b1) all[k++] = v;
        foreach (var v in w2) all[k++] = v;
        foreach (var v in b2) all[k++] = v;
        return all;
    }

    /// <summary>Разложить массив обратно в веса.</summary>
    public void SetWeights(float[] all)
    {
        if (all == null) return;
        if (w1 == null) Allocate();
        int k = 0;
        for (int i = 0; i < w1.Length && k < all.Length; i++) w1[i] = all[k++];
        for (int i = 0; i < b1.Length && k < all.Length; i++) b1[i] = all[k++];
        for (int i = 0; i < w2.Length && k < all.Length; i++) w2[i] = all[k++];
        for (int i = 0; i < b2.Length && k < all.Length; i++) b2[i] = all[k++];
    }

    /// <summary>Случайная инициализация (Xavier).</summary>
    public void Randomize(System.Random rng, float scale = 1f)
    {
        if (w1 == null) Allocate();
        float s1 = Mathf.Sqrt(2f / Mathf.Max(1, nIn)) * scale;
        float s2 = Mathf.Sqrt(2f / Mathf.Max(1, nHidden)) * scale;
        for (int i = 0; i < w1.Length; i++) w1[i] = Gauss(rng) * s1;
        for (int i = 0; i < b1.Length; i++) b1[i] = 0f;
        for (int i = 0; i < w2.Length; i++) w2[i] = Gauss(rng) * s2;
        for (int i = 0; i < b2.Length; i++) b2[i] = 0f;

        // СМЕЩЕНИЕ ВЫХОДОВ СИЛЫ В СТАБИЛЬНУЮ ЗОНУ.
        //
        // ЗАМЕР (trainer_determinism): при активации 0.5 система в точке
        // бифуркации — разброс 87.5% (10% против 99% на одном и том же мозге).
        // При 0.3–0.4 и 0.6–1.0 стойка стабильна, разброс <1%.
        //
        // Без смещения tanh-выходы стартуют около 0 → активация ровно 0.5,
        // то есть обучение начинается В ХАОСЕ и не может сойтись.
        //
        // Смещение 0.9 даёт tanh(0.9)=0.72 → активация 0.86 — стабильная зона.
        int forceOffset = nOut / 2;
        for (int i = forceOffset; i < b2.Length; i++) b2[i] = 0.9f;
    }

    static float Gauss(System.Random rng)
    {
        double u1 = 1.0 - rng.NextDouble();
        double u2 = rng.NextDouble();
        return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
    }

    /// <summary>
    /// Прямой проход. Возвращает моторные команды в диапазоне [-1, 1]
    /// (масштабируются в градусы вызывающим кодом).
    /// </summary>
    public float[] Forward(float[] input)
    {
        if (w1 == null) Allocate();
        if (input == null || input.Length != nIn) return lastOutput ?? new float[nOut];

        Array.Copy(input, lastInput, nIn);

        // скрытый слой: tanh
        for (int h = 0; h < nHidden; h++)
        {
            float sum = b1[h];
            int off = h * nIn;
            for (int i = 0; i < nIn; i++) sum += w1[off + i] * input[i];
            lastHidden[h] = (float)Math.Tanh(sum);
        }

        // выход: tanh (симметричные команды)
        for (int o = 0; o < nOut; o++)
        {
            float sum = b2[o];
            int off = o * nHidden;
            for (int h = 0; h < nHidden; h++) sum += w2[off + h] * lastHidden[h];
            lastOutput[o] = (float)Math.Tanh(sum);
        }
        return lastOutput;
    }

    // ---------- сохранение ----------

    public void Save(string path)
    {
        var json = JsonUtility.ToJson(this, true);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, json);
    }

    public static RoxyBrain Load(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var b = JsonUtility.FromJson<RoxyBrain>(File.ReadAllText(path));
            if (b == null) return null;

            // НЕ ВЫЗЫВАТЬ Allocate() ЗДЕСЬ!
            //
            // КРИТИЧНЫЙ БАГ (замер brain_direct): в файле мозга были веса
            // (сумма модулей 47.8), но после загрузки все 1936 весов
            // оказывались РОВНО НУЛЯМИ. Причина: JsonUtility уже создал
            // массивы из JSON, а Allocate() заново выделял их пустыми и
            // перезаписывал загруженные данные.
            //
            // Allocate() нужен только если JSON пришёл без массивов.
            if (b.w1 == null || b.w1.Length == 0) b.Allocate();

            // вспомогательные буферы (их нет в JSON — они рабочие)
            b.lastInput = new float[b.nIn];
            b.lastHidden = new float[b.nHidden];
            b.lastOutput = new float[b.nOut];
            return b;
        }
        catch { return null; }
    }
}