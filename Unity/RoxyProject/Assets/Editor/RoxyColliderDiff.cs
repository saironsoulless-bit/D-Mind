using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СРАВНЕНИЕ КОЛЛАЙДЕРОВ ЛЕВОЙ И ПРАВОЙ НОГИ.
///
/// ЗАМЕР (right_leg_diag): отключение коллайдеров правой ноги подняло
/// угол с 8.6° до 48.9° (+40.2°). Значит коллайдеры МЕШАЮТ.
///
/// Вопрос: почему левая даёт 14.0° с коллайдерами, а правая 8.6°?
/// Если коллайдеры одинаковы — дело в их ПОЛОЖЕНИИ или в контактах
/// с телом. Если разные — вот причина.
///
/// Здесь: перечисляем ВСЕ коллайдеры обеих ног с размерами и центрами,
/// зеркалим левую и сравниваем.
/// </summary>
public static class RoxyColliderDiff
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/collider_diff.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Сравнение коллайдеров ног")]
    public static void Run()
    {
        R.Clear();
        Line($"# КОЛЛАЙДЕРЫ НОГ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;

        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        string[] leftParts = { "Left leg", "Left Knee", "Left Foot", "Left Toe" };
        string[] rightParts = { "Right leg", "Right Knee", "Right Foot", "Right Toe" };

        Line("=== КОЛЛАЙДЕРЫ ПО ЧАСТЯМ ===");
        for (int p = 0; p < leftParts.Length; p++)
        {
            Line("");
            Line($"--- {leftParts[p]} vs {rightParts[p]} ---");
            var lc = All(rig, leftParts[p]);
            var rc = All(rig, rightParts[p]);
            Line($"  коллайдеров: Л={lc.Count} П={rc.Count}");

            int n = Mathf.Min(lc.Count, rc.Count);
            Line($"  {"#",2} | {"тип",-16} | {"Л центр (мир)",-26} | {"П центр (мир)",-26} | {"Л размер",-18} | {"П размер",-18} | diff");
            Line("-----|------------------|----------------------------|----------------------------|--------------------|--------------------|------");

            for (int i = 0; i < Mathf.Max(lc.Count, rc.Count); i++)
            {
                var a = i < lc.Count ? lc[i] : null;
                var b = i < rc.Count ? rc[i] : null;

                string ta = a != null ? a.GetType().Name : "—";
                string tb = b != null ? b.GetType().Name : "—";
                Vector3 ca = a != null ? a.bounds.center : Vector3.zero;
                Vector3 cb = b != null ? b.bounds.center : Vector3.zero;
                Vector3 sa = a != null ? a.bounds.size : Vector3.zero;
                Vector3 sb = b != null ? b.bounds.size : Vector3.zero;

                // зеркалим левую по X
                Vector3 caM = new Vector3(-ca.x, ca.y, ca.z);
                float dc = a != null && b != null ? Vector3.Distance(caM, cb) * 100f : -1f;
                float ds = a != null && b != null ? Vector3.Distance(sa, sb) * 100f : -1f;

                string flag = (dc < 0.5f && ds < 0.5f) ? "ок" : "ОТЛИЧИЕ";
                Line($"  {i,2} | {ta,-16} | ({ca.x,6:F3},{ca.y,6:F3},{ca.z,6:F3}) | " +
                     $"({cb.x,6:F3},{cb.y,6:F3},{cb.z,6:F3}) | " +
                     $"({sa.x,4:F2},{sa.y,4:F2},{sa.z,4:F2}) | " +
                     $"({sb.x,4:F2},{sb.y,4:F2},{sb.z,4:F2}) | " +
                     $"{(dc >= 0 ? $"{dc:F2} см" : "—")} {flag}");
            }
        }

        Line("");
        Line("=== ИТОГ ===");
        Line("  Сравнение по ЗЕРКАЛУ левой ноги (X инвертирован).");
        Line("  Если у какой-то части 'ОТЛИЧИЕ' — коллайдеры несимметричны,");
        Line("  и это причина разного поведения ног.");

        Finish();
    }

    static List<Collider> All(RagdollRig rig, string boneName)
    {
        var res = new List<Collider>();
        Transform t = null;
        foreach (var b in rig.bones) if (b != null && b.name == boneName) { t = b; break; }
        if (t == null) return res;
        foreach (var c in t.GetComponents<Collider>()) res.Add(c);
        return res;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}