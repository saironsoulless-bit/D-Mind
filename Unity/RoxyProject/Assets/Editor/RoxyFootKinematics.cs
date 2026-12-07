using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЗИЦИИ СТОП ЧЕРЕЗ КИНЕМАТИКУ (forward kinematics).
///
/// ПОЧЕМУ НЕ СЭМПЛИРОВАНИЕ: попытка SampleAnimationClip дала ВСЕ НУЛИ —
/// клип H_Walking.anim привязан к своему скелету, а я подставил первый
/// попавшийся FBX («jump»), у которого другие имена/иерархия.
///
/// КИНЕМАТИКА НАДЁЖНЕЕ: у нас уже есть углы суставов в CSV (измеренные
/// напрямую из кривых клипа), и есть длины костей из сцены. Значит
/// положение стопы относительно таза считается по формуле:
///
///   бедро: от таза вниз, длина L1, угол θ1 (вперёд)
///   голень: от колена вниз, длина L2, угол θ2 (сгибание)
///
///   вынос вперёд  z = L1·sin(θ1) + L2·sin(θ1+θ2)
///   высота вниз   y = L1·cos(θ1) + L2·cos(θ1+θ2)
///
/// Это и есть end-effector: то, что должно совпадать у сети и у клипа.
/// </summary>
public static class RoxyFootKinematics
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string InCsv = "C:/SAIRON/Roxy/Motion/H_Walking.csv";
    const string OutCsv = "C:/SAIRON/Roxy/Motion/H_Walking_feet.csv";
    const string OutLog = "C:/SAIRON/Roxy/Docs/foot_kinematics.log";

    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Позиции стоп через кинематику")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОЗИЦИИ СТОП ЧЕРЕЗ КИНЕМАТИКУ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // длины костей из сцены
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        var hips = Find(root, "Hips");
        var legL = Find(root, "Left leg");
        var kneeL = Find(root, "Left Knee");
        var footL = Find(root, "Left Foot");

        float L1 = Vector3.Distance(hips.position, kneeL.position);
        float L2 = Vector3.Distance(kneeL.position, footL.position);

        Line($"длина бедра (таз->колено): {L1:F3} м");
        Line($"длина голени (колено->стопа): {L2:F3} м");
        Line($"общая нога: {L1 + L2:F3} м");
        Line("");

        // читаем углы из CSV
        if (!File.Exists(InCsv)) { Line($"НЕТ ФАЙЛА {InCsv}"); Finish(); return; }

        var lines = File.ReadAllLines(InCsv);
        if (lines.Length < 2) { Line("CSV пустой"); Finish(); return; }

        var head = lines[0].Split(';');
        int iTime = Array.IndexOf(head, "time");
        int iLegL = Array.IndexOf(head, "Left leg_ang");
        int iLegR = Array.IndexOf(head, "Right leg_ang");
        int iKneeL = Array.IndexOf(head, "Left Knee_ang");
        int iKneeR = Array.IndexOf(head, "Right Knee_ang");

        Line($"колонки: time={iTime}, LeftLeg={iLegL}, LeftKnee={iKneeL}, " +
             $"RightLeg={iLegR}, RightKnee={iKneeR}");

        if (iLegL < 0 || iKneeL < 0) { Line("нет нужных колонок"); Finish(); return; }

        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("frame;time;footL_fwd;footL_down;footR_fwd;footR_down");

        float minFwdL = 999f, maxFwdL = -999f, minUpL = 999f, maxUpL = -999f;
        float minFwdR = 999f, maxFwdR = -999f, minUpR = 999f, maxUpR = -999f;

        for (int i = 1; i < lines.Length; i++)
        {
            var p = lines[i].Split(';');
            if (p.Length <= Mathf.Max(iLegL, iKneeL)) continue;

            float t = float.Parse(p[iTime], inv);
            float th1L = float.Parse(p[iLegL], inv) * Mathf.Deg2Rad;
            float th2L = float.Parse(p[iKneeL], inv) * Mathf.Deg2Rad;
            float th1R = iLegR >= 0 ? float.Parse(p[iLegR], inv) * Mathf.Deg2Rad : 0f;
            float th2R = iKneeR >= 0 ? float.Parse(p[iKneeR], inv) * Mathf.Deg2Rad : 0f;

            // FK: стопа относительно таза
            float fwdL = L1 * Mathf.Sin(th1L) + L2 * Mathf.Sin(th1L + th2L);
            float downL = L1 * Mathf.Cos(th1L) + L2 * Mathf.Cos(th1L + th2L);
            float fwdR = L1 * Mathf.Sin(th1R) + L2 * Mathf.Sin(th1R + th2R);
            float downR = L1 * Mathf.Cos(th1R) + L2 * Mathf.Cos(th1R + th2R);

            sb.AppendLine(string.Format(inv, "{0};{1:F4};{2:F4};{3:F4};{4:F4};{5:F4}",
                i - 1, t, fwdL, downL, fwdR, downR));

            minFwdL = Mathf.Min(minFwdL, fwdL); maxFwdL = Mathf.Max(maxFwdL, fwdL);
            minUpL = Mathf.Min(minUpL, downL); maxUpL = Mathf.Max(maxUpL, downL);
            minFwdR = Mathf.Min(minFwdR, fwdR); maxFwdR = Mathf.Max(maxFwdR, fwdR);
            minUpR = Mathf.Min(minUpR, downR); maxUpR = Mathf.Max(maxUpR, downR);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutCsv));
        File.WriteAllText(OutCsv, sb.ToString());
        Line($"сохранено: {OutCsv}");
        Line("");

        Line("=== РАЗМАХ СТОП В КЛИПЕ (эталон для end-effector) ===");
        Line($"  ЛЕВАЯ:  вперёд-назад {(maxFwdL - minFwdL) * 100:F1} см, " +
             $"вверх-вниз {(maxUpL - minUpL) * 100:F1} см");
        Line($"  ПРАВАЯ: вперёд-назад {(maxFwdR - minFwdR) * 100:F1} см, " +
             $"вверх-вниз {(maxUpR - minUpR) * 100:F1} см");
        Line("");
        Line($"  ЛЕВАЯ вынос: {minFwdL * 100:F1} .. {maxFwdL * 100:F1} см от таза");
        Line($"  ПРАВАЯ вынос: {minFwdR * 100:F1} .. {maxFwdR * 100:F1} см от таза");
        Line("");
        Line("ЕСЛИ РАЗМАХ < 10 см — в клипе нет настоящего шага (стопа не выносится),");
        Line("и end-effector reward не поможет: эталон сам стоит на месте.");

        Finish();
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}