using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ТЁПЛЫЙ СТАРТ: перенести мозг со старой размерности на новую.
///
/// Замер: обучение с нуля на 44 входах падало (ЦМ 50 см, фитнес 0.12) —
/// сеть сначала училась стоять, и до переноса веса дело не доходило.
///
/// Решение: взять обученный мозг на 43 входах и РАСШИРИТЬ его до 44.
/// Первые 43 входа сохраняют порядок (командный сенсор добавлен В КОНЕЦ),
/// поэтому веса копируются один в один, а новый вход получает 0 —
/// то есть сеть сразу стоит, а командный вход вначале ни на что не влияет
/// и постепенно обучится.
/// </summary>
public static class RoxyBrainWarmStart
{
    const string SrcPath = "C:/SAIRON/Roxy/Brain/roxy_balance_balls.json";
    const string DstPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    const string OutLog = "C:/SAIRON/Roxy/Docs/warmstart.log";

    [MenuItem("Roxy/Тёплый старт мозга 43 -> 44")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        Line($"# ТЁПЛЫЙ СТАРТ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var old = RoxyBrain.Load(SrcPath);
        if (old == null) { Line($"НЕ найден {SrcPath}"); File.WriteAllText(OutLog, R.ToString()); EditorApplication.Exit(1); return; }

        Line($"старый: {old.nIn} -> {old.nHidden} -> {old.nOut}, весов {old.WeightCount}");

        // Размерность берём из живого спинного мозга — единственный источник правды
        // Архитектура: 13 общих + 8 суставов * 2 + 17 осязания = 46
        int newIn = 25 + 8 * 2 + 17;
        Line($"новая размерность: {newIn}");

        // выходов 24 (3 на сустав): угол + бок + сила
        var neu = new RoxyBrain(newIn, old.nHidden, 24);

        // Копируем первые min(old.nIn, newIn) входов: старые входы на своих
        // местах, новые (XCoM и команда) получают 0 — сеть сразу стоит,
        // а новые входы постепенно обучатся.
        int copyN = Mathf.Min(old.nIn, newIn);
        for (int h = 0; h < neu.nHidden; h++)
        {
            int oldOff = h * old.nIn;
            int newOff = h * neu.nIn;
            for (int i = 0; i < copyN; i++) neu.w1[newOff + i] = old.w1[oldOff + i];
            for (int i = copyN; i < newIn; i++) neu.w1[newOff + i] = 0f;
            neu.b1[h] = old.b1[h];
        }

        // ВЫХОДНОЙ СЛОЙ: копируем по индексам w2[выход * nHidden + скрытый].
        // Если выходов стало больше — старые на своих местах, новые нули.
        int copyOut = Mathf.Min(old.nOut, neu.nOut);
        for (int o = 0; o < copyOut; o++)
        {
            int oldOff = o * old.nHidden;
            int newOff = o * neu.nHidden;
            for (int h = 0; h < neu.nHidden; h++) neu.w2[newOff + h] = old.w2[oldOff + h];
        }
        for (int o = copyOut; o < neu.nOut; o++)
        {
            int newOff = o * neu.nHidden;
            for (int h = 0; h < neu.nHidden; h++) neu.w2[newOff + h] = 0f;
        }
        for (int i = 0; i < Mathf.Min(old.b2.Length, neu.b2.Length); i++) neu.b2[i] = old.b2[i];
        for (int i = old.b2.Length; i < neu.b2.Length; i++) neu.b2[i] = 0f;

        neu.Save(DstPath);

        Line($"новый: {neu.nIn} -> {neu.nHidden} -> {neu.nOut}, весов {neu.WeightCount}");
        Line($"сохранён: {DstPath}");

        // проверка: выходы не должны быть нулевыми
        var probe = new float[neu.nIn];
        for (int i = 0; i < probe.Length; i++) probe[i] = 0.5f;
        var outp = neu.Forward(probe);
        float mn = 999f, mx = -999f;
        foreach (var v in outp) { mn = Mathf.Min(mn, v); mx = Mathf.Max(mx, v); }
        Line($"проверка: выходы от {mn:F3} до {mx:F3} (не нули: {(mx - mn > 0.001f ? "да" : "НЕТ")})");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}