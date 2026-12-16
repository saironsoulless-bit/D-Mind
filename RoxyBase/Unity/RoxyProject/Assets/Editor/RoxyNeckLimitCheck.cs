using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>ПРОВЕРКА: реально ли применились лимиты шеи.</summary>
public static class RoxyNeckLimitCheck
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/neck_limit.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Проверка лимитов шеи")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЛИМИТЫ ШЕИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;

        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        foreach (var name in new[] { "Spine", "Chest", "Neck", "Head" })
        {
            Transform t = null;
            foreach (var b in rig.bones) if (b != null && b.name == name) { t = b; break; }
            if (t == null) { Line($"  {name}: НЕ НАЙДЕН"); continue; }
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) { Line($"  {name}: нет джойнта"); continue; }

            Line($"  {name}:");
            Line($"    angularX = {j.angularXMotion}  lowX={j.lowAngularXLimit.limit:F0} highX={j.highAngularXLimit.limit:F0}");
            Line($"    angularY = {j.angularYMotion}  limit={j.angularYLimit.limit:F0}");
            Line($"    angularZ = {j.angularZMotion}  limit={j.angularZLimit.limit:F0}");
            Line($"    => вбок (Y+Z) до {Mathf.Min(j.angularYLimit.limit, j.angularZLimit.limit):F0}°");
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