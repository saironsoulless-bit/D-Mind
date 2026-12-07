using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ ПАДАЕТ НА 0.4 С ПРИ ПОДАЧЕ УГЛОВ ИЗ КЛИПА.
///
/// ЗАМЕР (feasibility): все три варианта (1x, 3x, 6x) падают на 0.4 с.
/// Значит дело не в скорости, а в ФИЗИКЕ.
///
/// Гипотезы:
///   1. Мышцы слабые — не держат вес 105 кг
///   2. Стопы не прижаты к полу — нет опоры
///   3. Клип требует позы, недостижимой с этими предельми
///   4. Момент в суставе слишком мал (сила x рычаг)
///
/// Меряем ПОШАГОВО первые 0.5 секунды: высота, наклон, момент в каждом
/// суставе, контакт стоп с полом.
/// </summary>
public static class RoxyWhyFall
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/why_fall.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
        "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/Почему падает на клипе")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОЧЕМУ ПАДАЕТ НА КЛИПЕ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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
        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Line($"высота таза в стойке: {h0:F3} м");

        // вес
        float totalMass = 0f;
        foreach (var rb in rig.bodies) if (rb != null) totalMass += rb.mass;
        Line($"общая масса: {totalMass:F1} кг, вес {totalMass * 9.81f:F0} Н");
        Line("");

        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        var chest = RoxyEpisode.Find(root, "Chest");

        Line($"{"t",5} | {"таз%",5} | {"наклон",7} | {"Лстопа Y",9} | {"Пстопа Y",9} | {"контакт Л",9} | {"контакт П",9}");
        Line("------|-------|---------|-----------|-----------|-----------|----------");

        float phase = 0f;
        const float DT = 1f / 60f;
        float prevH = h0;
        float fallStep = -1f;

        for (int i = 0; i < 60; i++)   // 1 секунда
        {
            phase += DT / 3f;
            float phi = Mathf.Repeat(phase / gait.Duration, 1f);

            gait.Sample(phi * gait.Duration, out var ang);
            if (ang != null)
            {
                for (int k = 0; k < MotorJoints.Length; k++)
                {
                    int col = gait.IndexOf(MotorJoints[k]);
                    if (col < 0 || col >= ang.Length) continue;
                    mus.SetTarget(MotorJoints[k], ang[col]);
                }
            }

            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            float h = rig.pelvis.position.y;
            float tilt = Vector3.Angle(chest.position - rig.pelvis.position, Vector3.up);

            // контакт: расстояние стопы до пола
            string cL = fl.position.y < 0.14f ? "ЕСТЬ" : "нет";
            string cR = fr.position.y < 0.14f ? "ЕСТЬ" : "нет";

            if (i % 3 == 0)
                Line($"{i * DT,5:F2} | {100f * h / h0,5:F0} | {tilt,7:F1} | " +
                     $"{fl.position.y,9:F3} | {fr.position.y,9:F3} | {cL,9} | {cR,9}");

            if (fallStep < 0f && h < h0 * 0.70f) fallStep = i * DT;
            prevH = h;
        }

        Line("");
        Line($"падение на: {(fallStep < 0 ? "нет" : fallStep.ToString("F2") + " с")}");
        Line("");

        // ГИПОТЕЗА 1: сила мышц
        Line("=== СИЛА МЫШЦ ПРОТИВ НАГРУЗКИ ===");
        Line($"{"сустав",-14} | {"maxForce",9} | {"надо держать",13}");
        Line("---------------|-----------|--------------");
        foreach (var nm in new[] { "Left leg", "Left Knee", "Left Foot", "Spine", "Chest" })
        {
            var t = RoxyEpisode.Find(root, nm);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            string grp = "-";
            foreach (var m in mus.All) if (m.bone == nm) { grp = m.group; break; }
            float maxF = RoxyMuscles.ForceFor(grp);
            float tone = grp == "ankle" ? 0.55f : grp == "hip" ? 0.30f
                       : grp == "knee" ? 0.20f : grp == "torso" ? 0.45f : 0.30f;
            Line($"{nm,-14} | {maxF * tone,9:F0} | {totalMass * 9.81f,13:F0}");
        }

        Line("");
        Line("=== ВЫВОД ===");
        Line("Если контакта стоп нет — она висит в воздухе и падает.");
        Line("Если контакт есть, но силы мало — мышцы не держат вес.");
        Line("Если всё в порядке, а падает — пределы шарниров не пускают позу.");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}