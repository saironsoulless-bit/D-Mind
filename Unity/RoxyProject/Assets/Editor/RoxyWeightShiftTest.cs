using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РўР•РЎРў 3: РџР•Р Р•РќРћРЎ Р’Р•РЎРђ РњР•Р–Р”РЈ РќРћР“РђРњР.
///
/// Р§РµР»РѕРІРµРє РІ СЃС‚РѕР№РєРµ РїРѕСЃС‚РѕСЏРЅРЅРѕ РјРёРєСЂРѕРїРµСЂРµРЅРѕСЃРёС‚ РІРµСЃ: РѕРґРЅР° РЅРѕРіР° РЅР°РіСЂСѓР¶Р°РµС‚СЃСЏ,
/// РґСЂСѓРіР°СЏ СЂР°Р·РіСЂСѓР¶Р°РµС‚СЃСЏ (hip load/unload). Р­С‚Рѕ РѕСЃРЅРѕРІР° С€Р°РіР°.
///
/// РњРµСЂСЏРµРј:
///   вЂў СЂР°СЃРїСЂРµРґРµР»РµРЅРёРµ РІРµСЃР° РјРµР¶РґСѓ СЃС‚РѕРїР°РјРё (РёР· РѕСЃСЏР·Р°РЅРёСЏ RoxySkin)
///   вЂў Р°РјРїР»РёС‚СѓРґСѓ РїРµСЂРµРЅРѕСЃР°: РЅР°СЃРєРѕР»СЊРєРѕ РІРµСЃ РіСѓР»СЏРµС‚ РѕС‚ 50/50
///   вЂў СЃРєРѕР»СЊРєРѕ СЂР°Р· РѕРЅР° РїРµСЂРµРЅРѕСЃРёС‚ РІРµСЃ Р·Р° 20 СЃ
///   вЂў РЅРµ РїР°РґР°РµС‚ Р»Рё РїСЂРё СЌС‚РѕРј
///
/// РљСЂРёС‚РµСЂРёР№ СЌС‚Р°РїР°: СѓРІРµСЂРµРЅРЅС‹Р№ РїРµСЂРµРЅРѕСЃ в‰Ґ60/40 РІ РѕР±Рµ СЃС‚РѕСЂРѕРЅС‹, РЅРµ РїР°РґР°СЏ.
/// </summary>
public static class RoxyWeightShiftTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/weight_shift.log";
    /// <summary>РђРјРїР»РёС‚СѓРґР° РєРѕРјР°РЅРґС‹: 0.3 вЂ” С‚Рѕ, РЅР° С‡С‘Рј РѕР±СѓС‡РµРЅР°.</summary>
    const float CmdAmplitude = 0.5f;   // РєР°Рє РІ РѕР±СѓС‡РµРЅРёРё РЅР° РїРѕР·РґРЅРёС… РїРѕРєРѕР»РµРЅРёСЏС…
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    // 10 РЎРЈРЎРўРђР’РћР’: РґРѕР±Р°РІР»РµРЅС‹ РїР»РµС‡Рё РґР»СЏ СЂР°Р±РѕС‚С‹ СЂСѓРє РІ РїСЂРѕС‚РёРІРѕРІРµСЃ РЅРѕРіР°Рј.
    // Р—РђРњР•Р : С‚РµСЃС‚С‹ РїРѕРґР°РІР°Р»Рё 8 СЃСѓСЃС‚Р°РІРѕРІ, Р° С‚СЂРµРЅРµСЂ РѕР±СѓС‡Р°Р» РЅР° 10.
    // РЎРїРёРЅРЅРѕР№ РјРѕР·Рі СЃС‡РёС‚Р°Р» SensorCount=62, С‚РµСЃС‚ РґР°РІР°Р» 58 вЂ” РјРѕР·Рі РЅРµ СЃРѕРІРїР°РґР°Р»
    // РїРѕ СЂР°Р·РјРµСЂРЅРѕСЃС‚Рё, EnsureInit РїРѕРґРјРµРЅСЏР» РµРіРѕ СЃР»СѓС‡Р°Р№РЅС‹Рј, Рё С‚РµСЃС‚ В«РїР°РґР°Р»В».
    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder",
        "Neck", "Head",
    };

    [MenuItem("Roxy/РўР•РЎРў 3: РїРµСЂРµРЅРѕСЃ РІРµСЃР°")]
    public static void Run()
    {
        R.Clear();
        Line($"# РўР•РЎРў 3: РџР•Р Р•РќРћРЎ Р’Р•РЎРђ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>();
        if (cord == null) cord = root.AddComponent<RoxySpinalCord>();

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
        rig.ResetPose();             // РїСЂРёРјРµРЅРёС‚СЊ С€РёСЂРёРЅСѓ СЃС‚РѕР№РєРё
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

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        float minH = h0;

        float minShare = 1f, maxShare = 0f;
        float sumShare = 0f;
        int n = 0;
        int crossings = 0;
        bool lastSideLeft = true;

        Line("t | РІРµСЃ L | РІРµСЃ R | РґРѕР»СЏ L | С‚Р°Р·% | Р¦Рњ СЃРј");
        Line("--|-------|-------|---------|------|------");

        for (int i = 0; i < 1200; i++)
        {
            // РџРћР”РђРЃРњ РљРћРњРђРќР”РЈ РџР•Р Р•РќРћРЎРђ вЂ” РёРЅР°С‡Рµ commandLateral = 0 Рё
            // РёР·РјРµСЂСЏС‚СЊ РЅРµС‡РµРіРѕ (Р·Р°РјРµСЂ РґР°РІР°Р» СЂРѕРІРЅРѕ 50/50).
            float cmd = Mathf.Sin(i * (1f / 60f) * 2f * Mathf.PI * 0.30f) * CmdAmplitude;   // С‡Р°СЃС‚РѕС‚Р° РєР°Рє РІ РѕР±СѓС‡РµРЅРёРё
            cord.commandLateral = cmd;

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, hips.position.y);

            if (i > 60)
            {
                float wl = skin.weightLeft;
                float wr = skin.weightRight;
                float tot = wl + wr;
                if (tot > 1f)
                {
                    float share = wl / tot;
                    minShare = Mathf.Min(minShare, share);
                    maxShare = Mathf.Max(maxShare, share);
                    sumShare += share;
                    n++;

                    bool sideLeft = share > 0.5f;
                    if (sideLeft != lastSideLeft) { crossings++; lastSideLeft = sideLeft; }
                }
            }

            if (i % 120 == 0)
                Line($"{i / 60f,2:F0} | {skin.weightLeft,5:F0} | {skin.weightRight,5:F0} | " +
                     $"{(skin.weightLeft + skin.weightRight > 1f ? skin.weightLeft / (skin.weightLeft + skin.weightRight) : 0.5f):F2} | " +
                     $"{100f * hips.position.y / h0,4:F0}% | {body.comError * 100:F1}");
        }

        float avgShare = n > 0 ? sumShare / n : 0.5f;

        Line("");
        Line("=== РРўРћР“ ===");
        Line($"  РІС‹СЃРѕС‚Р° С‚Р°Р·Р°: {100f * minH / h0:F0}%");
        Line($"  РґРѕР»СЏ РІРµСЃР° РЅР° Р»РµРІРѕР№ РЅРѕРіРµ: СЃСЂРµРґРЅСЏСЏ {avgShare:F2}, " +
             $"РѕС‚ {minShare:F2} РґРѕ {maxShare:F2}");
        Line($"  Р°РјРїР»РёС‚СѓРґР° РїРµСЂРµРЅРѕСЃР°: {(maxShare - minShare) * 100:F0}% (РѕС‚ РїРѕР»РЅРѕРіРѕ РІРµСЃР°)");
        Line($"  СЃРјРµРЅ СЃС‚РѕСЂРѕРЅС‹: {crossings} Р·Р° 20 СЃ");
        Line("");

        // РєСЂРёС‚РµСЂРёР№: СѓРІРµСЂРµРЅРЅС‹Р№ РїРµСЂРµРЅРѕСЃ 60/40 РІ РѕР±Рµ СЃС‚РѕСЂРѕРЅС‹
        bool strongLeft = maxShare >= 0.60f;
        bool strongRight = minShare <= 0.40f;
        bool stable = 100f * minH / h0 > 85f;

        Line($"  РїРµСЂРµРЅРѕСЃ РЅР° Р»РµРІСѓСЋ в‰Ґ60%: {(strongLeft ? "Р”Рђ" : "РќР•Рў")} (РјР°РєСЃ {maxShare * 100:F0}%)");
        Line($"  РїРµСЂРµРЅРѕСЃ РЅР° РїСЂР°РІСѓСЋ в‰Ґ60%: {(strongRight ? "Р”Рђ" : "РќР•Рў")} (РјРёРЅ {minShare * 100:F0}%)");
        Line($"  РЅРµ СѓРїР°Р»Р°: {(stable ? "Р”Рђ" : "РќР•Рў")}");
        Line("");
        Line(strongLeft && strongRight && stable ? "РўР•РЎРў 3 РџР РћР™Р”Р•Рќ" : "РўР•РЎРў 3 РќР• РџР РћР™Р”Р•Рќ");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}