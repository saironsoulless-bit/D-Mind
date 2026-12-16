using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ГДЕ ОСТАТОЧНЫЙ НЕДЕТЕРМИНИЗМ.
///
/// ЗАМЕР: после фикса UnityEngine.Random.InitState(424242) в двух местах
/// один и тот же мозг всё ещё даёт 1.1053 / 1.1129 / 1.0981 (разброс 0.0173).
///
/// Значит шум НЕ из UnityEngine.Random. Кандидаты:
///   • порядок объектов в сцене / Find()
///   • накопленные скорости тел между прогонами
///   • декор (волосы, уши, хвост) с параметрами jiggle
///   • физический решатель (SolverIterations / warm start)
///   • _restLocalRot / статическое состояние, текущее между вызовами
///
/// Здесь: изолируем сценарий — один мозг, три прогона БЕЗ шаров
/// и БЕЗ толчков, чтобы понять, откуда шум.
/// </summary>
public static class RoxyNoiseIsolation
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/noise_isolation.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Изоляция шума")]
    public static void Run()
    {
        R.Clear();
        Line($"# ИЗОЛЯЦИЯ ШУМА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var b = RoxyBrain.Load("C:/SAIRON/Roxy/Brain/roxy_fix3.json");
        if (b == null) { Line("мозг не загружен"); Finish(); return; }
        var w = b.GetWeights();
        Line($"мозг fix3, весов {w.Length}");
        Line("");

        // три прогона с ФИКСИРОВАННЫМ seed перед каждым
        Line("=== 3 прогона с InitState(424242) ПЕРЕД каждым ===");
        for (int i = 0; i < 3; i++)
        {
            UnityEngine.Random.InitState(424242);
            float f = RoxyTrainer.EvaluateOnce(w);
            Line($"  run{i + 1} = {f:F6}");
        }
        Line("");

        // три прогона с РАЗНЫМ seed — чтобы увидеть вклад Random
        Line("=== 3 прогона с РАЗНЫМ seed ===");
        for (int i = 0; i < 3; i++)
        {
            UnityEngine.Random.InitState(1000 + i * 777);
            float f = RoxyTrainer.EvaluateOnce(w);
            Line($"  seed {1000 + i * 777}: {f:F6}");
        }
        Line("");

        Line("=== ЧТО ЭТО ЗНАЧИТ ===");
        Line("  Если с одинаковым seed разброс остался -> шум НЕ в Random,");
        Line("  а в физике/состоянии сцены.");
        Line("  Если с разным seed разброс больше -> шум в Random.");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}