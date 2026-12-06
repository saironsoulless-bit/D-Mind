using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// КОНФИГУРАЦИЯ ШАРНИРОВ: включены ли анатомические пределы вообще.
///
/// ЗАМЕР (limits, честный): при подаче вдвое большего угла сустав доходит
/// РОВНО до цели и не упирается:
///   Left leg:  предел ±25 -> достиг ±49,5  (ровно 2x)
///   Spine:     предел ±10 -> достиг ±20,0  (ровно 2x)
///   Chest:     предел ±15 -> достиг ±29,2  (~2x)
///
/// Это значит, что ограничения НЕ ПРИМЕНЯЮТСЯ. В Unity лимит действует,
/// только если angularXMotion = Limited. Если стоит Free, числа в
/// lowAngularXLimit/highAngularXLimit просто хранятся и ни на что не влияют.
///
/// Печатаем фактическую конфигурацию каждого шарнира.
/// </summary>
public static class RoxyJointConfigProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/joint_config.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Конфигурация шарниров")]
    public static void Run()
    {
        R.Clear();
        Line($"# КОНФИГУРАЦИЯ ШАРНИРОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");

        Line($"{"сустав",-11} | {"angularMotion X/Y/Z",-22} | {"X-предел",-14} | ось");
        Line("------------|------------------------|----------------|------------------");

        int limited = 0, free = 0, locked = 0;

        foreach (var name in Joints)
        {
            var t = Find(root, name);
            if (t == null) { Line($"{name,-11} | НЕ НАЙДЕН"); continue; }
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) { Line($"{name,-11} | без шарнира"); continue; }

            string motions = $"{Ab(j.angularXMotion)}/{Ab(j.angularYMotion)}/{Ab(j.angularZMotion)}";
            string lim = $"{j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}";

            if (j.angularXMotion == ConfigurableJointMotion.Limited) limited++;
            else if (j.angularXMotion == ConfigurableJointMotion.Free) free++;
            else locked++;

            Line($"{name,-11} | {motions,-22} | {lim,-14} | " +
                 $"({j.axis.x:F2},{j.axis.y:F2},{j.axis.z:F2})");
        }

        Line("");
        Line($"ИТОГ: Limited {limited}, Free {free}, Locked {locked}");
        Line("");
        if (limited == 0)
        {
            Line("ПРИЧИНА НАЙДЕНА: ни один шарнир не имеет angularXMotion = Limited.");
            Line("Числа пределов записаны, но НЕ ПРИМЕНЯЮТСЯ. Рагдолл может");
            Line("принимать анатомически невозможные позы, а замер «пределы");
            Line("соблюдаются» был ложным.");
        }
        else Line("Часть шарниров ограничена — надо смотреть поштучно.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static string Ab(ConfigurableJointMotion m)
    {
        switch (m)
        {
            case ConfigurableJointMotion.Locked: return "Lock";
            case ConfigurableJointMotion.Limited: return "Limit";
            case ConfigurableJointMotion.Free: return "Free";
            default: return "?";
        }
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}