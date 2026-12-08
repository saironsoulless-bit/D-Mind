using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ ТЮНЕР ДАЁТ 9.7 С, А ТЕСТ 2.2 С ПРИ ОДНИХ ПАРАМЕТРАХ.
///
/// Оба запускаются в batchmode, оба делают PrepareStance, оба крутят
/// 900 шагов. Но результаты разные. Значит есть скрытая разница.
///
/// ЭТОТ ТЕСТ ЗАПУСКАЕТ ОБА ВАРИАНТА В ОДНОМ ПРОЦЕССЕ ПОДРЯД и печатает
/// пошагово: высоту, время падения. Так видно, где именно расходится.
///
/// Гипотеза: состояние ОСТАЁТСЯ от предыдущего прогона в том же процессе
/// (статические поля спинного мозга, кэш мышц, пределы).
/// </summary>
public static class RoxyDiffProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/diff_probe.log";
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

    [MenuItem("Roxy/Диагностика расхождения")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА РАСХОЖДЕНИЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("нет эталона"); Finish(); return; }

        const float gain = 0.3872f;
        const float comZ = 0.0860f;

        // ПРОГОН 1
        Line("=== ПРОГОН 1 ===");
        var r1 = Run(gait, gain, comZ, "1");
        Line($"  итог: {r1}");
        Line("");

        Line("=== ПРОГОН 2 ===");
        var r2 = Run(gait, gain, comZ, "2");
        Line($"  итог: {r2}");
        Line("");
        Line("=== ПРОГОН 3 ===");
        var r3 = Run(gait, gain, comZ, "3");
        Line($"  итог: {r3}");
        Line("");
        Line("=== ВЫВОД ===");
        Line($"  прогон 1: {r1.alive:F2} с");
        Line($"  прогон 2: {r2.alive:F2} с");
        Line($"  прогон 3: {r3.alive:F2} с");
        float d12 = Mathf.Abs(r1.alive - r2.alive), d23 = Mathf.Abs(r2.alive - r3.alive);
        if (d12 > 0.2f || d23 > 0.2f) Line($"  РАЗБРОС ОСТАЛСЯ: {d12:F2} / {d23:F2} с");
        else Line("  РАЗБРОСА НЕТ — обнуление скоростей помогло!");

        Finish();
    }

    struct Res
    {
        public float alive, fwd, step, lift;
        public override string ToString() =>
            $"t={alive:F1}с fwd={fwd:F2}м вынос={step:F0}см подъём={lift:F0}см";
    }

    static Res Run(RoxyGait gait, float gain, float comZ, string tag)
    {
        // ПОЛНЫЙ СБРОС ФИЗИКИ ПЕРЕД ПРОГОНОМ.
        // ЗАМЕР (diff_probe): 2.2 -> 2.7 -> 4.4 с при ОДНОМ коде.
        // Значит Unity Physics накапливает состояние между прогонами.
        Physics.autoSimulation = false;
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.defaultContactOffset = 0.01f;
        Physics.defaultSolverIterations = 6;
        Physics.defaultSolverVelocityIterations = 1;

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
        cord.clipCorrectionGain = gain;
        body.comTargetOffset = new Vector3(0f, 0f, comZ);

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line($"  [{tag}] РАЗМЕРНОСТЬ: {(cord.brain != null ? cord.brain.nIn : -1)} vs {cord.SensorCount}");
            return default;
        }

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Line($"  [{tag}] h0 = {h0:F3} м, сенсоров {cord.SensorCount}");

        Vector3 start = rig.pelvis.position;
        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        float minFlZ = 999f, maxFlZ = -999f, minFrZ = 999f, maxFrZ = -999f;
        float minFlY = 999f, maxFlY = -999f, minFrY = 999f, maxFrY = -999f;
        float alive = 0f;
        bool fell = false;
        float phase = 0f;
        const float DT = 1f / 60f;

        cord.clipBaseAngle = new System.Collections.Generic.Dictionary<string, float>();
        cord.active = true;

        for (int i = 0; i < 900; i++)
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
            if (!fell && h < h0 * 0.70f)
            {
                fell = true;
                Line($"  [{tag}] ПАДЕНИЕ на {i * DT:F2} с (высота {100f * h / h0:F0}%)");
            }
            if (!fell) alive = (i + 1) * DT;

            if (fl != null)
            {
                float z = fl.position.z - start.z;
                minFlZ = Mathf.Min(minFlZ, z); maxFlZ = Mathf.Max(maxFlZ, z);
                minFlY = Mathf.Min(minFlY, fl.position.y); maxFlY = Mathf.Max(maxFlY, fl.position.y);
            }
            if (fr != null)
            {
                float z = fr.position.z - start.z;
                minFrZ = Mathf.Min(minFrZ, z); maxFrZ = Mathf.Max(maxFrZ, z);
                minFrY = Mathf.Min(minFrY, fr.position.y); maxFrY = Mathf.Max(maxFrY, fr.position.y);
            }
        }

        return new Res
        {
            alive = alive,
            fwd = Vector3.Dot(rig.pelvis.position - start, Vector3.forward),
            step = Mathf.Max(maxFlZ - minFlZ, maxFrZ - minFrZ) * 100f,
            lift = Mathf.Max(maxFlY - minFlY, maxFrY - minFrY) * 100f,
        };
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}