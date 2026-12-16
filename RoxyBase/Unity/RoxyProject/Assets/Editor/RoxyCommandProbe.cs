using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ВЛИЯЕТ ЛИ КОМАНДНЫЙ ВХОД НА ВЫХОДЫ СЕТИ.
///
/// Спорный момент: три попытки обучения переносу веса дали отклик 0.00.
/// Я предположил, что виновата ось привода. Но замер abduction показал,
/// что текущая ось Y двигает таз вбок на 4.62 см — этого достаточно для
/// переноса веса (стопы в 17 см друг от друга).
///
/// Значит вопрос в другом: СЕТЬ ВООБЩЕ СЛУШАЕТ командный вход?
/// Если веса на этот вход нулевые, то никакая награда не поможет —
/// эволюция просто не нашла мутацию, которая их оживит.
///
/// Меряем напрямую: подаём одинаковые сенсоры, меняя ТОЛЬКО команду
/// с -1 на +1, и смотрим разницу выходов. Ноль разницы = вход мёртв.
/// </summary>
public static class RoxyCommandProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/command_probe.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Жив ли командный вход")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЖИВ ЛИ КОМАНДНЫЙ ВХОД  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var b = RoxyBrain.Load(BrainPath);
        if (b == null) { Line("мозг не найден"); Finish(); return; }

        Line($"мозг: {b.nIn} -> {b.nHidden} -> {b.nOut}, весов {b.WeightCount}");
        Line("");

        // веса, приходящие на ПОСЛЕДНИЙ вход (команда) в каждом скрытом нейроне
        Line("=== веса командного входа (последний) ===");
        float sum = 0f, mx = 0f;
        for (int h = 0; h < b.nHidden; h++)
        {
            float w = b.w1[h * b.nIn + (b.nIn - 1)];
            sum += Mathf.Abs(w);
            mx = Mathf.Max(mx, Mathf.Abs(w));
        }
        Line($"  сумма |w|: {sum:F4}   максимум |w|: {mx:F4}");
        Line($"  вердикт: {(mx < 1e-4f ? "ВХОД МЁРТВ — веса ровно нулевые" : "веса есть")}");
        Line("");

        // прямое сравнение выходов при команде -1 и +1
        Line("=== разница выходов при команде -1 и +1 ===");
        var inp = new float[b.nIn];
        for (int i = 0; i < inp.Length; i++) inp[i] = 0.3f;   // типичное состояние

        int cmdIdx = b.nIn - 1;

        inp[cmdIdx] = -1f;
        var outMinus = (float[])b.Forward(inp).Clone();

        inp[cmdIdx] = 0f;
        var outZero = (float[])b.Forward(inp).Clone();

        inp[cmdIdx] = 1f;
        var outPlus = (float[])b.Forward(inp).Clone();

        float maxDiff = 0f, sumDiff = 0f;
        Line("  выход | команда -1 | команда 0 | команда +1 | размах");
        for (int i = 0; i < outPlus.Length; i++)
        {
            float range = Mathf.Abs(outPlus[i] - outMinus[i]);
            maxDiff = Mathf.Max(maxDiff, range);
            sumDiff += range;
            if (i < 8)
                Line($"  {i,5}  | {outMinus[i],10:F4} | {outZero[i],9:F4} | {outPlus[i],10:F4} | {range:F4}");
        }

        Line("");
        Line($"  суммарный размах: {sumDiff:F4}, максимальный: {maxDiff:F4}");
        Line("");
        if (maxDiff < 1e-3f)
            Line("ИТОГ: СЕТЬ НЕ СЛУШАЕТ КОМАНДУ. Вход мёртв, обучение переноса");
        else if (maxDiff < 0.05f)
            Line("ИТОГ: влияние ЕСТЬ, но слабое (меньше 0.05) — нужна мутация сильнее");
        else
            Line("ИТОГ: сеть СЛЫШИТ команду — значит дело не в весах, а в награде");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}