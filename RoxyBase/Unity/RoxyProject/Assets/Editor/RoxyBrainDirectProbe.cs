using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ ВЫХОДЫ НУЛЕВЫЕ — прямая проверка мозга.
/// </summary>
public static class RoxyBrainDirectProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/brain_direct.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";

    [MenuItem("Roxy/Мозг напрямую")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        Line($"# МОЗГ НАПРЯМУЮ  {DateTime.Now:HH:mm:ss}");

        var b = RoxyBrain.Load(BrainPath);
        Line($"загружен: {(b != null ? "да" : "НЕТ")}");
        if (b == null) { File.WriteAllText(OutLog, R.ToString()); EditorApplication.Exit(0); return; }

        Line($"размерность: {b.nIn} -> {b.nHidden} -> {b.nOut}");
        Line($"весов: {b.WeightCount}");

        // подать единичный вход
        var input = new float[b.nIn];
        for (int i = 0; i < input.Length; i++) input[i] = 0.5f;
        var output = b.Forward(input);

        Line("");
        Line("=== ВЫХОД НА ВХОД 0.5 ПО ВСЕМ === ");
        float mn = 999f, mx = -999f;
        for (int i = 0; i < output.Length; i++)
        {
            Line($"  [{i,2}] = {output[i]:F4}");
            mn = Mathf.Min(mn, output[i]);
            mx = Mathf.Max(mx, output[i]);
        }
        Line($"  диапазон: {mn:F4} .. {mx:F4}");

        // подать нулевой вход
        var input0 = new float[b.nIn];
        var out0 = b.Forward(input0);
        Line("");
        Line("=== ВЫХОД НА НУЛЕВОЙ ВХОД ===");
        float mn0 = 999f, mx0 = -999f;
        for (int i = 0; i < out0.Length; i++)
        {
            mn0 = Mathf.Min(mn0, out0[i]);
            mx0 = Mathf.Max(mx0, out0[i]);
        }
        Line($"  диапазон: {mn0:F4} .. {mx0:F4}");
        Line($"  первые: {out0[0]:F4}, {out0[1]:F4}, {out0[8]:F4}, {out0[9]:F4}");

        // проверить веса вручную
        var w1 = b.GetWeights();
        Line("");
        Line($"=== ВЕСА (первые 10 из {w1.Length}) ===");
        for (int i = 0; i < 10; i++) Line($"  w[{i}] = {w1[i]:F6}");

        float sumAbs = 0f; int zeros = 0;
        foreach (var w in w1) { sumAbs += Mathf.Abs(w); if (Mathf.Abs(w) < 1e-9f) zeros++; }
        Line($"  сумма модулей: {sumAbs:F3}");
        Line($"  нулевых весов: {zeros} из {w1.Length} ({100f * zeros / w1.Length:F0}%)");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}