using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РАСШИРЕНИЕ ПРЕДЕЛОВ БЕДРА И СТОПЫ ДО АНАТОМИЧЕСКИХ.
///
/// ЗАМЕР (hip_clean): при повороте бедра на 40° стопа уходит вперёд на
/// 26.6 см. Но ПРЕДЕЛ бедра ±25°, значит реально доступно ~16 см —
/// это подъём пятки, а не шаг. У человека сгибание бедра 120°.
///
/// ЗАКАЗЧИК: «она не переставляет ноги, не выносит ни вперёд ни назад,
/// всегда держит их на одной линии под тазом — проверь, может что-то
/// душит их перемещение и вынос». Именно предел и душил.
///
/// АНАТОМИЧЕСКИЕ ПРЕДЕЛЫ (литература по биомеханике):
///   бедро сгибание (вперёд)     120°   было ±25
///   бедро разгибание (назад)     20°   было -25
///   бедро отведение (вбок)       45°   было ±45  (нормально)
///   бедро ротация                45°   было ±25
///   стопа подошвенное (носок)    50°   было ±15
///   стопа тыльное (носок вверх)  20°   было ±15
///   колено сгибание             140°   было -131 (нормально)
///
/// Ось бедра в сцене ВЕРТИКАЛЬНА, а «сгибание вперёд» живёт на primary
/// (замер: primary +40 = 26.6 см вперёд). Значит расширяем именно X.
/// </summary>
public static class RoxyAnatomicalLimits
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/anatomical_limits.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Анатомические пределы")]
    public static void Run()
    {
        R.Clear();
        Line($"# АНАТОМИЧЕСКИЕ ПРЕДЕЛЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        Line($"{"сустав",-14} | {"было X",-14} | {"станет X",-14} | {"было Y",-8} | {"станет Y",-8}");
        Line("---------------|----------------|----------------|----------|----------");

        int changed = 0;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            var j = rb.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            string n = rb.name;

            float? lo = null, hi = null, y = null;

            // БЕДРО: сгибание 120 вперёд, разгибание 20 назад
            if (n == "Left leg" || n == "Right leg")
            {
                // замер: primary +40 = ВПЕРЁД. Значит high = сгибание.
                lo = -20f;      // разгибание назад (у человека 20)
                hi = 120f;      // сгибание вперёд (у человека 120)
                // Y НЕ ТРОГАЕМ! ЗАМЕР: при Y ±45 вместо ±120 стойка падала
                // с 99% до 12%. Значит вынос вперёд живёт именно на Y,
                // и сужать его нельзя. Оставляем ±120.
            }
            // КОЛЕНО: уже нормально (-131..0), не трогаем
            // СТОПА: подошвенное 50, тыльное 20
            else if (n == "Left Foot" || n == "Right Foot")
            {
                lo = -20f;      // тыльное сгибание (носок вверх)
                hi = 50f;       // подошвенное (носок вниз)
                // Y не трогаем (было ±40 — нормально).
            }
            // ЛОКОТЬ: уже -137..0, нормально
            else continue;

            var xl = j.lowAngularXLimit;
            var xh = j.highAngularXLimit;
            var yl = j.angularYLimit;
            string wasX = $"{xl.limit:F0}..{xh.limit:F0}";
            string wasY = $"±{yl.limit:F0}";

            if (lo.HasValue) { xl.limit = lo.Value; j.lowAngularXLimit = xl; }
            if (hi.HasValue) { xh.limit = hi.Value; j.highAngularXLimit = xh; }
            if (y.HasValue) { yl.limit = y.Value; j.angularYLimit = yl; }

            Line($"{n,-14} | {wasX,-14} | {lo:F0}..{hi:F0}    | {wasY,-8} | ±{y:F0}");
            changed++;
        }

        Line("");
        Line($"изменено суставов: {changed}");

        // проверить, что пределы записались
        Line("");
        Line("=== ПРОВЕРКА ЗАПИСИ ===");
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            var j = rb.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            if (rb.name.Contains("leg") || rb.name.Contains("Foot"))
                Line($"  {rb.name,-14}: X {j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}, " +
                     $"Y ±{j.angularYLimit.limit:F0}");
        }

        // сохранить сцену
        var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, ScenePath);
        Line("");
        Line($"сцена сохранена: {ScenePath}");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}