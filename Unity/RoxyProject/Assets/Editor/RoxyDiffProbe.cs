using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РџРћР§Р•РњРЈ РўР®РќР•Р  Р”РђРЃРў 9.7 РЎ, Рђ РўР•РЎРў 2.2 РЎ РџР Р РћР”РќРРҐ РџРђР РђРњР•РўР РђРҐ.
///
/// РћР±Р° Р·Р°РїСѓСЃРєР°СЋС‚СЃСЏ РІ batchmode, РѕР±Р° РґРµР»Р°СЋС‚ PrepareStance, РѕР±Р° РєСЂСѓС‚СЏС‚
/// 900 С€Р°РіРѕРІ. РќРѕ СЂРµР·СѓР»СЊС‚Р°С‚С‹ СЂР°Р·РЅС‹Рµ. Р—РЅР°С‡РёС‚ РµСЃС‚СЊ СЃРєСЂС‹С‚Р°СЏ СЂР°Р·РЅРёС†Р°.
///
/// Р­РўРћРў РўР•РЎРў Р—РђРџРЈРЎРљРђР•Рў РћР‘Рђ Р’РђР РРђРќРўРђ Р’ РћР”РќРћРњ РџР РћР¦Р•РЎРЎР• РџРћР”Р РЇР” Рё РїРµС‡Р°С‚Р°РµС‚
/// РїРѕС€Р°РіРѕРІРѕ: РІС‹СЃРѕС‚Сѓ, РІСЂРµРјСЏ РїР°РґРµРЅРёСЏ. РўР°Рє РІРёРґРЅРѕ, РіРґРµ РёРјРµРЅРЅРѕ СЂР°СЃС…РѕРґРёС‚СЃСЏ.
///
/// Р“РёРїРѕС‚РµР·Р°: СЃРѕСЃС‚РѕСЏРЅРёРµ РћРЎРўРђРЃРўРЎРЇ РѕС‚ РїСЂРµРґС‹РґСѓС‰РµРіРѕ РїСЂРѕРіРѕРЅР° РІ С‚РѕРј Р¶Рµ РїСЂРѕС†РµСЃСЃРµ
/// (СЃС‚Р°С‚РёС‡РµСЃРєРёРµ РїРѕР»СЏ СЃРїРёРЅРЅРѕРіРѕ РјРѕР·РіР°, РєСЌС€ РјС‹С€С†, РїСЂРµРґРµР»С‹).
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

    [MenuItem("Roxy/Р”РёР°РіРЅРѕСЃС‚РёРєР° СЂР°СЃС…РѕР¶РґРµРЅРёСЏ")]
    public static void Run()
    {
        R.Clear();
        Line($"# Р”РРђР“РќРћРЎРўРРљРђ Р РђРЎРҐРћР–Р”Р•РќРРЇ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("РЅРµС‚ СЌС‚Р°Р»РѕРЅР°"); Finish(); return; }

        const float gain = 0.3872f;
        const float comZ = 0.0860f;

        // РџР РћР“РћРќ 1
        Line("=== РџР РћР“РћРќ 1 ===");
        var r1 = Run(gait, gain, comZ, "1");
        Line($"  РёС‚РѕРі: {r1}");
        Line("");

        Line("=== РџР РћР“РћРќ 2 ===");
        var r2 = Run(gait, gain, comZ, "2");
        Line($"  РёС‚РѕРі: {r2}");
        Line("");
        Line("=== РџР РћР“РћРќ 3 ===");
        var r3 = Run(gait, gain, comZ, "3");
        Line($"  РёС‚РѕРі: {r3}");
        Line("");
        Line("=== Р’Р«Р’РћР” ===");
        Line($"  РїСЂРѕРіРѕРЅ 1: {r1.alive:F2} СЃ");
        Line($"  РїСЂРѕРіРѕРЅ 2: {r2.alive:F2} СЃ");
        Line($"  РїСЂРѕРіРѕРЅ 3: {r3.alive:F2} СЃ");
        float d12 = Mathf.Abs(r1.alive - r2.alive), d23 = Mathf.Abs(r2.alive - r3.alive);
        if (d12 > 0.2f || d23 > 0.2f) Line($"  Р РђР—Р‘Р РћРЎ РћРЎРўРђР›РЎРЇ: {d12:F2} / {d23:F2} СЃ");
        else Line("  Р РђР—Р‘Р РћРЎРђ РќР•Рў вЂ” РѕР±РЅСѓР»РµРЅРёРµ СЃРєРѕСЂРѕСЃС‚РµР№ РїРѕРјРѕРіР»Рѕ!");

        Finish();
    }

    struct Res
    {
        public float alive, fwd, step, lift;
        public override string ToString() =>
            $"t={alive:F1}СЃ fwd={fwd:F2}Рј РІС‹РЅРѕСЃ={step:F0}СЃРј РїРѕРґСЉС‘Рј={lift:F0}СЃРј";
    }

    static Res Run(RoxyGait gait, float gain, float comZ, string tag)
    {
        // РџРћР›РќР«Р™ РЎР‘Р РћРЎ Р¤РР—РРљР РџР•Р Р•Р” РџР РћР“РћРќРћРњ.
        // Р—РђРњР•Р  (diff_probe): 2.2 -> 2.7 -> 4.4 СЃ РїСЂРё РћР”РќРћРњ РєРѕРґРµ.
        // Р—РЅР°С‡РёС‚ Unity Physics РЅР°РєР°РїР»РёРІР°РµС‚ СЃРѕСЃС‚РѕСЏРЅРёРµ РјРµР¶РґСѓ РїСЂРѕРіРѕРЅР°РјРё.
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
        body.comTargetOffset = new Vector3(0f, 0f, comZ);

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line($"  [{tag}] Р РђР—РњР•Р РќРћРЎРўР¬: {(cord.brain != null ? cord.brain.nIn : -1)} vs {cord.SensorCount}");
            return default;
        }

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Line($"  [{tag}] h0 = {h0:F3} Рј, СЃРµРЅСЃРѕСЂРѕРІ {cord.SensorCount}");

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
                Line($"  [{tag}] РџРђР”Р•РќРР• РЅР° {i * DT:F2} СЃ (РІС‹СЃРѕС‚Р° {100f * h / h0:F0}%)");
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