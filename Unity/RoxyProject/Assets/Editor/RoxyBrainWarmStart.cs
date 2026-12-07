using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ТЁПЛЫЙ СТАРТ С УЧЁТОМ СДВИГА СЕНСОРОВ.
///
/// ПРОБЛЕМА: при добавлении суставов (8 -> 10) в середине списка сенсоров
/// появляются новые позиции, и ВСЁ, что идёт после цикла суставов,
/// сдвигается. Наивное копирование по индексам кладёт веса не к тем входам.
/// ЗАМЕР: после такого копирования стойка упала до 13-14% — она падала
/// за 1 секунду, потому что веса осязания оказались на входах мяча.
///
/// РЕШЕНИЕ: копируем ПО СМЫСЛОВЫМ БЛОКАМ, зная структуру обоих форматов.
///
/// СТАРАЯ (58 сенсоров, 8 суставов):
///   0..9    общие (10)
///   10..25  суставы (8*2=16)
///   26..42  осязание (17)
///   43..44  XCoM (2)
///   45..46  осанка (2)
///   47..53  мяч (7)
///   54      команда приседа
///   55      команда переноса
///   56..57  фаза походки (2)
///
/// НОВАЯ (62 сенсора, 10 суставов):
///   0..9    общие (10)
///   10..29  суставы (10*2=20)   <- новые Left Arm, Right Arm на 26..29
///   30..46  осязание (17)
///   47..48  XCoM (2)
///   49..50  осанка (2)
///   51..57  мяч (7)
///   58      команда приседа
///   59      команда переноса
///   60..61  фаза походки (2)
///
/// Новые входы (руки) получают вес 0 — сеть начнёт ими управлять обучением,
/// а всё остальное сохраняет прежний смысл. Стойка не теряется.
/// </summary>
public static class RoxyBrainWarmStart
{
    const string SrcPath = "C:/SAIRON/Roxy/Brain/roxy_62_30_src.json";
    const string DstPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    const string OutLog = "C:/SAIRON/Roxy/Docs/warmstart.log";

    // структура блоков: (смещение в старом, длина, смещение в новом)
    static readonly (int oldOff, int len, int newOff, string name)[] Blocks = {
        (0,  10, 0,  "общие"),
        (10, 16, 10, "суставы ног (8*2)"),
        (26, 17, 30, "осязание"),
        (43, 2,  47, "XCoM"),
        (45, 2,  49, "осанка"),
        (47, 7,  51, "мяч"),
        (54, 1,  58, "команда приседа"),
        (55, 1,  59, "команда переноса"),
        (56, 2,  60, "фаза походки"),
    };

