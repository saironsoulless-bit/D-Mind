using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РАСПРЕДЕЛЕНИЕ МАСС.
///
/// Замер slide: стопа массой 1.12 кг поднимается на 2.5 см — отрывается
/// от пола. Кукла 105 кг стоит на двух стопах по 1 кг.
///
/// У человека стопа — ~1.4% веса, то есть при 105 кг это 1.5 кг. Формально
/// масса правильная. Но проблема в другом: мышца голеностопа с силой
/// 1500 Н·м на теле массой 1 кг даёт ускорение, которое ВЫБИВАЕТ стопу
/// из-под тела.
///
/// Проверяем: массы всех костей и суммарный вес.
/// </summary>
public static class RoxyMassProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/mass.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Распределение масс")]
    public static void Run()
    {
        R.Clear();
        Line($"# РАСПРЕДЕЛЕНИЕ МАСС  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        float total = 0f;
        var list = new List<(string name, float mass)>();
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            total += rb.mass;
            list.Add((rb.name, rb.mass));
        }

        Line($"всего тел: {list.Count}, общая масса: {total:F1} кг");
        Line("");
        Line("=== КРУПНЕЙШИЕ ===");
        foreach (var x in list.OrderByDescending(v => v.mass).Take(15))
            Line($"  {x.name,-22} {x.mass,7:F2} кг  ({100f * x.mass / total,5:F1}%)");

        Line("");
        Line("=== НОГИ И СТОПЫ ===");
        foreach (var nm in new[] { "Left leg", "Right leg", "Left Knee", "Right Knee",
                                    "Left Foot", "Right Foot", "Left Toe", "Right Toe" })
        {
            var x = list.FirstOrDefault(v => v.name == nm);
            if (x.name != null)
                Line($"  {nm,-14} {x.mass,7:F2} кг  ({100f * x.mass / total,5:F1}%)");
        }

        Line("");
        Line("=== МЕЛКИЕ (сумма) ===");
        float tiny = 0f; int tinyN = 0;
        foreach (var x in list.Where(v => v.mass < 0.05f)) { tiny += x.mass; tinyN++; }
        Line($"  тел легче 50 г: {tinyN}, суммарно {tiny:F2} кг ({100f * tiny / total:F1}%)");

        Line("");
        Line("=== ПРОВЕРКА РЕАЛИЗМА ===");
        float footMass = 0f;
        foreach (var x in list)
            if (x.name == "Left Foot" || x.name == "Right Foot") footMass += x.mass;
        Line($"  стопы: {footMass:F2} кг ({100f * footMass / total:F2}%)");
        Line($"  у человека стопы ~2.8% веса = {0.028f * total:F2} кг");
        Line($"  соотношение: {(footMass / (0.028f * total)):F2}x от человеческого");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}