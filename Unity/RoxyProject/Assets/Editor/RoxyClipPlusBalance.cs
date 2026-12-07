using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РЕШАЮЩИЙ ЗАМЕР: КЛИП + БАЛАНСИРОВЩИК.
///
/// ЗАМЕР (feasibility): клип сам по себе падает на 0.4 с при любой силе
/// мышц и любой скорости. Но это ОЖИДАЕМО: клип — это «ходьба на месте»,
/// в нём НЕТ балансировки. Живой человек тоже упадёт, если будет просто
/// махать ногами по программе.
///
/// Значит вопрос не «достижим ли клип», а «достижим ли клип ВМЕСТЕ
/// с балансом». Проверяем: подаём углы из клипа, а RoxyBalance
/// корректирует голеностоп и бёдра для равновесия.
///
/// Если так она ПОЙДЁТ — значит ходьба физически возможна, и сеть должна
/// выучить ровно эту комбинацию: клип + баланс.
/// Если УПАДЁТ — дело в геометрии (ноги/стопы/пределы), а не в управлении.
/// </summary>
public static class RoxyClipPlusBalance
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/clip_balance.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
        "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/Клип плюс балансировщик")]
    public static void Run()
    {
        R.Clear();
        Line($"# КЛИП + БАЛАНСИРОВЩИК  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("нет эталона"); Finish(); return; }

        // ТРИ ВАРИАНТА
        foreach (var (label, useBalance, useClip) in new[] {
            ("1) только клип", false, true),
            ("2) только баланс", true, false),
            ("3) клип + баланс", true, true) })
        {
            var r = Probe(gait, useBalance, useClip);
            Line($"--- {label} ---");
            Line($"  вперёд:      {r.fwd:F2} м");
            Line($"  высота мин:  {r.minH:F0}%");
            Line($"  выносливость:{r.time:F1} с из 20");
            Line($"  подъём стоп: Л{r.liftL:F1} П{r.liftR:F1} см");
            Line($"  вынос стоп:  Л{r.stepL:F1} П{r.stepR:F1} см");
            Line("");
        }

        Line("=== ВЫВОД ===");
        Line("Если 'клип + баланс' идёт вперёд и не падает —");
        Line("ходьба ФИЗИЧЕСКИ ВОЗМОЖНА, и сеть должна выучить эту комбинацию.");

        Finish();
    }

    static (float fwd, float minH, float time, float liftL, float liftR, float stepL, float stepR)
        Probe(RoxyGait gait, bool useBalance, bool useClip)
    {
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

        body.enabledBalance = useBalance;
        body.ResetState();

        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        float minFlY = 999f, maxFlY = -999f, minFrY = 999f, maxFrY = -999f;
        float minFlZ = 999f, maxFlZ = -999f, minFrZ = 999f, maxFrZ = -999f;
        float minH = h0;
        float phase = 0f, aliveTime = 0f;
        const float DT = 1f / 60f;

        for (int i = 0; i < 1200; i++)
        {
            if (useClip)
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
            }

            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            float h = rig.pelvis.position.y;
            minH = Mathf.Min(minH, h);
            if (h > h0 * 0.70f) aliveTime = i * DT;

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

        return (Vector3.Dot(rig.pelvis.position - start, Vector3.forward),
                100f * minH / Mathf.Max(0.01f, h0), aliveTime,
                (maxFlY - minFlY) * 100f, (maxFrY - minFrY) * 100f,
                (maxFlZ - minFlZ) * 100f, (maxFrZ - minFrZ) * 100f);
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}