using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ ПАДАЕТ ПРИ КОРРЕКЦИИ 0.35 — ХОТЯ ШАГ ЕСТЬ.
///
/// ЗАМЕР (hybrid): коррекция 0.35 даёт вперёд 1.10 м и вынос 34.7 см
/// (настоящий шаг!), но падает на 3.1 с.
///
/// Смотрим ПОСЕКУНДНО, что ломается: высота, наклон, ЦМ, какая нога
/// нагружена. Гипотеза: она не переносит вес на опорную ногу, поэтому
/// при выносе второй ноги центр масс остаётся над старой опорой,
/// и она заваливается.
/// </summary>
public static class RoxyWeightTransfer
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/weight_transfer.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] AllJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    static readonly string[] LegJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot",
    };

    [MenuItem("Roxy/Перенос веса при шаге")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПЕРЕНОС ВЕСА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("нет эталона"); Finish(); return; }

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = AllJoints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit();
        cord.LoadBrain();
        cord.clipCorrectionGain = 0.35f;

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Vector3 start = rig.pelvis.position;
        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        var chest = RoxyEpisode.Find(root, "Chest");

        if (cord.clipBaseAngle == null)
            cord.clipBaseAngle = new System.Collections.Generic.Dictionary<string, float>();

        cord.active = true;
        float phase = 0f;
        const float DT = 1f / 60f;

        Line($"{"t",4} | {"таз%",5} | {"наклон",7} | {"ЦМ x",7} | {"опора x",8} | {"Лстопа Y",9} | {"Пстопа Y",9} | {"контактов",9} | {"вес Л",6}");
        Line("-----|-------|---------|--------|----------|-----------|-----------|-----------|-------");

        for (int i = 0; i < 300; i++)   // 5 секунд
        {
            phase += DT / 3f;
            float phi = Mathf.Repeat(phase / gait.Duration, 1f);
            gait.Sample(phi * gait.Duration, out var ang);
            if (ang != null)
            {
                for (int k = 0; k < LegJoints.Length; k++)
                {
                    int col = gait.IndexOf(LegJoints[k]);
                    if (col < 0 || col >= ang.Length) continue;
                    cord.clipBaseAngle[LegJoints[k]] = ang[col];
                }
            }

            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            float h = rig.pelvis.position.y;
            float tilt = Vector3.Angle(chest.position - rig.pelvis.position, Vector3.up);
            float support = (fl.position.x + fr.position.x) * 0.5f;

            if (i % 15 == 0)
                Line($"{i * DT,4:F2} | {100f * h / h0,5:F0} | {tilt,7:F1} | " +
                     $"{body.com.x,7:F3} | {support,8:F3} | {fl.position.y,9:F3} | " +
                     $"{fr.position.y,9:F3} | {skin.contactCount,9} | {skin.weightLeft,6:F2}");
        }

        Line("");
        Line("=== ЧТО СМОТРЕТЬ ===");
        Line("  Если ЦМ (com.x) НЕ идёт за опорой (support x) — нет переноса веса.");
        Line("  Если одна стопа на полу (Y~0.09), а вторая высоко — она на одной ноге.");
        Line("  Если вес Л (weightLeft) не меняется 0.5 -> 0.2 -> 0.8 — переноса нет.");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}