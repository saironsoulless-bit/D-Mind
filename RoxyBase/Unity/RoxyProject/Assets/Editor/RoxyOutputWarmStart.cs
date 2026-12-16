using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ТЁПЛЫЙ СТАРТ ВЫХОДОВ: 16 -> 24 (добавляем боковую ось).
///
/// ЗАМЕР (two_axis): боковое движение бедра смещает таз на 21 см против
/// 3 см вперёд. Спинной мозг управлял только одной осью, поэтому перенос
/// веса упирался в архитектуру. Обучение с нуля на 24 выходах стойку НЕ
/// нашло (падение за 0.8 с за 30 поколений).
///
/// Поэтому расширяем обученный мозг, а не учим заново:
///   старый выход 0..7   (угол вперёд) -> новый 0..7    копия
///   старый выход 8..15  (сила)        -> новый 16..23  копия
///   новый 8..15         (угол вбок)   -> веса 0, сеть стоит как раньше
///                                      и постепенно выучит боковые движения
///
/// Так стойка сохраняется сразу, а новый навык добавляется обучением.
/// </summary>
public static class RoxyOutputWarmStart
{
    const string SrcPath = "C:/SAIRON/Roxy/Brain/roxy_straight.json";
    const string DstPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    const string OutLog = "C:/SAIRON/Roxy/Docs/warmstart_out.log";

    [MenuItem("Roxy/Тёплый старт выходов 16 -> 24")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        Line($"# ТЁПЛЫЙ СТАРТ ВЫХОДОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var old = RoxyBrain.Load(SrcPath);
        if (old == null) { Line($"НЕ найден {SrcPath}"); Finish(R); return; }

        int n = old.nOut / 2;          // суставов
        if (old.nOut != n * 2) { Line($"нечётное число выходов {old.nOut}"); Finish(R); return; }

        Line($"старый: {old.nIn} -> {old.nHidden} -> {old.nOut} (2 на сустав), весов {old.WeightCount}");

        int newOut = n * 3;
        var neu = new RoxyBrain(old.nIn, old.nHidden, newOut);

        // входной слой и скрытый слой без изменений
        for (int i = 0; i < neu.w1.Length; i++) neu.w1[i] = old.w1[i];
        for (int i = 0; i < neu.b1.Length; i++) neu.b1[i] = old.b1[i];

        // ВЫХОДНОЙ СЛОЙ.
        //
        // ВАЖНО: в RoxyBrain.Forward выходной слой читается как
        //     w2[o * nHidden + h]
        // то есть индекс ВЫХОДА внешний, скрытого — внутренний.
        // Первая версия конвертера писала [h * nOut + o] — транспонировано,
        // и проверка дала расхождение 1.24 вместо нуля.
        for (int j = 0; j < n; j++)
        {
            // угол вперёд: old выход j -> new выход j
            int oldOff = j * old.nHidden;
            int newOff = j * neu.nHidden;
            for (int h = 0; h < neu.nHidden; h++) neu.w2[newOff + h] = old.w2[oldOff + h];

            // угол вбок: новый выход n+j, веса 0 — сеть пока не двигает вбок
            int sideOff = (n + j) * neu.nHidden;
            for (int h = 0; h < neu.nHidden; h++) neu.w2[sideOff + h] = 0f;

            // сила: old выход n+j -> new выход 2n+j
            int oldForceOff = (n + j) * old.nHidden;
            int newForceOff = (2 * n + j) * neu.nHidden;
            for (int h = 0; h < neu.nHidden; h++) neu.w2[newForceOff + h] = old.w2[oldForceOff + h];
        }

        for (int i = 0; i < n; i++) neu.b2[i] = old.b2[i];                       // вперёд
        for (int i = 0; i < n; i++) neu.b2[n + i] = 0f;                          // вбок
        for (int i = 0; i < n; i++) neu.b2[2 * n + i] = old.b2[n + i];           // сила

        neu.Save(DstPath);

        Line($"новый: {neu.nIn} -> {neu.nHidden} -> {neu.nOut} (3 на сустав), весов {neu.WeightCount}");
        Line($"сохранён: {DstPath}");

        // проверка: выходы должны быть такими же, как у старого на тех же входах
        var probe = new float[neu.nIn];
        for (int i = 0; i < probe.Length; i++) probe[i] = 0.3f;
        var o = old.Forward(probe);
        var p = neu.Forward(probe);

        float maxDiffFwd = 0f, maxDiffForce = 0f, maxSide = 0f;
        for (int i = 0; i < n; i++)
        {
            maxDiffFwd = Mathf.Max(maxDiffFwd, Mathf.Abs(p[i] - o[i]));
            maxDiffForce = Mathf.Max(maxDiffForce, Mathf.Abs(p[2 * n + i] - o[n + i]));
            maxSide = Mathf.Max(maxSide, Mathf.Abs(p[n + i]));
        }

        Line($"проверка: угол вперёд совпадает (расхождение {maxDiffFwd:F6})");
        Line($"проверка: сила совпадает (расхождение {maxDiffForce:F6})");
        Line($"проверка: боковой выход = {maxSide:F6} (должен быть 0)");
        Line(maxDiffFwd < 1e-4f && maxDiffForce < 1e-4f && maxSide < 1e-4f
            ? "СТОЙКА СОХРАНЕНА, бок добавляется обучением"
            : "ВНИМАНИЕ: расхождение, проверь индексы");

        Finish(R);
    }

    static void Finish(StringBuilder R)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}