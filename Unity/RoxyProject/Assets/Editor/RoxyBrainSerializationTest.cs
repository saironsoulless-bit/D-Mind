using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ТЕСТ СЕРИАЛИЗАЦИИ МОЗГА: меняются ли веса при SetWeights+Save?
///
/// ПРОБЛЕМА: все roxy_*.json с 18:14 имеют ОДИН хеш 292EA45B9D60,
/// хотя обучение 8 раз отчитывалось о росте рекорда (1.101 -> 1.123).
///
/// Значит либо SetWeights не пишет, либо Save пишет не то, либо
/// тренер сохраняет не ту особь.
/// </summary>
public static class RoxyBrainSerializationTest
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/brain_ser_test.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест сериализации мозга")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЕСТ СЕРИАЛИЗАЦИИ МОЗГА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // 1. создать мозг, записать известные веса
        var b = new RoxyBrain(66, 32, 36);
        Line($"создан: {b.nIn}->{b.nHidden}->{b.nOut}, весов {b.WeightCount}");

        var w = new float[b.WeightCount];
        for (int i = 0; i < w.Length; i++) w[i] = 0.123f + i * 0.001f;
        b.SetWeights(w);

        var back = b.GetWeights();
        float maxDiff = 0f;
        for (int i = 0; i < w.Length; i++) maxDiff = Mathf.Max(maxDiff, Mathf.Abs(w[i] - back[i]));
        Line($"  SetWeights -> GetWeights: макс расхождение {maxDiff:F6}");
        Line($"  w[0]={back[0]:F6}  w[100]={back[100]:F6}  w[last]={back[w.Length - 1]:F6}");

        // 2. сохранить
        string p1 = "C:/SAIRON/Roxy/Brain/_test_a.json";
        b.Save(p1);
        var h1 = File.ReadAllText(p1);
        Line($"  сохранён: {new FileInfo(p1).Length} байт");

        // 3. изменить веса и сохранить снова
        var w2 = new float[b.WeightCount];
        for (int i = 0; i < w2.Length; i++) w2[i] = 0.777f - i * 0.002f;
        b.SetWeights(w2);
        string p2 = "C:/SAIRON/Roxy/Brain/_test_b.json";
        b.Save(p2);
        var h2 = File.ReadAllText(p2);
        Line($"  изменённый сохранён: {new FileInfo(p2).Length} байт");

        // 4. сравнить файлы
        Line("");
        Line($"  файлы РАЗЛИЧАЮТСЯ: {h1 != h2}");
        Line($"  длины: {h1.Length} vs {h2.Length}");

        // 5. загрузить обратно и проверить
        var loaded = RoxyBrain.Load(p2);
        var lw = loaded.GetWeights();
        float ld = 0f;
        for (int i = 0; i < w2.Length; i++) ld = Mathf.Max(ld, Mathf.Abs(w2[i] - lw[i]));
        Line($"  Load(p2) -> GetWeights: макс расхождение {ld:F6}");
        Line($"  lw[0]={lw[0]:F6} (ожидалось {w2[0]:F6})");
        Line($"  lw[last]={lw[lw.Length - 1]:F6} (ожидалось {w2[w2.Length - 1]:F6})");

        // 6. сравнить с боевым файлом
        string real = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        if (File.Exists(real))
        {
            var rb = RoxyBrain.Load(real);
            var rw = rb.GetWeights();
            float sum = 0f, mn = 1e9f, mx = -1e9f;
            foreach (var v in rw) { sum += v; mn = Mathf.Min(mn, v); mx = Mathf.Max(mx, v); }
            Line("");
            Line($"  БОЕВОЙ roxy_brain.json: весов {rw.Length}");
            Line($"    мин {mn:F4}  макс {mx:F4}  среднее {sum / rw.Length:F4}");
            Line($"    w[0]={rw[0]:F6}  w[100]={rw[100]:F6}  w[last]={rw[rw.Length - 1]:F6}");
        }

        Line("");
        Line("=== ВЫВОД ===");
        Line($"  сериализация работает: {(h1 != h2 && ld < 0.001f ? "ДА" : "НЕТ")}");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}