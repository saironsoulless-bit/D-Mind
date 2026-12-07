using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ГЛАВНЫЙ ЗАМЕР: ДОСТИЖИМА ЛИ АНИМАЦИЯ ФИЗИЧЕСКИ?
///
/// ЗА 20 РАУНДОВ Я НЕ СДЕЛАЛ ЭТОГО ЗАМЕРА. А он решает всё.
///
/// Идея: подать углы из клипа НАПРЯМУЮ в шарниры (без сети, без обучения)
/// и посмотреть — пойдёт ли она. Это чистая проверка физики:
///
///   • ЕСЛИ ПОЙДЁТ — значит анимация достижима, мышц хватает, и сеть
///     просто должна выучить эти углы. Behavioral cloning сработает.
///
///   • ЕСЛИ УПАДЁТ — значит анимация НЕ достижима с текущими мышцами.
///     Тогда никакое обучение не поможет: надо менять силу мышц,
///     пределы или массы. И все 20 раундов обучения были впустую.
///
/// Это тот самый «замер, который надо было сделать сначала».
/// </summary>
public static class RoxyAnimationFeasibility
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/feasibility.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
        "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/Достижима ли анимация")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДОСТИЖИМА ЛИ АНИМАЦИЯ ФИЗИЧЕСКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("эталон не загружен"); Finish(); return; }
        Line($"эталон: {gait.Name}, кадров {gait.FrameCount}, длина {gait.Duration:F2} с");
        Line($"суставы в клипе: {string.Join(", ", gait.Joints)}");
        Line("");

        // СРАВНИВАЕМ ТРИ ВАРИАНТА
        Line("=== ТРИ ВАРИАНТА ПРОГОНА ===");
        Line("  A) углы из клипа напрямую, замедление 3x");
        Line("  B) углы из клипа напрямую, обычная скорость 1x");
        Line("  C) углы из клипа напрямую, замедление 6x (медленнее всего)");
        Line("");

        foreach (var (label, slow) in new[] {
            ("A) клип 3x", 3f), ("B) клип 1x", 1f), ("C) клип 6x", 6f) })
        {
            var r = Probe(gait, slow);
            Line($"--- {label} ---");
            Line($"  вперёд:      {r.fwd:F2} м");
            Line($"  высота мин:  {r.minH:F0}%");
            Line($"  подъём стоп: Л{r.liftL:F1} П{r.liftR:F1} см");
            Line($"  вынос стоп:  Л{r.stepL:F1} П{r.stepR:F1} см");
            Line($"  {(r.fell < 0 ? "не упала" : $"УПАЛА на {r.fell:F1} с")}");
            Line("");
        }

        Line("=== ВЫВОД ===");
        Line("Если хотя бы один вариант идёт вперёд без падения —");
        Line("анимация достижима, и сеть должна её просто выучить.");
        Line("Если все падают — анимация НЕ достижима с текущими мышцами,");
        Line("и обучение бесполезно: надо менять силу/пределы/массы.");

        Finish();
    }

    static (float fwd, float minH, float liftL, float liftR, float stepL, float stepR, float fell)
        Probe(RoxyGait gait, float slow)
    {
        // прогрев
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
        Vector3 start = rig.pelvis.position;

        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        float minFlY = 999f, maxFlY = -999f, minFrY = 999f, maxFrY = -999f;
        float minFlZ = 999f, maxFlZ = -999f, minFrZ = 999f, maxFrZ = -999f;
        float minH = h0, fell = -1f;
        float phase = 0f;
        const float DT = 1f / 60f;

        for (int i = 0; i < 1200; i++)
        {
            phase += DT / slow;
            float phi = Mathf.Repeat(phase / gait.Duration, 1f);

            // ПОДАЁМ УГЛЫ ИЗ КЛИПА НАПРЯМУЮ — БЕЗ СЕТИ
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
            minH = Mathf.Min(minH, h);
            if (fell < 0f && h < h0 * 0.70f) fell = i * DT;

            if (fl != null)
            {
                minFlY = Mathf.Min(minFlY, fl.position.y); maxFlY = Mathf.Max(maxFlY, fl.position.y);
                float z = fl.position.z - start.z;
                minFlZ = Mathf.Min(minFlZ, z); maxFlZ = Mathf.Max(maxFlZ, z);
            }
            if (fr != null)
            {
                minFrY = Mathf.Min(minFrY, fr.position.y); maxFrY = Mathf.Max(maxFrY, fr.position.y);
                float z = fr.position.z - start.z;
                minFrZ = Mathf.Min(minFrZ, z); maxFrZ = Mathf.Max(maxFrZ, z);
            }
        }

        float fwd = Vector3.Dot(rig.pelvis.position - start, Vector3.forward);
        return (fwd, 100f * minH / Mathf.Max(0.01f, h0),
                (maxFlY - minFlY) * 100f, (maxFrY - minFrY) * 100f,
                (maxFlZ - minFlZ) * 100f, (maxFrZ - minFrZ) * 100f, fell);
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}