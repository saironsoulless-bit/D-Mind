using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА ОПТИМИЗАТОРА: В, Б, А — строго по порядку.
///
/// СИМПТОМ: 8 прогонов обучения не изменили ни одного веса.
///   все roxy_*.json с 18:14 имеют хеш 292EA45B9D60
///   [SAVE] показал w0=-0.265228 — ровно как в загруженном мозге
///   но рекорд в логе рос 1.101 -> 1.123
///
/// ПРОВЕРКА В: применяются ли веса в EvaluateOnce?
///   два разных мозга -> фитнес должен различаться
/// ПРОВЕРКА Б: детерминирован ли фитнес?
///   один мозг дважды -> разница должна быть 0
/// ПРОВЕРКА А: не велика ли сигма?
///   сигма / средний|вес| > 0.1 -> мутация ломает сеть
/// </summary>
public static class RoxyOptimizerDiagnostics
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/optimizer_diag.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const string BrainDir = "C:/SAIRON/Roxy/Brain/";

    [MenuItem("Roxy/Диагностика оптимизатора")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА ОПТИМИЗАТОРА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // ---------- ПРОВЕРКА В ----------
        Line("================ ПРОВЕРКА В: применяются ли веса ================");
        Line("");

        var fix3 = RoxyBrain.Load(BrainDir + "roxy_fix3.json");
        var zigzag = RoxyBrain.Load(BrainDir + "roxy_zigzag.json");

        if (fix3 == null || zigzag == null)
        {
            Line("  ОШИБКА: не удалось загрузить мозги");
            Line($"    fix3={fix3 != null}  zigzag={zigzag != null}");
            Finish(); return;
        }

        var wFix3 = fix3.GetWeights();
        var wZig = zigzag.GetWeights();

        // сверить сами мозги: они должны РАЗЛИЧАТЬСЯ
        float dWeights = 0f;
        for (int i = 0; i < Mathf.Min(wFix3.Length, wZig.Length); i++)
            dWeights = Mathf.Max(dWeights, Mathf.Abs(wFix3[i] - wZig[i]));
        Line($"  мозги различаются по весам: макс |Δw| = {dWeights:F6}");
        Line($"    fix3   w[0]={wFix3[0]:F6}  w[100]={wFix3[100]:F6}");
        Line($"    zigzag w[0]={wZig[0]:F6}  w[100]={wZig[100]:F6}");
        Line("");

        float fitFix3 = RoxyTrainer.EvaluateOnce(wFix3);
        Line($"  фитнес fix3   = {fitFix3:F6}");
        float fitZig = RoxyTrainer.EvaluateOnce(wZig);
        Line($"  фитнес zigzag = {fitZig:F6}");
        Line($"  РАЗНИЦА       = {Mathf.Abs(fitFix3 - fitZig):F6}");
        Line($"  веса применяются: {(Mathf.Abs(fitFix3 - fitZig) > 0.001f ? "ДА" : "НЕТ")}");
        Line("");

        // ---------- ПРОВЕРКА Б ----------
        Line("================ ПРОВЕРКА Б: детерминизм ================");
        Line("");

        float r1 = RoxyTrainer.EvaluateOnce(wFix3);
        Line($"  run1 = {r1:F6}");
        float r2 = RoxyTrainer.EvaluateOnce(wFix3);
        Line($"  run2 = {r2:F6}");
        float r3 = RoxyTrainer.EvaluateOnce(wFix3);
        Line($"  run3 = {r3:F6}");
        float dRun = Mathf.Max(Mathf.Abs(r1 - r2), Mathf.Max(Mathf.Abs(r2 - r3), Mathf.Abs(r1 - r3)));
        Line($"  РАЗНИЦА = {dRun:F6}");
        Line($"  детерминизм: {(dRun < 0.01f ? "ОК" : "ШУМ")}");
        Line("");

        // ---------- ПРОВЕРКА А ----------
        Line("================ ПРОВЕРКА А: сигма ================");
        Line("");

        double sumAbs = 0;
        float maxAbs = 0f;
        for (int i = 0; i < wFix3.Length; i++)
        {
            float a = Mathf.Abs(wFix3[i]);
            sumAbs += a;
            maxAbs = Mathf.Max(maxAbs, a);
        }
        float meanAbs = (float)(sumAbs / wFix3.Length);

        Line($"  весов в мозге:        {wFix3.Length}");
        Line($"  средний |вес|:        {meanAbs:F4}");
        Line($"  максимальный |вес|:   {maxAbs:F4}");
        Line($"  сигма на старте:      0.1280  (из кода: sigma = 0.128f)");
        Line($"  ОТНОШЕНИЕ сигма/вес:  {0.128f / Mathf.Max(1e-6f, meanAbs):F4}   (порог 0.1)");
        Line($"  сигма: {(0.128f / Mathf.Max(1e-6f, meanAbs) > 0.1f ? "СЛИШКОМ БОЛЬШАЯ" : "ОК")}");
        Line("");
        Line($"  расчёт: сколько весов мутирует за поколение");
        Line($"    25% весов = {wFix3.Length * 0.25f:F0} штук");
        Line($"    каждый ±{0.128f:F3} -> суммарное возмущение ~{(float)Math.Sqrt(wFix3.Length * 0.25) * 0.128f / 2f:F3}");
        Line("");

        Line("=== ИТОГ ===");
        if (Mathf.Abs(fitFix3 - fitZig) <= 0.001f)
            Line("  ПРИЧИНА В ПРОВЕРКЕ В: веса НЕ применяются.");
        else if (dRun >= 0.01f)
            Line("  ПРИЧИНА В ПРОВЕРКЕ Б: фитнес шумный, отбор по шуму.");
        else if (0.128f / Mathf.Max(1e-6f, meanAbs) > 0.1f)
            Line("  ПРИЧИНА В ПРОВЕРКЕ А: сигма слишком большая.");
        else
            Line("  ВСЕ ТРИ ПРОВЕРКИ ЧИСТЫЕ — причина в другом (см. лог выше).");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}