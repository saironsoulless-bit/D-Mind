using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ШИРИНА СТОЙКИ: где стоят стопы относительно плеч и таза.
///
/// ЗАКАЗЧИК: «для переноса нужно расставить ноги на ширине плеч, и смотреть,
/// чтобы таз и спина, оставаясь прямыми, перемещались от одной ноги к другой».
///
/// Замер center показал ширину стойки 17.1 см. Для роста ~1.85 м ширина плеч
/// около 40-45 см, то есть стойка уже плеч ВДВОЕ. При узкой стойке перенос
/// веса требует наклона корпуса — ровно то, чего быть не должно.
///
/// Меряем: ширину плеч, ширину стойки, и на сколько надо развести бёдра,
/// чтобы стопы встали под плечами.
/// </summary>
public static class RoxyStanceWidthProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/stance_width.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Ширина стойки")]
    public static void Run()
    {
        R.Clear();
        Line($"# ШИРИНА СТОЙКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // ПОРЯДОК КАК В БОЮ: ширина стойки применяется в ResetPose,
        // поэтому без него замер видит исходные 17 см.
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        Physics.SyncTransforms();

        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        var ls = Find(root, "Left Shoulder");
        var rs = Find(root, "Right Shoulder");
        var lh = Find(root, "Left leg");
        var rh = Find(root, "Right leg");

        float feetW = rf.position.x - lf.position.x;
        float shW = (ls != null && rs != null) ? rs.position.x - ls.position.x : 0f;
        float hipW = (lh != null && rh != null) ? rh.position.x - lh.position.x : 0f;

        Line($"рост (верх головы): {(Find(root, "Head") != null ? Find(root, "Head").position.y : 0f):F2} м");
        Line("");
        Line($"ширина стоп:      {feetW * 100:F1} см");
        Line($"ширина бёдер:     {hipW * 100:F1} см");
        Line($"ширина плеч:      {shW * 100:F1} см");
        Line("");
        Line($"стопы от центра:  ±{feetW * 50:F1} см");
        Line($"плечи от центра:  ±{shW * 50:F1} см");
        Line("");

        if (shW > 0f && feetW < shW * 0.85f)
        {
            Line($"ВЫВОД: стойка УЖЕ ПЛЕЧ в {shW / Mathf.Max(0.01f, feetW):F1} раза.");
            Line($"Надо развести стопы до ±{shW * 50:F1} см, то есть на ");
            Line($"{(shW - feetW) * 50:F1} см в каждую сторону.");
            Line("");
            Line("При узкой стойке перенос веса требует НАКЛОНА корпуса,");
            Line("а требование — таз и спина прямые. Поэтому перенос и не выходил.");
        }
        else Line("ВЫВОД: стойка достаточной ширины.");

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