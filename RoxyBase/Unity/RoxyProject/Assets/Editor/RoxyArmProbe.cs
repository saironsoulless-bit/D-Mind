using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРОВЕРКА: что за суставы "Left Arm" и "Right Arm".
///
/// ЗАМЕР: после добавления рук в MotorJoints (8 -> 10) стойка упала с 99%
/// до 14%. Тёплый старт проверен — расхождение 0.000000, значит веса легли
/// верно. Остаётся одно: сами суставы рук ведут себя не так, как я ожидаю.
///
/// Смотрим: есть ли у них ConfigurableJoint, какие пределы, какая группа
/// мышц, и что происходит с телом, если подать им полный угол.
/// </summary>
public static class RoxyArmProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/arm_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Проверка суставов рук")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПРОВЕРКА СУСТАВОВ РУК  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Line($"{"кость",-14} | {"шарнир",-8} | {"ось",-22} | {"пределы X",-14} | {"Y",-10} | {"Z",-10} | группа");
        Line("---------------|----------|------------------------|----------------|------------|------------|--------");

        foreach (var n in new[] { "Left Arm", "Right Arm", "Left Shoulder", "Right Shoulder",
                                  "Left Elbow", "Right Elbow",
                                  "Left leg", "Left Knee", "Left Foot" })
        {
            Transform t = null;
            foreach (var x in root.GetComponentsInChildren<Transform>(true))
                if (x.name == n) { t = x; break; }
            if (t == null) { Line($"{n,-14} | НЕ НАЙДЕН"); continue; }

            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) { Line($"{n,-14} | нет шарнира"); continue; }

            string grp = "-";
            foreach (var m in mus.All)
                if (m.bone == n) { grp = m.group; break; }

            Line($"{n,-14} | есть     | ({j.axis.x,5:F2},{j.axis.y,5:F2},{j.axis.z,5:F2}) | " +
                 $"{j.lowAngularXLimit.limit,6:F0}..{j.highAngularXLimit.limit,-6:F0} | " +
                 $"+{j.angularYLimit.limit,-9:F0} | +{j.angularZLimit.limit,-9:F0} | {grp}");
        }

        Line("");
        Line("=== ГИПОТЕЗА ===");
        Line("Если у рук пределы в разы больше, чем у ног, то при добавлении их");
        Line("в управление сеть получает выходы с огромным масштабом, и даже");
        Line("малое ненулевое значение раскачивает тело.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}