    [MenuItem("Roxy/Тёплый старт с учётом сдвига")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        Line($"# ТЁПЛЫЙ СТАРТ СО СДВИГОМ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var old = RoxyBrain.Load(SrcPath);
        if (old == null) { Line($"НЕ найден {SrcPath}"); Finish(R); return; }

        Line($"старый: {old.nIn} -> {old.nHidden} -> {old.nOut}, весов {old.WeightCount}");

        int newIn = 62, newOut = 30;
        var neu = new RoxyBrain(newIn, old.nHidden, newOut);

        // входной слой: копируем блоками
        Line("");
        Line("=== КОПИРОВАНИЕ ВХОДОВ ===");
        for (int h = 0; h < neu.nHidden; h++)
        {
            int oldBase = h * old.nIn;
            int newBase = h * neu.nIn;

            // сначала всё в ноль
            for (int i = 0; i < newIn; i++) neu.w1[newBase + i] = 0f;

            foreach (var b in Blocks)
            {
                for (int i = 0; i < b.len; i++)
                {
                    int oi = b.oldOff + i;
                    int ni = b.newOff + i;
                    if (oi < old.nIn && ni < newIn)
                        neu.w1[newBase + ni] = old.w1[oldBase + oi];
                }
            }
            neu.b1[h] = old.b1[h];
        }
        foreach (var b in Blocks)
            Line($"  {b.name,-22} старый [{b.oldOff}..{b.oldOff + b.len - 1}] -> новый [{b.newOff}..{b.newOff + b.len - 1}]");
        Line($"  {"НОВОЕ: руки",-22} новый [26..29] -> вес 0 (обучится)");

        // выходной слой: 24 -> 30, копируем по тем же правилам
        // старый: [0..7] угол, [8..15] бок, [16..23] сила (8 суставов)
        // новый:  [0..9] угол, [10..19] бок, [20..29] сила (10 суставов)
        Line("");
        Line("=== КОПИРОВАНИЕ ВЫХОДОВ ===");
        for (int o = 0; o < newOut; o++)
        {
            int newOff = o * neu.nHidden;
            for (int h = 0; h < neu.nHidden; h++) neu.w2[newOff + h] = 0f;
        }

        int oldN = old.nOut / 3;   // было 8 суставов
        for (int j = 0; j < oldN; j++)
        {
            // угол вперёд: old j -> new j
            CopyOut(neu, old, j, j);
            // бок: old oldN+j -> new 10+j
            CopyOut(neu, old, oldN + j, 10 + j);
            // сила: old 2*oldN+j -> new 20+j
            CopyOut(neu, old, 2 * oldN + j, 20 + j);
        }
        for (int i = 0; i < 10; i++) neu.b2[i] = i < oldN ? old.b2[i] : 0f;
        for (int i = 0; i < 10; i++) neu.b2[10 + i] = i < oldN ? old.b2[oldN + i] : 0f;
        for (int i = 0; i < 10; i++) neu.b2[20 + i] = i < oldN ? old.b2[2 * oldN + i] : 0f;

        Line($"  угол: old [0..{oldN - 1}] -> new [0..{oldN - 1}], руки [8..9] = 0");
        Line($"  бок:  old [{oldN}..{2 * oldN - 1}] -> new [10..{10 + oldN - 1}], руки [18..19] = 0");
        Line($"  сила: old [{2 * oldN}..{3 * oldN - 1}] -> new [20..{20 + oldN - 1}], руки [28..29] = 0");

        neu.Save(DstPath);

        Line("");
        Line($"новый: {neu.nIn} -> {neu.nHidden} -> {neu.nOut}, весов {neu.WeightCount}");
        Line($"сохранён: {DstPath}");

        // проверка: на нулевых новых входах выходы должны совпасть со старыми
        var probe = new float[newIn];
        for (int i = 0; i < 10; i++) probe[i] = 0.3f;   // общие
        for (int i = 10; i < 26; i++) probe[i] = 0.3f;  // старые суставы
        // новые входы (руки) = 0
        for (int i = 30; i < newIn; i++) probe[i] = 0.3f;

        var o2 = old.Forward(Shrink(probe, old.nIn));
        var p2 = neu.Forward(probe);

        float maxDiff = 0f;
        for (int j = 0; j < oldN; j++)
        {
            maxDiff = Mathf.Max(maxDiff, Mathf.Abs(p2[j] - o2[j]));
            maxDiff = Mathf.Max(maxDiff, Mathf.Abs(p2[10 + j] - o2[oldN + j]));
            maxDiff = Mathf.Max(maxDiff, Mathf.Abs(p2[20 + j] - o2[2 * oldN + j]));
        }

        Line("");
        Line($"проверка: расхождение со старым мозгом {maxDiff:F6}");
        Line(maxDiff < 1e-4f
            ? "СТОЙКА СОХРАНЕНА, руки добавляются обучением"
            : "ВНИМАНИЕ: расхождение — проверь блоки");

        Finish(R);
    }

    static void CopyOut(RoxyBrain neu, RoxyBrain old, int oldOut, int newOut)
    {
        int oldOff = oldOut * old.nHidden;
        int newOff = newOut * neu.nHidden;
        for (int h = 0; h < neu.nHidden; h++) neu.w2[newOff + h] = old.w2[oldOff + h];
    }

    /// <summary>Сжать новый пробный вход до старой размерности для сравнения.</summary>
    static float[] Shrink(float[] big, int oldN)
    {
        var small = new float[oldN];
        foreach (var b in Blocks)
            for (int i = 0; i < b.len && b.newOff + i < big.Length && b.oldOff + i < oldN; i++)
                small[b.oldOff + i] = big[b.newOff + i];
        return small;
    }

    static void Finish(StringBuilder R)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}