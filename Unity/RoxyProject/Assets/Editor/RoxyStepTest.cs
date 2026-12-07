using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАМЕР ШАГА — ЧЕРЕЗ ЕДИНУЮ ФУНКЦИЮ RoxyEpisode.
///
/// ЗАМЕР (расхождение): обучение показывало «1.39 м, высота 98%», а тест
/// показывал падение назад на 79 см. Причина — РАЗНЫЕ условия старта:
/// тренер не вызывал ResetPose() под фиксатором, а тест вызывал.
///
/// Теперь и тренер, и этот тест используют ОДИН RoxyEpisode.PrepareStance()
/// и ОДИН RoxyEpisode.RunEpisode(). Значит числа совпадут.
/// </summary>
public static class RoxyStepTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/step_test.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
        "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/Тест шага (единый замер)")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЕСТ ШАГА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // прогрев процесса
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        foreach (var (label, path) in new[] {
            ("СТОЙКА (рабочий)", "C:/SAIRON/Roxy/Brain/roxy_brain.json"),
            ("ЦЕЛЬ 5М (обученный)", "C:/SAIRON/Roxy/Brain/roxy_fwd_v1.json") })
        {
            Line($"=== {label} ===");
            var res = Probe(path);
            Line($"  {res}");
            Line($"  НАСТОЯЩИЙ ШАГ: {(res.HasRealStep ? "ДА" : "НЕТ")}");
            Line("");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static RoxyEpisode.Result Probe(string brainPath)
    {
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
        cord.motorJoints = MotorJoints;
        cord.brainPath = brainPath;
        cord.EnsureInit();
        cord.LoadBrain();

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line($"  !!! размерность: мозг {(cord.brain != null ? cord.brain.nIn : -1)} " +
                 $"vs сенсоров {cord.SensorCount}");
            return default;
        }

        // ЕДИНЫЙ старт
        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);

        // собрать суставы
        var joints = new Transform[MotorJoints.Length];
        for (int i = 0; i < MotorJoints.Length; i++)
            joints[i] = RoxyEpisode.Find(root, MotorJoints[i]);

        cord.active = true;

        // ЕДИНЫЙ прогон: 20 секунд
        return RoxyEpisode.RunEpisode(rig, mus, body, cord, root, joints, h0, 1200, 3f);
    }
}