using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// МЕХАНИЗМ ПАДЕНИЯ: что происходит за 2 секунды ходьбы.
///
/// ЗАМЕР (one_episode): она ходит ровно 2.08 с, проходит 1.07 м,
/// вынос стоп 32 см — ШАГ ЕСТЬ. Потом падает. Всегда на одном месте.
///
/// Здесь печатаем каждые 0.1 с: высоту, наклон ВПЕРЁД и ВБОК, ошибку ЦМ,
/// положение стоп. Это покажет, КУДА она падает и почему.
///
/// Гипотезы:
///   • падает ВПЕРЁД — не успевает вынести вторую ногу
///   • падает НАЗАД — стопа ушла вперёд, тело осталось позади
///   • падает ВБОК — нет переноса веса на опорную ногу
/// </summary>
public static class RoxyFallTrace
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/fall_trace.log";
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

    [MenuItem("Roxy/Механизм падения")]
    public static void Run()
    {
        R.Clear();
        Line($"# МЕХАНИЗМ ПАДЕНИЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        float gain = 0.06f;
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-roxyGain")
                float.TryParse(args[i + 1], NumberStyles.Float,
                    CultureInfo.InvariantCulture, out gain);

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("нет эталона"); Finish(); return; }

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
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
        cord.clipCorrectionGain = gain;

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Vector3 start = rig.pelvis.position;

        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        var chest = RoxyEpisode.Find(root, "Chest");

        Line($"gain={gain:F3}, h0={h0:F3} м, сенсоров {cord.SensorCount}");
        Line("");
        Line($"{"t",4} | {"таз%",5} | {"накл.впер",9} | {"накл.вбок",9} | {"ЦМ",6} | " +
             $"{"Лстопа Y",9} | {"Л Z",6} | {"Пстопа Y",9} | {"П Z",6} | опора");
        Line("-----|-------|-----------|-----------|--------|-----------|--------|-----------|--------|-------");

        cord.clipBaseAngle = new System.Collections.Generic.Dictionary<string, float>();
        cord.active = true;
        float phase = 0f;
        const float DT = 1f / 60f;
        bool fell = false;

        for (int i = 0; i < 300; i++)   // 5 секунд
        {
            phase += DT;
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
            if (!fell && h < h0 * 0.70f) fell = true;

            if (i % 6 == 0)
            {
                float tiltF = body.tiltFwdDeg;
                float tiltS = body.tiltSideDeg;
                float flY = fl != null ? fl.position.y : 0f;
                float frY = fr != null ? fr.position.y : 0f;
                float flZ = fl != null ? fl.position.z - start.z : 0f;
                float frZ = fr != null ? fr.position.z - start.z : 0f;
                string sup = flY < frY ? "Л" : "П";
                Line($"{i * DT,4:F1} | {100f * h / h0,5:F0} | {tiltF,9:F1} | {tiltS,9:F1} | " +
                     $"{body.comError * 100,6:F1} | {flY,9:F3} | {flZ * 100,6:F1} | " +
                     $"{frY,9:F3} | {frZ * 100,6:F1} | {sup}");
            }
        }

        Line("");
        Line("=== КАК ЧИТАТЬ ===");
        Line("  накл.впер > 0 — валится ВПЕРЁД, < 0 — НАЗАД");
        Line("  накл.вбок — валится В СТОРОНУ");
        Line("  опора — какая нога ниже (на ней стоит)");
        Line("  Z — насколько стопа вынесена вперёд от старта");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}