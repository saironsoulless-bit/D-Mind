using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р РђРЎРџР Р•Р”Р•Р›Р•РќРРЇ comError Рё sumSq РќРђ РўР•РљРЈР©Р•Р™ РЎРўРћР™РљР•.
///
/// Р—Р°С‡РµРј: РїРµСЂРµРґ РґРѕР±Р°РІР»РµРЅРёРµРј РЅРѕРІС‹С… РЅР°РіСЂР°Рґ (С€Р°Рі, РјСЏС‡) РЅР°РґРѕ Р·РЅР°С‚СЊ, РІ РєР°РєРѕРј
/// РґРёР°РїР°Р·РѕРЅРµ Р¶РёРІСѓС‚ СЃС‚Р°СЂС‹Рµ, С‡С‚РѕР±С‹ РЅРѕРІР°СЏ РЅР°РіСЂР°РґР° РЅРµ Р·Р°РіР»СѓС€РёР»Р° Р±РѕРЅСѓСЃ Р·Р° Р¦Рњ.
///
/// РЎРЅРёРјР°РµРј РЅР° СЂР°Р±РѕС‡РµРј РјРѕР·РіРµ РІ СЂРµР¶РёРјРµ РёРЅС„РµСЂРµРЅСЃР° (РЅРµ РѕР±СѓС‡РµРЅРёСЏ), 60 СЃРµРєСѓРЅРґ:
///   вЂў comError вЂ” СЂР°СЃСЃС‚РѕСЏРЅРёРµ РѕС‚ РїСЂРѕРµРєС†РёРё Р¦Рњ РґРѕ СЃРµСЂРµРґРёРЅС‹ СЃС‚РѕРї;
///   вЂў sumSq    вЂ” СЃСѓРјРјР° РєРІР°РґСЂР°С‚РѕРІ СѓРіР»РѕРІС‹С… СЃРєРѕСЂРѕСЃС‚РµР№ РІСЃРµС… С‚РµР»;
///   вЂў comBonus = 0.30 * exp(-15 * comError);
///   вЂў quietPenalty = -0.005 * sumSq;
///   вЂў РѕС‚РЅРѕС€РµРЅРёРµ |quietPenalty| / comBonus.
///
/// РЎС‡РёС‚Р°РµРј РјРµРґРёР°РЅСѓ, 90-Р№ РїРµСЂС†РµРЅС‚РёР»СЊ, РјР°РєСЃРёРјСѓРј. РџРѕ РЅРёРј РІРёРґРЅРѕ, Р°РґРµРєРІР°С‚РµРЅ Р»Рё
/// РєРѕСЌС„С„РёС†РёРµРЅС‚ 15 Рё РЅРµ РґСѓС€РёС‚ Р»Рё С€С‚СЂР°С„ Р·Р° РґСЂРѕР¶СЊ.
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

    [MenuItem("Roxy/Р Р°СЃРїСЂРµРґРµР»РµРЅРёСЏ comError Рё sumSq")]
    public static void Run()
    {
        R.Clear();
        Line($"# Р РђРЎРџР Р•Р”Р•Р›Р•РќРРЇ comError Р sumSq  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        // НЕ ДУБЛИРОВАТЬ ФИЗИКУ: FixedUpdate в RoxyBalance тоже зовёт Step().
        // ЗАМЕР (diff_probe): без этого флага разброс был 2.2/2.7/4.4 с.
        body.externalStep = true;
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

        const int STEPS = 3600;   // 60 СЃРµРєСѓРЅРґ

        for (int i = 0; i < STEPS; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            if (i < 60) continue;   // РїСЂРѕРіСЂРµРІ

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

        Report(Line, "comError (Рј)", comErrs);
        Report(Line, "sumSq (СЂР°РґВІ/СЃВІ)", sumSqs);
        Report(Line, "comBonus", comBonuses);
        Report(Line, "quietPenalty", penalties);

        float medCom = Median(comErrs);
        float medBonus = Median(comBonuses);
        float medPen = Mathf.Abs(Median(penalties));
        float ratioMed = medBonus > 1e-6f ? medPen / medBonus : 0f;
        float ratioP90 = Percentile(penalties.Select(Mathf.Abs).ToList(), 0.9f) / Mathf.Max(1e-6f, Percentile(comBonuses, 0.1f));

        Line("");
        Line("=== Р’Р•Р Р”РРљРў РџРћ РљРћР­Р¤Р¤РР¦РР•РќРўРђРњ ===");
        Line($"  РјРµРґРёР°РЅР° comError: {medCom * 100:F2} СЃРј");
        Line($"  exp(-15 * РјРµРґРёР°РЅР°) = {Mathf.Exp(-15f * medCom):F3}");
        Line($"  Р±РѕРЅСѓСЃ РїСЂРё РјРµРґРёР°РЅРµ: {medBonus:F3}");

        // РїРѕРґРѕР±СЂР°С‚СЊ k С‚Р°Рє, С‡С‚РѕР±С‹ exp(-k*median) = 0.6
        float kIdeal = medCom > 1e-5f ? -Mathf.Log(0.6f) / medCom : 15f;
        Line($"  РґР»СЏ exp(-k*РјРµРґРёР°РЅР°)=0.6 РЅСѓР¶РЅРѕ k = {kIdeal:F1} (СЃРµР№С‡Р°СЃ 15)");

        Line("");
        Line($"  РјРµРґРёР°РЅР° |quietPenalty| / comBonus: {ratioMed * 100:F1}%");
        Line($"  РїРѕ 90-РјСѓ РїРµСЂС†РµРЅС‚РёР»СЋ: {ratioP90 * 100:F1}%");
        Line("  (СЂР°Р±РѕС‡РёР№ РєРѕСЂРёРґРѕСЂ 1-13%)");

        Line("");
        if (ratioMed > 0.13f)
            Line("  Р’РќРРњРђРќРР•: С€С‚СЂР°С„ Р·Р° РґСЂРѕР¶СЊ РґСѓС€РёС‚ РґРІРёР¶РµРЅРёРµ вЂ” РїСЂРё РґРѕР±Р°РІР»РµРЅРёРё С€Р°РіР°");
        else if (ratioMed < 0.01f)
            Line("  Р’РќРРњРђРќРР•: С€С‚СЂР°С„ Р·Р° РґСЂРѕР¶СЊ СЃР»РёС€РєРѕРј СЃР»Р°Р± вЂ” РІРѕР·РјРѕР¶РЅР° РґСЂРѕР¶СЊ");
        else
            Line("  С€С‚СЂР°С„ РІ СЂР°Р±РѕС‡РµРј РєРѕСЂРёРґРѕСЂРµ, РјРѕР¶РЅРѕ РґРѕР±Р°РІР»СЏС‚СЊ РјСЏС‡");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        File.WriteAllText(OutCsv, csv.ToString());
        EditorApplication.Exit(0);
    }

    static void Report(Action<string> Line, string name, List<float> v)
    {
        if (v.Count == 0) return;
        Line($"{name,-18}: РјРµРґРёР°РЅР° {Median(v):F4}, СЃСЂРµРґРЅРµРµ {v.Average():F4}, " +
             $"90% {Percentile(v, 0.9f):F4}, РјР°РєСЃ {v.Max():F4}");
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