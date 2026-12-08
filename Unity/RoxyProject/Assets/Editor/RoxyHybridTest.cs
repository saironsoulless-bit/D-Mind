using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р Р•РЁРђР®Р©РР™ Р—РђРњР•Р : РќРћР“Р РР— РљР›РРџРђ + РўРћР РЎ РћРў РЎР•РўР.
///
/// Р—РђРњР•Р  (feasibility): РєР»РёРї СЃР°Рј РїРѕ СЃРµР±Рµ РїР°РґР°РµС‚ РЅР° 0.4 СЃ, РїСЂРё Р»СЋР±РѕР№ СЃРёР»Рµ
/// Рё Р»СЋР±РѕР№ СЃРєРѕСЂРѕСЃС‚Рё. Р‘Р°Р»Р°РЅСЃРёСЂРѕРІС‰РёРє С‚РѕР¶Рµ РїР°РґР°РµС‚ (1.5 СЃ).
/// РќРћ СЃРµС‚СЊ РґРµСЂР¶РёС‚ СЃС‚РѕР№РєСѓ 20 СЃРµРєСѓРЅРґ РїСЂРё 99% РІС‹СЃРѕС‚С‹.
///
/// Р—РЅР°С‡РёС‚ РїСЂР°РІРёР»СЊРЅР°СЏ Р°СЂС…РёС‚РµРєС‚СѓСЂР°: РЎР•РўР¬ Р”Р•Р Р–РРў РўРћР РЎ Р Р РђР’РќРћР’Р•РЎРР•
/// (РѕРЅР° СЌС‚Рѕ СѓР¶Рµ СѓРјРµРµС‚), Р° РќРћР“Р РїРѕР»СѓС‡Р°СЋС‚ СѓРіР»С‹ РёР· РєР»РёРїР°.
///
/// РџСЂРѕРІРµСЂСЏРµРј СЂРѕРІРЅРѕ СЌС‚Рѕ:
///   вЂў С‚РѕСЂСЃ (Spine, Chest, Neck, Head, Shoulders) вЂ” РѕС‚ РЎР•РўР
///   вЂў РЅРѕРіРё (Legs, Knees, Feet) вЂ” РёР· РљР›РРџРђ
///
/// Р•СЃР»Рё РїРѕР№РґС‘С‚ вЂ” Р·РЅР°С‡РёС‚ С…РѕРґСЊР±Р° РґРѕСЃС‚РёР¶РёРјР°, Рё РѕСЃС‚Р°С‘С‚СЃСЏ РѕР±СѓС‡РёС‚СЊ СЃРµС‚СЊ
/// РґРІРёРіР°С‚СЊ РЅРѕРіР°РјРё РІРјРµСЃС‚Рѕ РєР»РёРїР°.
/// </summary>
public static class RoxyHybridTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hybrid.log";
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

    [MenuItem("Roxy/Р“РёР±СЂРёРґ: РЅРѕРіРё РёР· РєР»РёРїР° + С‚РѕСЂСЃ РѕС‚ СЃРµС‚Рё")]
    public static void Run()
    {
        R.Clear();
        Line($"# Р“РР‘Р РР”  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("РЅРµС‚ СЌС‚Р°Р»РѕРЅР°"); Finish(); return; }

        foreach (var (label, slow, gain) in new[] {
            ("РєР»РёРї 3x + РєРѕСЂСЂРµРєС†РёСЏ 0.0", 3f, 0.0f),
            ("РєР»РёРї 3x + РєРѕСЂСЂРµРєС†РёСЏ 0.15", 3f, 0.15f),
            ("РєР»РёРї 3x + РєРѕСЂСЂРµРєС†РёСЏ 0.35", 3f, 0.35f),
            ("РєР»РёРї 3x + РєРѕСЂСЂРµРєС†РёСЏ 0.60", 3f, 0.60f),
            ("РєР»РёРї 3x + РєРѕСЂСЂРµРєС†РёСЏ 1.0", 3f, 1.0f) })
        {
            var r = Probe(gait, slow, gain > 0f, gain);
            Line($"--- {label} ---");
            Line($"  РІРїРµСЂС‘Рґ:       {r.fwd:F2} Рј");
            Line($"  РІС‹СЃРѕС‚Р° РјРёРЅ:   {r.minH:F0}%");
            Line($"  РІС‹РЅРѕСЃР»РёРІРѕСЃС‚СЊ: {r.alive:F1} СЃ РёР· 20");
            Line($"  РїРѕРґСЉС‘Рј СЃС‚РѕРї:  Р›{r.liftL:F1} Рџ{r.liftR:F1} СЃРј");
            Line($"  РІС‹РЅРѕСЃ СЃС‚РѕРї:   Р›{r.stepL:F1} Рџ{r.stepR:F1} СЃРј");
            Line($"  С€Р°Рі: {(r.liftL > 3f || r.liftR > 3f ? "СЃС‚РѕРїР° РѕС‚СЂС‹РІР°РµС‚СЃСЏ" : "СЃС‚РѕРїР° РЅР° РїРѕР»Сѓ")}");
            Line("");
        }

        Line("=== Р’Р«Р’РћР” ===");
        Line("Р•СЃР»Рё РІР°СЂРёР°РЅС‚ 2/3/4 РёРґС‘С‚ РІРїРµСЂС‘Рґ Рё РґРµСЂР¶РёС‚ РІС‹СЃРѕС‚Сѓ >70% вЂ”");
        Line("РҐРћР”Р¬Р‘Рђ Р”РћРЎРўРР–РРњРђ: СЃРµС‚СЊ РґРµСЂР¶РёС‚ С‚РѕСЂСЃ, РЅРѕРіРё РёРґСѓС‚ РїРѕ РєР»РёРїСѓ.");
        Line("РўРѕРіРґР° РѕСЃС‚Р°С‘С‚СЃСЏ РѕР±СѓС‡РёС‚СЊ СЃРµС‚СЊ РґРІРёРіР°С‚СЊ РЅРѕРіР°РјРё РІРјРµСЃС‚Рѕ РєР»РёРїР°.");

        Finish();
    }

    static (float fwd, float minH, float alive, float liftL, float liftR, float stepL, float stepR)
        Probe(RoxyGait gait, float slow, bool clipLegs, float gain = 0.35f)
    {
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
        // НЕ ДУБЛИРОВАТЬ ФИЗИКУ: FixedUpdate в RoxyBalance тоже зовёт Step().
        // ЗАМЕР (diff_probe): без этого флага разброс был 2.2/2.7/4.4 с.
        body.externalStep = true;
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = AllJoints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit();
        cord.LoadBrain();
        cord.clipCorrectionGain = gain;

        // РЎР•РўР¬ РўР РћР“РђР•Рў Р’РЎРЃ, РќРћ РљР›РРџ Р”РђРЃРў Р‘РђР—РЈ.
        // Р—Р°РјРµСЂ: РёСЃРєР»СЋС‡РµРЅРёРµ РЅРѕРі -> РїР°РґРµРЅРёРµ 0.4 СЃ (СЃРµС‚СЊ РЅСѓР¶РЅР° РґР»СЏ Р±Р°Р»Р°РЅСЃР°).
        // РџРµСЂРµР·Р°РїРёСЃСЊ -> С€Р°Рі РµСЃС‚СЊ, РЅРѕ РїР°РґРµРЅРёРµ 2.4 СЃ (РєРѕРЅС„Р»РёРєС‚).
        // РЎР»РѕР¶РµРЅРёРµ: РєР»РёРї Р±Р°Р·Р° + СЃРµС‚СЊ РєРѕСЂСЂРµРєС†РёСЏ 0.35.

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line($"  СЂР°Р·РјРµСЂРЅРѕСЃС‚СЊ: {(cord.brain != null ? cord.brain.nIn : -1)} vs {cord.SensorCount}");
            return default;
        }

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Vector3 start = rig.pelvis.position;

        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        float minFlY = 999f, maxFlY = -999f, minFrY = 999f, maxFrY = -999f;
        float minFlZ = 999f, maxFlZ = -999f, minFrZ = 999f, maxFrZ = -999f;
        float minH = h0, alive = 0f;
        float phase = 0f;
        const float DT = 1f / 60f;

        cord.active = true;

        for (int i = 0; i < 1200; i++)
        {
            if (clipLegs && slow > 0f)
            {
                phase += DT / slow;
                float phi = Mathf.Repeat(phase / gait.Duration, 1f);
                gait.Sample(phi * gait.Duration, out var ang);
                if (ang != null)
                {
                    // Р‘РђР—Рђ РћРў РљР›РРџРђ вЂ” СЃРµС‚СЊ РґРѕР±Р°РІРёС‚ РєРѕСЂСЂРµРєС†РёСЋ РїРѕРІРµСЂС…
                    if (cord.clipBaseAngle == null)
                        cord.clipBaseAngle = new System.Collections.Generic.Dictionary<string, float>();
                    for (int k = 0; k < LegJoints.Length; k++)
                    {
                        int col = gait.IndexOf(LegJoints[k]);
                        if (col < 0 || col >= ang.Length) continue;
                        cord.clipBaseAngle[LegJoints[k]] = ang[col];
                    }
                }
            }

            // СЃРµС‚СЊ РґСѓРјР°РµС‚ РџРћРЎР›Р• РїРѕРґР°С‡Рё РєР»РёРїР° вЂ” РѕРЅР° РјРѕР¶РµС‚ РїРѕРїСЂР°РІРёС‚СЊ
            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            float h = rig.pelvis.position.y;
            minH = Mathf.Min(minH, h);
            if (h > h0 * 0.70f) alive = i * DT;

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
                100f * minH / Mathf.Max(0.01f, h0), alive,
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