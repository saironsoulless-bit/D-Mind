using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ Toe ВСЁ ЕЩЁ БЕЗ МЫШЦЫ.
///
/// Я добавил группу "toe" в RoxyMuscles.GroupOf(), но замер показывает
/// spring=0 и «МЫШЦЫ НЕТ». Значит либо имя кости не совпадает,
/// либо правка не применилась, либо GroupOf ловится раньше.
///
/// Печатаем ВСЁ: точное имя кости (с пробелами/регистром), что вернул
/// GroupOf, и что лежит в _map.
/// </summary>
public static class RoxyToeDiag
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/toe_diag.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Диагностика пальцев ног")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА TOE  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;

        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        Line($"мышц в _map: {mus.Count}");
        Line("");

        // 1. Что GroupOf говорит про каждый палец
        Line("=== GroupOf напрямую ===");
        foreach (var n in new[] { "Left Toe", "Right Toe", "Left Toe_end", "Right Toe_end",
                                  "Left Foot", "Right Foot" })
        {
            string g = RoxyMuscles.GroupOf(n);
            Line($"  GroupOf(\"{n}\") = {(g == null ? "NULL" : g)}");
        }
        Line("");

        // 2. Реальные имена костей с ConfigurableJoint — побайтово
        Line("=== РЕАЛЬНЫЕ имена костей с шарниром (поиск Toe) ===");
        foreach (var b in rig.bones)
        {
            if (b == null) continue;
            if (!b.name.Contains("Toe")) continue;
            var j = b.GetComponent<ConfigurableJoint>();
            string g = RoxyMuscles.GroupOf(b.name);
            Line($"  имя=\"{b.name}\"  длина={b.name.Length}  " +
                 $"шарнир={(j != null ? "да" : "НЕТ")}  GroupOf={(g == null ? "NULL" : g)}");
            if (j != null)
                Line($"    spring={j.slerpDrive.positionSpring:F0} force={j.slerpDrive.maximumForce:F0} " +
                     $"предел {j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}");
        }
        Line("");

        // 3. Есть ли Toe в _map
        Line("=== есть ли Toe в _map мышц ===");
        bool found = false;
        foreach (var m in mus.All)
        {
            if (m.bone != null && m.bone.Contains("Toe"))
            {
                Line($"  НАЙДЕН: {m.bone}, группа {m.group}, spring {m.spring:F0}");
                found = true;
            }
        }
        if (!found) Line("  НЕ НАЙДЕН ни один Toe в _map");
        Line("");

        // 4. Сколько всего мышц и какие группы
        Line("=== группы в _map ===");
        var groups = new System.Collections.Generic.Dictionary<string, int>();
        foreach (var m in mus.All)
        {
            string g = m.group ?? "null";
            if (!groups.ContainsKey(g)) groups[g] = 0;
            groups[g]++;
        }
        foreach (var kv in groups) Line($"  {kv.Key}: {kv.Value}");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}