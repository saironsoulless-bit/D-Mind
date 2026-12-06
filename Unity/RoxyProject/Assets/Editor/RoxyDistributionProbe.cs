using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РАСПРЕДЕЛЕНИЯ comError и sumSq НА ТЕКУЩЕЙ СТОЙКЕ.
///
/// Зачем: перед добавлением новых наград (шаг, мяч) надо знать, в каком
/// диапазоне живут старые, чтобы новая награда не заглушила бонус за ЦМ.
///
/// Снимаем на рабочем мозге в режиме инференса (не обучения), 60 секунд:
///   • comError — расстояние от проекции ЦМ до середины стоп;
///   • sumSq    — сумма квадратов угловых скоростей всех тел;
///   • comBonus = 0.30 * exp(-15 * comError);
///   • quietPenalty = -0.005 * sumSq;
///   • отношение |quietPenalty| / comBonus.
///
/// Считаем медиану, 90-й перцентиль, максимум. По ним видно, адекватен ли
/// коэффициент 15 и не душит ли штраф за дрожь.
/// </summary>
public static class RoxyDistributionProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    const string OutLog = "C:/SAIRON/Roxy/Docs/distributions.log";
    const string OutCsv = "C:/SAIRON/Roxy/Docs/distributions.csv";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Распределения comError и sumSq")]
    public static void Run()
    {
        R.Clear();
        Line($"# РАСПРЕДЕЛЕНИЯ comError И sumSq  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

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
        cord.brainPath = BrainPath;
        cord.EnsureInit();
        cord.LoadBrain();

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

        var comErrs = new List<float>();
        var sumSqs = new List<float>();
        var comBonuses = new List<float>();
        var penalties = new List<float>();
        var csv = new StringBuilder("t,comError,sumSq,comBonus,quietPenalty,ratio\n");

        const int STEPS = 3600;   // 60 секунд

        for (int i = 0; i < STEPS; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            if (i < 60) continue;   // прогрев

            float comErr = body.comError;

            float sumSq = 0f;
            foreach (var rb in rig.bodies)
                if (rb != null) sumSq += rb.angularVelocity.sqrMagnitude;

            float comBonus = 0.30f * Mathf.Exp(-15f * comErr);
            float quietPenalty = -0.005f * sumSq;
            float ratio = comBonus > 1e-6f ? Mathf.Abs(quietPenalty) / comBonus : 0f;

            comErrs.Add(comErr);
            sumSqs.Add(sumSq);
            comBonuses.Add(comBonus);
            penalties.Add(quietPenalty);

            if (i % 6 == 0)
                csv.AppendLine($"{i / 60f:F3},{comErr:F5},{sumSq:F5},{comBonus:F5},{quietPenalty:F5},{ratio:F5}");
        }

        Report(Line, "comError (м)", comErrs);
        Report(Line, "sumSq (рад²/с²)", sumSqs);
        Report(Line, "comBonus", comBonuses);
        Report(Line, "quietPenalty", penalties);

        float medCom = Median(comErrs);
        float medBonus = Median(comBonuses);
        float medPen = Mathf.Abs(Median(penalties));
        float ratioMed = medBonus > 1e-6f ? medPen / medBonus : 0f;
        float ratioP90 = Percentile(penalties.Select(Mathf.Abs).ToList(), 0.9f) / Mathf.Max(1e-6f, Percentile(comBonuses, 0.1f));

        Line("");
        Line("=== ВЕРДИКТ ПО КОЭФФИЦИЕНТАМ ===");
        Line($"  медиана comError: {medCom * 100:F2} см");
        Line($"  exp(-15 * медиана) = {Mathf.Exp(-15f * medCom):F3}");
        Line($"  бонус при медиане: {medBonus:F3}");

        // подобрать k так, чтобы exp(-k*median) = 0.6
        float kIdeal = medCom > 1e-5f ? -Mathf.Log(0.6f) / medCom : 15f;
        Line($"  для exp(-k*медиана)=0.6 нужно k = {kIdeal:F1} (сейчас 15)");

        Line("");
        Line($"  медиана |quietPenalty| / comBonus: {ratioMed * 100:F1}%");
        Line($"  по 90-му перцентилю: {ratioP90 * 100:F1}%");
        Line("  (рабочий коридор 1-13%)");

        Line("");
        if (ratioMed > 0.13f)
            Line("  ВНИМАНИЕ: штраф за дрожь душит движение — при добавлении шага");
        else if (ratioMed < 0.01f)
            Line("  ВНИМАНИЕ: штраф за дрожь слишком слаб — возможна дрожь");
        else
            Line("  штраф в рабочем коридоре, можно добавлять мяч");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        File.WriteAllText(OutCsv, csv.ToString());
        EditorApplication.Exit(0);
    }

    static void Report(Action<string> Line, string name, List<float> v)
    {
        if (v.Count == 0) return;
        Line($"{name,-18}: медиана {Median(v):F4}, среднее {v.Average():F4}, " +
             $"90% {Percentile(v, 0.9f):F4}, макс {v.Max():F4}");
    }

    static float Median(List<float> v)
    {
        if (v.Count == 0) return 0f;
        var s = v.OrderBy(x => x).ToList();
        return s[s.Count / 2];
    }

    static float Percentile(List<float> v, float p)
    {
        if (v.Count == 0) return 0f;
        var s = v.OrderBy(x => x).ToList();
        int idx = Mathf.Clamp(Mathf.RoundToInt(p * (s.Count - 1)), 0, s.Count - 1);
        return s[idx];
    }
}