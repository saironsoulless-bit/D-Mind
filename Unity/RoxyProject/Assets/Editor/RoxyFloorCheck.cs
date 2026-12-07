using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ГДЕ ПОЛ И КАСАЮТСЯ ЛИ ЕГО СТОПЫ.
///
/// ЗАМЕР (weight_transfer): контактов = 0 при стойке 100%.
/// Стопы на высоте 0.09-0.10 м, но пола НЕ КАСАЮТСЯ.
///
/// Значит либо пол ниже, либо у стоп нет коллайдеров, либо
/// RoxySkin ищет контакты не там.
///
/// Это критично: без контакта нет опоры, нет трения, нет переноса веса.
/// Ходьба невозможна физически.
/// </summary>
public static class RoxyFloorCheck
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/floor_check.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Где пол и стопы")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОЛ И СТОПЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);

        // ВСЕ коллайдеры в сцене с их границами
        Line("=== ВСЕ КОЛЛАЙДЕРЫ В СЦЕНЕ ===");
        Line($"{"объект",-24} | {"тип",-16} | {"min Y",8} | {"max Y",8}");
        Line("-------------------------|------------------|----------|----------");
        foreach (var col in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (col == null) continue;
            var b = col.bounds;
            if (b.size.y > 5f || col.name.Contains("Floor") || col.name.Contains("Ground")
                || col.name.Contains("Foot") || col.name.Contains("Toe"))
                Line($"{col.name,-24} | {col.GetType().Name,-16} | {b.min.y,8:F3} | {b.max.y,8:F3}");
        }

        Line("");
        Line("=== СТОПЫ ===");
        foreach (var nm in new[] { "Left Foot", "Right Foot", "Left Toe", "Right Toe" })
        {
            var t = RoxyEpisode.Find(root, nm);
            if (t == null) continue;
            var col = t.GetComponent<Collider>();
            var b = col != null ? col.bounds : new Bounds();
            Line($"  {nm,-12}: позиция Y {t.position.y:F3}, " +
                 $"коллайдер {(col != null ? $"есть, min Y {b.min.y:F3}" : "НЕТ")}");


        }

        Line("");
        Line("=== ПОИСК ПОЛА ПО ЛУЧУ ===");
        foreach (var nm in new[] { "Left Foot", "Right Foot" })
        {
            var t = RoxyEpisode.Find(root, nm);
            if (t == null) continue;
            if (Physics.Raycast(t.position, Vector3.down, out var hit, 2f))
                Line($"  {nm,-12}: пол на Y {hit.point.y:F3}, расстояние {hit.distance:F3}, объект {hit.collider.name}");
            else
                Line($"  {nm,-12}: ПОЛА НЕТ под стопой (луч 2 м не нашёл)");
        }

        Line("");
        Line("=== ВЫВОД ===");
        Line("Если 'контактов: 0', а луч находит пол — значит коллайдеры стоп");
        Line("не касаются пола физически (висят в воздухе) или контакты");
        Line("не обновляются без Physics.Simulate.");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}