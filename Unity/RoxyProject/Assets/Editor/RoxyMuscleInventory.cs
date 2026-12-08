using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ИТОГОВАЯ ТАБЛИЦА: ГДЕ ЕСТЬ МЫШЦА, А ГДЕ ЕЁ НЕТ ВООБЩЕ.
///
/// Заказчик: «может каких-то мышц вообще нет». Это ровно тот вопрос.
/// Проверяем КАЖДЫЙ шарнир скелета: попал ли он в мышечную группу
/// RoxyMuscles (то есть получает ли он spring/damper/maxForce).
///
/// Если spring = 0 — мышцы НЕТ. Сустав болтается пассивно, им нельзя
/// управлять ни сетью, ни клипом. Это не «слабая мышца», это ОТСУТСТВУЮЩАЯ.
/// </summary>
public static class RoxyMuscleInventory
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/muscle_inventory.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Инвентарь мышц: где есть, где нет")]
    public static void Run()
    {
        R.Clear();
        Line($"# ИНВЕНТАРЬ МЫШЦ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;

        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();
        rig.SetFrozen(false);
        mus.RestoreAll();      // ВКЛЮЧИТЬ привод, иначе spring=0 у всех
        Physics.SyncTransforms();

        Line($"мышц в системе RoxyMuscles: {mus.Count}");
        Line($"шарниров в скелете: {rig.joints.Length}");
        Line("");

        // какие имена мышца знает
        var known = new HashSet<string>();
        foreach (var m in mus.All) known.Add(m.bone);

        Line("=== ВСЕ ШАРНИРЫ СКЕЛЕТА ===");
        Line($"{"сустав",-18} | {"мышца",7} | {"spring",8} | {"maxForce",9} | {"группа",-10} | вердикт");
        Line("-------------------|--------|----------|-----------|------------|------------------");

        int noMuscle = 0, withMuscle = 0;
        var missing = new List<string>();

        var seen = new HashSet<string>();
        for (int i = 0; i < rig.bones.Length; i++)
        {
            var b = rig.bones[i];
            if (b == null) continue;
            var j = b.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            if (!seen.Add(b.name)) continue;

            bool has = known.Contains(b.name);
            string group = RoxyMuscles.GroupOf(b.name) ?? "—";
            float spring = has ? j.slerpDrive.positionSpring : 0f;
            float force = has ? j.slerpDrive.maximumForce : 0f;

            string verdict;
            if (!has) { verdict = "МЫШЦЫ НЕТ"; noMuscle++; missing.Add(b.name); }
            else if (spring < 1f) { verdict = "мышца есть, но выключена"; noMuscle++; missing.Add(b.name); }
            else { verdict = "есть"; withMuscle++; }

            Line($"{b.name,-18} | {(has ? "да" : "НЕТ"),7} | {spring,8:F0} | {force,9:F0} | {group,-10} | {verdict}");
        }

        Line("");
        Line($"=== ИТОГ: с мышцей {withMuscle}, без мышцы {noMuscle} ===");
        if (missing.Count > 0)
        {
            Line("");
            Line("=== СУСТАВЫ БЕЗ МЫШЦЫ (ими нельзя управлять) ===");
            foreach (var m in missing) Line("  " + m);
            Line("");
            Line("Причина: имя не попало ни в одну группу в RoxyMuscles.GroupOf().");
            Line("Такой сустав болтается пассивно: ни сеть, ни клип его не двигают.");
        }

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}