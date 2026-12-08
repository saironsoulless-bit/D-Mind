using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РџРћР§Р•РњРЈ РџРђР”РђР•Рў РџР Р РљРћР Р Р•РљР¦РР 0.35 вЂ” РҐРћРўРЇ РЁРђР“ Р•РЎРўР¬.
///
/// Р—РђРњР•Р  (hybrid): РєРѕСЂСЂРµРєС†РёСЏ 0.35 РґР°С‘С‚ РІРїРµСЂС‘Рґ 1.10 Рј Рё РІС‹РЅРѕСЃ 34.7 СЃРј
/// (РЅР°СЃС‚РѕСЏС‰РёР№ С€Р°Рі!), РЅРѕ РїР°РґР°РµС‚ РЅР° 3.1 СЃ.
///
/// РЎРјРѕС‚СЂРёРј РџРћРЎР•РљРЈРќР”РќРћ, С‡С‚Рѕ Р»РѕРјР°РµС‚СЃСЏ: РІС‹СЃРѕС‚Р°, РЅР°РєР»РѕРЅ, Р¦Рњ, РєР°РєР°СЏ РЅРѕРіР°
/// РЅР°РіСЂСѓР¶РµРЅР°. Р“РёРїРѕС‚РµР·Р°: РѕРЅР° РЅРµ РїРµСЂРµРЅРѕСЃРёС‚ РІРµСЃ РЅР° РѕРїРѕСЂРЅСѓСЋ РЅРѕРіСѓ, РїРѕСЌС‚РѕРјСѓ
/// РїСЂРё РІС‹РЅРѕСЃРµ РІС‚РѕСЂРѕР№ РЅРѕРіРё С†РµРЅС‚СЂ РјР°СЃСЃ РѕСЃС‚Р°С‘С‚СЃСЏ РЅР°Рґ СЃС‚Р°СЂРѕР№ РѕРїРѕСЂРѕР№,
/// Рё РѕРЅР° Р·Р°РІР°Р»РёРІР°РµС‚СЃСЏ.
/// </summary>
public static class RoxyWeightTransfer
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/weight_transfer.log";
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

    [MenuItem("Roxy/РџРµСЂРµРЅРѕСЃ РІРµСЃР° РїСЂРё С€Р°РіРµ")]
    public static void Run()
    {
        R.Clear();
        Line($"# РџР•Р Р•РќРћРЎ Р’Р•РЎРђ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("РЅРµС‚ СЌС‚Р°Р»РѕРЅР°"); Finish(); return; }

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
        cord.clipCorrectionGain = 0.35f;

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Vector3 start = rig.pelvis.position;
        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        var chest = RoxyEpisode.Find(root, "Chest");

        if (cord.clipBaseAngle == null)
            cord.clipBaseAngle = new System.Collections.Generic.Dictionary<string, float>();

        cord.active = true;
        float phase = 0f;
        const float DT = 1f / 60f;

        Line($"{"t",4} | {"С‚Р°Р·%",5} | {"РЅР°РєР»РѕРЅ",7} | {"Р¦Рњ x",7} | {"РѕРїРѕСЂР° x",8} | {"Р›СЃС‚РѕРїР° Y",9} | {"РџСЃС‚РѕРїР° Y",9} | {"РєРѕРЅС‚Р°РєС‚РѕРІ",9} | {"РІРµСЃ Р›",6}");
        Line("-----|-------|---------|--------|----------|-----------|-----------|-----------|-------");

        for (int i = 0; i < 300; i++)   // 5 СЃРµРєСѓРЅРґ
        {
            phase += DT / 3f;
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
            float tilt = Vector3.Angle(chest.position - rig.pelvis.position, Vector3.up);
            float support = (fl.position.x + fr.position.x) * 0.5f;

            if (i % 15 == 0)
                Line($"{i * DT,4:F2} | {100f * h / h0,5:F0} | {tilt,7:F1} | " +
                     $"{body.com.x,7:F3} | {support,8:F3} | {fl.position.y,9:F3} | " +
                     $"{fr.position.y,9:F3} | {skin.contactCount,9} | {skin.weightLeft,6:F2}");
        }

        Line("");
        Line("=== Р§РўРћ РЎРњРћРўР Р•РўР¬ ===");
        Line("  Р•СЃР»Рё Р¦Рњ (com.x) РќР• РёРґС‘С‚ Р·Р° РѕРїРѕСЂРѕР№ (support x) вЂ” РЅРµС‚ РїРµСЂРµРЅРѕСЃР° РІРµСЃР°.");
        Line("  Р•СЃР»Рё РѕРґРЅР° СЃС‚РѕРїР° РЅР° РїРѕР»Сѓ (Y~0.09), Р° РІС‚РѕСЂР°СЏ РІС‹СЃРѕРєРѕ вЂ” РѕРЅР° РЅР° РѕРґРЅРѕР№ РЅРѕРіРµ.");
        Line("  Р•СЃР»Рё РІРµСЃ Р› (weightLeft) РЅРµ РјРµРЅСЏРµС‚СЃСЏ 0.5 -> 0.2 -> 0.8 вЂ” РїРµСЂРµРЅРѕСЃР° РЅРµС‚.");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}