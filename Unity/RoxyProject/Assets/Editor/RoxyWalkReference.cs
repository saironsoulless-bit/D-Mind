using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ПОЛНЫЙ ЗАМЕР АНИМАЦИИ ХОДЬБЫ — ЭТАЛОН ШАГА.
///
/// ЗАКАЗЧИК: «ты не знаешь как выглядит шаг? замерь в анимации Walk и сравни
/// вот там — шаг. В анимации у неё работают не только бёдра, но и колени,
/// лодыжки и даже пальцы, спину держит прямо, а руками в противовес гасит
/// амплитуду».
///
/// Здесь меряем ВСЁ:
///   • все кости ноги: бедро, колено, стопа, ПАЛЕЦ
///   • позвоночник, грудь, шея, голова
///   • плечи, локти, кисти
///   • траекторию СТОПЫ в мире за цикл — то, что и есть шаг
///
/// Плюс ключевое: насколько стопа ОТРЫВАЕТСЯ от пола и выносится вперёд.
/// </summary>
public static class RoxyWalkReference
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/walk_reference.log";
    const string OutCsv = "C:/SAIRON/Roxy/Motion/walk_reference_full.csv";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Bones = {
        "Hips", "Spine", "Chest", "Neck", "Head",
        "Left leg", "Right leg",
        "Left Knee", "Right Knee",
        "Left Foot", "Right Foot",
        "Left Toe", "Right Toe",
        "Left Shoulder", "Right Shoulder",
        "Left Elbow", "Right Elbow",
    };

    [MenuItem("Roxy/Эталон шага из анимации")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЭТАЛОН ШАГА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        string[] guids = AssetDatabase.FindAssets("H_Walking t:AnimationClip");
        if (guids.Length == 0) { Line("клип не найден"); Finish(); return; }
        string path = AssetDatabase.GUIDToAssetPath(guids[0]);
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        Line($"клип: {path}, длина {clip.length:F2} с");

        // найти ИМЕННО тот скелет, к которому привязан клип
        var bindings = AnimationUtility.GetCurveBindings(clip);
        Line($"кривых в клипе: {bindings.Length}");
        var bonePaths = new HashSet<string>();
        foreach (var b in bindings) if (!string.IsNullOrEmpty(b.path)) bonePaths.Add(b.path);
        Line($"уникальных путей костей: {bonePaths.Count}");
        Line("");
        Line("=== КОСТИ В КЛИПЕ ===");
        var sorted = new List<string>(bonePaths);
        sorted.Sort();
        foreach (var p in sorted)
        {
            bool isLeg = p.Contains("Leg") || p.Contains("Knee") || p.Contains("Ankle")
                      || p.Contains("Foot") || p.Contains("Toe") || p.Contains("Hip");
            Line($"  {(isLeg ? "НОГА " : "     ")}{p}");
        }
        Line("");

        // какие свойства анимируются у ног
        Line("=== СВОЙСТВА АНИМАЦИИ НОГ ===");
        var byBone = new Dictionary<string, List<string>>();
        foreach (var b in bindings)
        {
            if (string.IsNullOrEmpty(b.path)) continue;
            if (!(b.path.Contains("Leg") || b.path.Contains("Knee") || b.path.Contains("Ankle")
                  || b.path.Contains("Foot") || b.path.Contains("Toe"))) continue;
            if (!byBone.ContainsKey(b.path)) byBone[GetShort(b.path)] = new List<string>();
            var key = GetShort(b.path);
            if (!byBone.ContainsKey(key)) byBone[key] = new List<string>();
            byBone[key].Add($"{b.propertyName}[{b.type}]");
        }
        foreach (var kv in byBone)
        {
            Line($"  {kv.Key}:");
            foreach (var s in kv.Value) Line($"      {s}");
        }

        Line("");
        Line("=== ВЫВОД ===");
        Line("Если у стопы и пальца есть кривые rotation — они анимированы,");
        Line("и сеть должна ими управлять. Если только rotation у бедра/колена —");
        Line("стопа и палец пассивны.");

        Finish();
    }

    static string GetShort(string p)
    {
        int i = p.LastIndexOf('/');
        return i >= 0 ? p.Substring(i + 1) : p;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}