using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// НАКЛОН ПОЗЫ ПОКОЯ.
///
/// ЗАМЕР (плеер): таз наклонён 9.4-10.2° при том, что кукла «стоит».
/// Если сам скелет в позе покоя наклонён вперёд, то любая система
/// баланса обречена бороться с этим постоянно — и «замереть» выгодно.
///
/// Меряем: наклон таза в позе, которую выставляет PrepareForStance(),
/// до всякой симуляции. И наклон после выпрямления вручную.
/// </summary>
public static class RoxyPoseTiltProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/pose_tilt.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Наклон позы покоя")]
    public static void Run()
    {
        R.Clear();
        Line($"# НАКЛОН ПОЗЫ ПОКОЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // поза, которую ставит PrepareForStance
        rig.SetFrozen(true);
        mus.PrepareForStance();
        Physics.SyncTransforms();

        var hips = rig.pelvis;
        Line("");
        Line("=== ПОЗА ПОСЛЕ PrepareForStance ===");
        ReportPose(Line, rig, hips, "поза покоя");

        // после ResetPose
        rig.ResetPose();
        Physics.SyncTransforms();
        Line("");
        Line("=== ПОСЛЕ ResetPose ===");
        ReportPose(Line, rig, hips, "ResetPose");

        // проверить наклон в мировой системе: up таза vs мировая вертикаль
        Vector3 up = hips.up;
        float angleFromVertical = Vector3.Angle(up, Vector3.up);
        Line("");
        Line($"угол up таза от вертикали: {angleFromVertical:F2}°");
        Line($"  up = ({up.x:F3}, {up.y:F3}, {up.z:F3})");
        Line($"  {(angleFromVertical > 3f ? "ПОЗА НАКЛОНЕНА — надо выпрямить" : "поза вертикальна")}");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void ReportPose(Action<string> Line, RagdollRig rig, Transform hips, string label)
    {
        Vector3 up = hips.up;
        Line($"  таз: pos=({hips.position.x:F3},{hips.position.y:F3},{hips.position.z:F3}) " +
             $"up=({up.x:F3},{up.y:F3},{up.z:F3})");
        Line($"  наклон вперёд: {Vector3.Dot(up, Vector3.forward) * Mathf.Rad2Deg:F2}°");
        Line($"  наклон вбок:   {Vector3.Dot(up, Vector3.right) * Mathf.Rad2Deg:F2}°");
        Line($"  угол от вертикали: {Vector3.Angle(up, Vector3.up):F2}°");

        // стопы
        Transform lf = null, rf = null;
        foreach (var t in rig.bodies)
        {
            if (t == null) continue;
            if (t.name == "Left Foot") lf = t.transform;
            if (t.name == "Right Foot") rf = t.transform;
        }
        if (lf != null && rf != null)
            Line($"  стопы Y: L={lf.position.y:F3} R={rf.position.y:F3}, " +
                 $"расстояние {(lf.position - rf.position).magnitude:F3} м");
    }
}