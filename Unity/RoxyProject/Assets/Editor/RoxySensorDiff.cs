using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОШАГОВОЕ СРАВНЕНИЕ: почему 62-сенсорный мозг падает, а 58-сенсорный стоит.
///
/// Тёплый старт проверен: расхождение 0.000000 на синтетическом входе.
/// Значит проблема НЕ в весах, а в том, ЧТО реально приходит с датчиков.
///
/// Печатаем первые 20 шагов симуляции для обоих мозгов:
///   • высоту таза;
///   • первые 12 сенсоров (общие);
///   • сенсоры осязания и фазы — где может быть сдвиг.
/// Если сенсоры расходятся — видно, на каком индексе.
/// </summary>
public static class RoxySensorDiff
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/sensor_diff.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder",
    };

    [MenuItem("Roxy/Сравнение сенсоров 58 vs 62")]
    public static void Run()
    {
        R.Clear();
        Line($"# СРАВНЕНИЕ СЕНСОРОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // ПРОГОН В ТОМ ЖЕ ПОРЯДКЕ, ЧТО В ТЕСТЕ: сначала без сети,
        // потом с сетью. Если третий прогон падает — дело в состоянии сцены,
        // которое остаётся от предыдущего прогона.
        Probe("1-й: без сети", "C:/SAIRON/Roxy/Brain/roxy_brain.json", 10);
        Probe("2-й: с сетью", "C:/SAIRON/Roxy/Brain/roxy_brain.json", 10);
        Probe("3-й: с сетью", "C:/SAIRON/Roxy/Brain/roxy_brain.json", 10);

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Probe(string label, string brainPath, int jointCount)
    {
        Line($"=== {label} ({jointCount} суставов) ===");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();

        // ВАЖНО: список суставов зависит от размера мозга!
        var joints = new string[jointCount];
        Array.Copy(MotorJoints, joints, Mathf.Min(jointCount, MotorJoints.Length));

        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = joints;
        cord.brainPath = brainPath;
        cord.EnsureInit();
        cord.LoadBrain();

        Line($"  SensorCount={cord.SensorCount}, мозг nIn={(cord.brain != null ? cord.brain.nIn : -1)} " +
             $"nOut={(cord.brain != null ? cord.brain.nOut : -1)}");
        Line($"  MotorCount={cord.MotorCount}");

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line("  МОЗГ НЕ СОВПАЛ ПО РАЗМЕРНОСТИ — будет случайный!");
            Line("");
            return;
        }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int w = 0; w < 5; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();
        cord.active = true;

        float h0 = rig.pelvis.position.y;

        for (int i = 0; i < 1200; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            if (i == 0 || i == 60 || i == 300 || i == 600 || i == 900 || i == 1199)
            {
                float pct = 100f * rig.pelvis.position.y / h0;
                var s = cord.lastSensors;
                var o = cord.lastMotor;
                Line($"  шаг {i,3}: таз {pct,5:F0}%");
                if (s != null)
                {
                    var sb = new StringBuilder("    сенсоры 0..11: ");
                    for (int q = 0; q < Mathf.Min(12, s.Length); q++) sb.Append($"{s[q],5:F2}");
                    Line(sb.ToString());
                    sb = new StringBuilder($"    сенсоры {s.Length - 8}..{s.Length - 1}: ");
                    for (int q = Mathf.Max(0, s.Length - 8); q < s.Length; q++) sb.Append($"{s[q],5:F2}");
                    Line(sb.ToString());
                }
                if (o != null)
                {
                    var sb = new StringBuilder("    выходы 0..7: ");
                    for (int q = 0; q < Mathf.Min(8, o.Length); q++) sb.Append($"{o[q],6:F2}");
                    Line(sb.ToString());
                }
            }
        }

        float endPct = 100f * rig.pelvis.position.y / h0;
        Line($"  ИТОГ: конечная высота {endPct:F0}%");
        Line("");
    }
}