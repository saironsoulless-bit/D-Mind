using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р’Р«РќРћРЎ РЎРўРћРџР«: РїРѕСЏРІРёР»СЃСЏ Р»Рё С€Р°Рі РїРѕСЃР»Рµ РїРµСЂРµРІРѕРґР° РєР»РёРїР° РІ secondary.
///
/// Р—РђРњР•Р  (clip_reach): primary Р±РµРґСЂР° Р’Р•Р РўРРљРђР›Р¬РќРђ вЂ” РєСЂСѓС‚РёС‚ РЅРѕСЃРѕРє.
/// secondary Р“РћР РР—РћРќРўРђР›Р¬РќРђ вЂ” РІС‹РЅРѕСЃРёС‚ РЅРѕРіСѓ РІРїРµСЂС‘Рґ.
///
/// РўРµРїРµСЂСЊ РєР»РёРї РїРѕРґР°С‘С‚СЃСЏ РІ secondary, Р° СЃРµС‚СЊ РІ primary (РєР°Рє РѕР±СѓС‡РµРЅР°).
/// РџСЂРѕРІРµСЂСЏРµРј: РІС‹РЅРѕСЃРёС‚СЃСЏ Р»Рё СЃС‚РѕРїР° РІРїРµСЂС‘Рґ Рё РЅР°СЃРєРѕР»СЊРєРѕ.
/// </summary>
public static class RoxyFootStep
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/foot_step.log";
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

    [MenuItem("Roxy/Р’С‹РЅРѕСЃ СЃС‚РѕРїС‹")]
    public static void Run()
    {
        R.Clear();
        Line($"# Р’Р«РќРћРЎ РЎРўРћРџР«  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        float gain = 0.06f;
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-roxyGain")
                float.TryParse(args[i + 1], NumberStyles.Float,
                    CultureInfo.InvariantCulture, out gain);

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("РЅРµС‚ СЌС‚Р°Р»РѕРЅР°"); Finish(); return; }

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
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

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Vector3 start = rig.pelvis.position;

        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");

        Line($"gain={gain:F3}, h0={h0:F3}");
        Line("");
        Line($"{"t",4} | {"С‚Р°Р·%",5} | {"РІРїРµСЂС‘Рґ",8} | {"РЅР°РєР»",6} | {"Р› Z",7} | {"Р› Y",7} | {"Рџ Z",7} | {"Рџ Y",7}");
        Line("-----|-------|----------|--------|---------|---------|---------|--------");

        cord.clipBaseAngle = new System.Collections.Generic.Dictionary<string, float>();
        cord.active = true;
        float phase = 0f, minH = h0;
        const float DT = 1f / 60f;
        float maxFlZ = -999f, minFlZ = 999f, maxFrZ = -999f, minFrZ = 999f;

        for (int i = 0; i < 300; i++)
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
            minH = Mathf.Min(minH, h);

            float flZ = fl.position.z - start.z;
            float frZ = fr.position.z - start.z;
            minFlZ = Mathf.Min(minFlZ, flZ); maxFlZ = Mathf.Max(maxFlZ, flZ);
            minFrZ = Mathf.Min(minFrZ, frZ); maxFrZ = Mathf.Max(maxFrZ, frZ);

            if (i % 6 == 0)
                Line($"{i * DT,4:F1} | {100f * h / h0,5:F0} | " +
                     $"{Vector3.Dot(rig.pelvis.position - start, Vector3.forward) * 100,8:F1} | " +
                     $"{body.tiltFwdDeg,6:F1} | {flZ * 100,7:F1} | {fl.position.y,7:F3} | " +
                     $"{frZ * 100,7:F1} | {fr.position.y,7:F3}");
        }

        Line("");
        Line("=== Р’Р«РќРћРЎ РЎРўРћРџ ===");
        Line($"  Р›Р•Р’РђРЇ:  {minFlZ * 100:F1} .. {maxFlZ * 100:F1} СЃРј (СЂР°Р·РјР°С… {(maxFlZ - minFlZ) * 100:F1})");
        Line($"  РџР РђР’РђРЇ: {minFrZ * 100:F1} .. {maxFrZ * 100:F1} СЃРј (СЂР°Р·РјР°С… {(maxFrZ - minFrZ) * 100:F1})");
        Line($"  РІС‹СЃРѕС‚Р° РјРёРЅ: {100f * minH / h0:F0}%");
        Line($"  Р­РўРђР›РћРќ: СЂР°Р·РјР°С… 28-34 СЃРј");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}