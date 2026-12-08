using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РќРђРљР›РћРќ Р“РћР›РћР’Р« Р’ РџРћР—Р• РџРћРљРћРЇ вЂ” СЌС‚Р°Р»РѕРЅ РґР»СЏ СЃСЂР°РІРЅРµРЅРёСЏ.
///
/// Р—РђРњР•Р  (spine_audit): РїСЂРё СЃС‚РѕР№РєРµ РіРѕР»РѕРІР° РѕС‚РєР»РѕРЅРµРЅР° РѕС‚ РІРµСЂС‚РёРєР°Р»Рё РЅР° 11-21В°.
/// Р—Р°РєР°Р·С‡РёРє РІРёРґРёС‚ СЌС‚Рѕ РєР°Рє В«РіРѕР»РѕРІР° РІРёСЃРёС‚В».
///
/// РќРћ: РµСЃР»Рё РІ РџРћР—Р• РџРћРљРћРЇ (ResetPose, РґРѕ РІСЃСЏРєРѕР№ С„РёР·РёРєРё) РіРѕР»РѕРІР° СѓР¶Рµ РЅР°РєР»РѕРЅРµРЅР°
/// РЅР° 15В°, С‚Рѕ 11-21В° РїСЂРё СЃС‚РѕР№РєРµ вЂ” СЌС‚Рѕ РќРћР РњРђ, Р° РЅРµ В«РІРёСЃРёС‚В». РќР°РґРѕ СЃСЂР°РІРЅРёС‚СЊ
/// СЃ СЌС‚Р°Р»РѕРЅРѕРј, Р° РЅРµ СЃ Р°Р±СЃРѕР»СЋС‚РЅС‹Рј РЅСѓР»С‘Рј.
///
/// РњРµСЂСЏРµРј С‚СЂРё СЃРѕСЃС‚РѕСЏРЅРёСЏ:
///   1. РїРѕР·Р° РїРѕРєРѕСЏ (ResetPose) вЂ” РєР°Рє СЃРєРµР»РµС‚ СЃРѕР±СЂР°РЅ РёР·РЅР°С‡Р°Р»СЊРЅРѕ;
///   2. СЃС‚РѕР№РєР° СЃ СЃРµС‚СЊСЋ вЂ” С‡С‚Рѕ РїРѕР»СѓС‡Р°РµС‚СЃСЏ;
///   3. РёРґРµР°Р» вЂ” РІРµРєС‚РѕСЂ С€РµСЏв†’РіРѕР»РѕРІР° СЃС‚СЂРѕРіРѕ РІРІРµСЂС….
/// </summary>
public static class RoxyHeadRest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/head_rest.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    [MenuItem("Roxy/РќР°РєР»РѕРЅ РіРѕР»РѕРІС‹ РІ РїРѕРєРѕРµ")]
    public static void Run()
    {
        R.Clear();
        Line($"# РќРђРљР›РћРќ Р“РћР›РћР’Р«  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        // 1. РџРћР—Рђ РџРћРљРћРЇ
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        Physics.SyncTransforms();

        var hd = Find(root, "Head");
        var nk = Find(root, "Neck");
        var ch = Find(root, "Chest");
        var pv = rig.pelvis;

        Vector3 hv0 = hd.position - nk.position;
        Vector3 bv0 = ch.position - pv.position;
        Vector3 chv0 = hd.position - pv.position;

        float headRest = Vector3.Angle(hv0, Vector3.up);
        float bodyRest = Vector3.Angle(bv0, Vector3.up);
        float chestHeadRest = Vector3.Angle(chv0, Vector3.up);

        Line("=== 1. РџРћР—Рђ РџРћРљРћРЇ (РєР°Рє СЃРєРµР»РµС‚ СЃРѕР±СЂР°РЅ) ===");
        Line($"  РіРѕР»РѕРІР° РѕС‚ РІРµСЂС‚РёРєР°Р»Рё (С€РµСЏ->РіРѕР»РѕРІР°): {headRest:F1}В°");
        Line($"  РєРѕСЂРїСѓСЃ РѕС‚ РІРµСЂС‚РёРєР°Р»Рё (С‚Р°Р·->РіСЂСѓРґСЊ):  {bodyRest:F1}В°");
        Line($"  РіРѕР»РѕРІР° РѕС‚ РІРµСЂС‚РёРєР°Р»Рё (С‚Р°Р·->РіРѕР»РѕРІР°): {chestHeadRest:F1}В°");
        Line("");
        Line("  Р—РќРђР§Р•РќРР•: РµСЃР»Рё СЌС‚Рѕ 10-20В°, С‚Рѕ Рё РїСЂРё СЃС‚РѕР№РєРµ 11-21В° вЂ” РќРћР РњРђ.");
        Line("  РЎРєРµР»РµС‚ РёР·РЅР°С‡Р°Р»СЊРЅРѕ СЃРѕР±СЂР°РЅ СЃ РЅР°РєР»РѕРЅРѕРј РіРѕР»РѕРІС‹ РІРїРµСЂС‘Рґ.");
        Line("");

        // 2. РЎРўРћР™РљРђ РЎ РЎР•РўР¬Р®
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

        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = MotorJoints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit(); cord.LoadBrain();
        body.ResetState();
        cord.active = true;

        float sumHead = 0f, sumBody = 0f;
        int n = 0;
        for (int i = 0; i < 900; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
            if (i < 60) continue;
            sumHead += Vector3.Angle(hd.position - nk.position, Vector3.up);
            sumBody += Vector3.Angle(ch.position - pv.position, Vector3.up);
            n++;
        }

        Line("=== 2. РЎРўРћР™РљРђ РЎ РЎР•РўР¬Р® (СЃСЂРµРґРЅРµРµ Р·Р° 14 СЃ) ===");
        Line($"  РіРѕР»РѕРІР° РѕС‚ РІРµСЂС‚РёРєР°Р»Рё: {sumHead / n:F1}В°");
        Line($"  РєРѕСЂРїСѓСЃ РѕС‚ РІРµСЂС‚РёРєР°Р»Рё: {sumBody / n:F1}В°");
        Line("");
        Line("=== 3. РЎР РђР’РќР•РќРР• ===");
        float dHead = sumHead / n - headRest;
        Line($"  СЂР°Р·РЅРёС†Р° СЃ РїРѕР·РѕР№ РїРѕРєРѕСЏ: {dHead:+0.0;-0.0;0.0}В°");
        if (Mathf.Abs(dHead) < 5f)
            Line("  Р“РћР›РћР’Рђ Р”Р•Р Р–РРўРЎРЇ РўРђРљ Р–Р•, РљРђРљ Р’ РџРћРљРћР• вЂ” СЌС‚Рѕ РЅРѕСЂРјР° СЃРєРµР»РµС‚Р°, РЅРµ СЃР»Р°Р±РѕСЃС‚СЊ С€РµРё");
        else if (dHead > 0)
            Line("  Р“РћР›РћР’Рђ РљР›Р®РЃРў РќРР–Р• РџРћРљРћРЇ вЂ” С€РµСЏ РґРµР№СЃС‚РІРёС‚РµР»СЊРЅРѕ РЅРµ РґРµСЂР¶РёС‚");
        else
            Line("  Р“РћР›РћР’Рђ Р’Р«РЁР• РџРћРљРћРЇ вЂ” С€РµСЏ СЂР°Р±РѕС‚Р°РµС‚");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}