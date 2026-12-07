using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЕСТЬ ЛИ ШАРНИР У ПАЛЬЦЕВ НОГ.
///
/// ЗАКАЗЧИК: «в анимации у неё работают не только бёдра, но и колени,
/// лодыжки и даже пальцы». Без пальца нет переката стопы с пятки на носок,
/// и походка выглядит как шарканье.
///
/// Проверяем: есть ли ConfigurableJoint у Left Toe и Right Toe,
/// какие пределы, и можно ли ими управлять.
/// </summary>
public static class RoxyToeProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/toe_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Есть ли шарнир у пальцев")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПАЛЬЦЫ НОГ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");

        Line($"{"кость",-14} | {"Rigidbody",-10} | {"шарнир",-8} | {"ось",-22} | пределы X | группа");
        Line("---------------|------------|----------|------------------------|-----------|--------");

        foreach (var nm in new[] { "Left Foot", "Right Foot", "Left Toe", "Right Toe",
                                   "Left Toe_end", "Right Toe_end" })
        {
            Transform t = null;
            foreach (var x in root.GetComponentsInChildren<Transform>(true))
                if (x.name == nm) { t = x; break; }
            if (t == null) { Line($"{nm,-14} | НЕ НАЙДЕН"); continue; }

            var rb = t.GetComponent<Rigidbody>();
            var j = t.GetComponent<ConfigurableJoint>();

            string ax = j != null ? $"({j.axis.x:F2},{j.axis.y:F2},{j.axis.z:F2})" : "-";
            string lim = j != null ? $"{j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}" : "-";

            Line($"{nm,-14} | {(rb != null ? $"{rb.mass:F2}кг" : "нет"),-10} | " +
                 $"{(j != null ? "есть" : "НЕТ"),-8} | {ax,-22} | {lim,-9} | -");
        }

        Line("");
        Line("=== СКОЛЬКО ВСЕГО УПРАВЛЯЕМЫХ СУСТАВОВ ===");
        int withJoint = 0;
        foreach (var rb in root.GetComponentsInChildren<Rigidbody>(true))
        {
            var j = rb.GetComponent<ConfigurableJoint>();
            if (j != null) withJoint++;
        }
        Line($"  тел с Rigidbody: {root.GetComponentsInChildren<Rigidbody>(true).Length}");
        Line($"  с ConfigurableJoint: {withJoint}");

        Line("");
        Line("=== ВЫВОД ===");
        var toe = Find(root, "Left Toe");
        if (toe != null)
        {
            var tj = toe.GetComponent<ConfigurableJoint>();
            if (tj != null)
                Line("  У ПАЛЬЦЕВ ЕСТЬ ШАРНИР — можно добавить в управление.");
            else
                Line("  У ПАЛЬЦЕВ НЕТ ШАРНИРА — они жёстко прикреплены к стопе.");
            Line("  Добавление в motorJoints даст перекат стопы.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}