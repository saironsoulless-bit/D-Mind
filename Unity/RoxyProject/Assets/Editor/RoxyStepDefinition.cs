using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р§РўРћ РўРђРљРћР• РЁРђР“ вЂ” РР—РњР•Р РЇР•Рњ Р’ РђРќРРњРђР¦РР Р Р’ Р Р•РђР›Р¬РќРћРЎРўР.
///
/// Р—РђРљРђР—Р§РРљ: В«С‚С‹ РЅРµ Р·РЅР°РµС€СЊ РєР°Рє РІС‹РіР»СЏРґРёС‚ С€Р°Рі? Р·Р°РјРµСЂСЊ РІ Р°РЅРёРјР°С†РёРё Walk
/// Рё СЃСЂР°РІРЅРё РІРѕС‚ С‚Р°Рј вЂ” С€Р°Рі. РћРЅ РјРѕР¶РµС‚ Р±С‹С‚СЊ С…РѕС‚СЊ РІ 2 СЂР°Р·Р° РјРµРЅСЊС€Рµ, РЅРѕ РјРµС…Р°РЅРёРєР°
/// СЃ С‚РµРј, С‡С‚Рѕ РѕРЅР° РѕС‚СЂС‹РІР°РµС‚ СЃС‚РѕРїСѓ Рё РІС‹РЅРѕСЃРёС‚ РµС‘ РІРїРµСЂС‘Рґ, РѕС‚ СЌС‚РѕРіРѕ РЅРµ РјРµРЅСЏРµС‚СЃСЏ.
/// РћРЅР° РјРѕР¶РµС‚ РґР°Р¶Рµ РЅРµ РѕС‚СЂС‹РІР°С‚СЊ СЃС‚РѕРїСѓ Рё РІСЃС‘ СЂР°РІРЅРѕ РІС‹РЅРѕСЃРёС‚СЊ РµС‘ РІРїРµСЂС‘РґВ».
///
/// Р—РЅР°С‡РёС‚ РЁРђР“ = Р”Р’Рђ Р§РРЎР›Рђ:
///   1. РџРћР”РЄРЃРњ СЃС‚РѕРїС‹ РЅР°Рґ РїРѕР»РѕРј (СЃРј) вЂ” РѕС‚СЂС‹РІР°РµС‚ РёР»Рё РЅРµС‚
///   2. Р’Р«РќРћРЎ СЃС‚РѕРїС‹ РІРїРµСЂС‘Рґ РѕС‚РЅРѕСЃРёС‚РµР»СЊРЅРѕ С‚Р°Р·Р° (СЃРј) вЂ” РґРІРёРіР°РµС‚ РёР»Рё РЅРµС‚
///
/// Р•СЃР»Рё СЃС‚РѕРїР° РЅРµ РїРѕРґРЅРёРјР°РµС‚СЃСЏ Рё РЅРµ РІС‹РЅРѕСЃРёС‚СЃСЏ вЂ” С€Р°РіР° РќР•Рў, С‡С‚Рѕ Р±С‹ РЅРё
/// РїРѕРєР°Р·С‹РІР°Р»Рё pose/ee/vel.
///
/// Р­С‚РѕС‚ Р·Р°РјРµСЂ вЂ” СЌС‚Р°Р»РѕРЅ. РЎ РЅРёРј СЃСЂР°РІРЅРёРІР°РµРј РѕР±СѓС‡РµРЅРЅСѓСЋ СЃРµС‚СЊ.
/// </summary>
public static class RoxyStepDefinition
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/step_definition.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Р§С‚Рѕ С‚Р°РєРѕРµ С€Р°Рі")]
    public static void Run()
    {
        R.Clear();
        Line($"# Р§РўРћ РўРђРљРћР• РЁРђР“  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        var hips = Find(root, "Hips");
        var fl = Find(root, "Left Foot");
        var fr = Find(root, "Right Foot");
        var flT = Find(root, "Left Toe");
        var frT = Find(root, "Right Toe");

        if (hips == null || fl == null || fr == null) { Line("РєРѕСЃС‚Рё РЅРµ РЅР°Р№РґРµРЅС‹"); Finish(); return; }

        // 1. Р­РўРђР›РћРќ РР— РљРРќР•РњРђРўРРљР РљР›РРџРђ
        Line("=== 1. Р­РўРђР›РћРќ: РЁРђР“ Р’ РђРќРРњРђР¦РР H_Walking ===");
        Line("");
        Line("РР· Р·Р°РјРµСЂР° foot_kinematics (РєРёРЅРµРјР°С‚РёРєР° РїРѕ СѓРіР»Р°Рј РєР»РёРїР°):");
        Line("  Р›Р•Р’РђРЇ СЃС‚РѕРїР°:  34.4 СЃРј РІРїРµСЂС‘Рґ-РЅР°Р·Р°Рґ, 15.2 СЃРј РІРІРµСЂС…-РІРЅРёР·");
        Line("  РџР РђР’РђРЇ СЃС‚РѕРїР°: 28.6 СЃРј РІРїРµСЂС‘Рґ-РЅР°Р·Р°Рґ,  8.1 СЃРј РІРІРµСЂС…-РІРЅРёР·");
        Line("");
        Line("Р—РЅР°С‡РёС‚ Р­РўРђР›РћРќ РЁРђР“Рђ:");
        Line("  РїРѕРґСЉС‘Рј СЃС‚РѕРїС‹:   8-15 СЃРј");
        Line("  РІС‹РЅРѕСЃ РІРїРµСЂС‘Рґ:  28-34 СЃРј");
        Line("");

        // 2. Р¤РђРљРў: РџРћР—Рђ РџРћРљРћРЇ
        rig.SetFrozen(true);
        var mus = root.GetComponent<RoxyMuscles>();
        mus.EnsureInit();
        mus.PrepareForStance();
        rig.ResetPose();
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        float floorY = 0f;
        // РЅР°Р№С‚Рё РїРѕР»
        foreach (var c in root.GetComponentsInChildren<Collider>(true))
            if (c.name.Contains("Floor") || c.name.Contains("Ground")) { floorY = c.bounds.max.y; break; }

        float flRest = fl.position.y - floorY;
        float frRest = fr.position.y - floorY;
        float flRestZ = fl.position.z - hips.position.z;
        float frRestZ = fr.position.z - hips.position.z;

        Line("=== 2. Р¤РђРљРў: РџРћР—Рђ РџРћРљРћРЇ ===");
        Line($"  РїРѕР» РЅР° РІС‹СЃРѕС‚Рµ {floorY:F3} Рј");
        Line($"  Р›Р•Р’РђРЇ СЃС‚РѕРїР°:  РІС‹СЃРѕС‚Р° РЅР°Рґ РїРѕР»РѕРј {flRest * 100:F1} СЃРј, РІС‹РЅРѕСЃ {flRestZ * 100:F1} СЃРј");
        Line($"  РџР РђР’РђРЇ СЃС‚РѕРїР°: РІС‹СЃРѕС‚Р° РЅР°Рґ РїРѕР»РѕРј {frRest * 100:F1} СЃРј, РІС‹РЅРѕСЃ {frRestZ * 100:F1} СЃРј");
        Line("");

        rig.SetFrozen(false);
        Physics.SyncTransforms();

        // 3. Р¤РђРљРў: Р§РўРћ Р”Р•Р›РђР•Рў РЎР•РўР¬
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();
        body.EnsureInit();
        body.externalStep = true;   // не дублировать физику
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = new[]
        {
            "Left leg", "Right leg", "Left Knee", "Right Knee",
            "Left Foot", "Right Foot", "Spine", "Chest",
            "Left Shoulder", "Right Shoulder", "Neck", "Head",
            "Left Toe", "Right Toe",
        };
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_trained.json";
        cord.EnsureInit();
        cord.LoadBrain();

        Line($"СЃРµРЅСЃРѕСЂРѕРІ {cord.SensorCount}, РІС‹С…РѕРґРѕРІ {cord.MotorCount}, " +
             $"РјРѕР·Рі {(cord.brain != null ? cord.brain.nIn + "x" + cord.brain.nOut : "РќР•Рў")}");

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line("!!! Р РђР—РњР•Р РќРћРЎРўР¬ РќР• РЎРћР’РџРђР›Рђ");
            Finish(); return;
        }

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

        float minFl = 999f, maxFl = -999f, minFr = 999f, maxFr = -999f;
        float minFlZ = 999f, maxFlZ = -999f, minFrZ = 999f, maxFrZ = -999f;
        float minToe = 999f, maxToe = -999f;
        float phase = 0f;
        const float DT = 1f / 60f;

        Line("");
        Line("=== 3. Р¤РђРљРў: Р§РўРћ Р”Р•Р›РђР•Рў РЎР•РўР¬ (20 СЃРµРєСѓРЅРґ) ===");
        Line($"{"t",3} | {"Р›СЃС‚РѕРїР° РІС‹СЃРѕС‚Р°",14} | {"Р›СЃС‚РѕРїР° РІС‹РЅРѕСЃ",14} | {"РџСЃС‚РѕРїР° РІС‹СЃРѕС‚Р°",14} | {"РџСЃС‚РѕРїР° РІС‹РЅРѕСЃ",14}");
        Line("----|----------------|----------------|----------------|----------------");

        for (int i = 0; i < 1200; i++)
        {
            phase += DT / 3f;   // Р·Р°РјРµРґР»РµРЅРёРµ 3x РєР°Рє РІ РѕР±СѓС‡РµРЅРёРё
            cord.gaitPhase = Mathf.Repeat(phase, 1f);

            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            float flH = fl.position.y - floorY;
            float frH = fr.position.y - floorY;
            float flZ = fl.position.z - hips.position.z;
            float frZ = fr.position.z - hips.position.z;

            minFl = Mathf.Min(minFl, flH); maxFl = Mathf.Max(maxFl, flH);
            minFr = Mathf.Min(minFr, frH); maxFr = Mathf.Max(maxFr, frH);
            minFlZ = Mathf.Min(minFlZ, flZ); maxFlZ = Mathf.Max(maxFlZ, flZ);
            minFrZ = Mathf.Min(minFrZ, frZ); maxFrZ = Mathf.Max(maxFrZ, frZ);

            if (flT != null) { float ty = flT.position.y - floorY; minToe = Mathf.Min(minToe, ty); maxToe = Mathf.Max(maxToe, ty); }

            if (i % 60 == 0)
                Line($"{i * DT,3:F0} | {(flH - flRest) * 100,14:F1} | {(flZ - flRestZ) * 100,14:F1} | " +
                     $"{(frH - frRest) * 100,14:F1} | {(frZ - frRestZ) * 100,14:F1}");
        }

        Line("");
        Line("=== РРўРћР“: Р•РЎРўР¬ Р›Р РЁРђР“ ===");
        float liftL = (maxFl - minFl) * 100f;
        float liftR = (maxFr - minFr) * 100f;
        float stepL = (maxFlZ - minFlZ) * 100f;
        float stepR = (maxFrZ - minFrZ) * 100f;

        Line($"  Р›Р•Р’РђРЇ:  РїРѕРґСЉС‘Рј {liftL:F1} СЃРј, РІС‹РЅРѕСЃ {stepL:F1} СЃРј");
        Line($"  РџР РђР’РђРЇ: РїРѕРґСЉС‘Рј {liftR:F1} СЃРј, РІС‹РЅРѕСЃ {stepR:F1} СЃРј");
        Line("");
        Line($"  Р­РўРђР›РћРќ: РїРѕРґСЉС‘Рј 8-15 СЃРј, РІС‹РЅРѕСЃ 28-34 СЃРј");
        Line("");

        bool hasStep = (liftL > 3f || liftR > 3f) && (stepL > 10f || stepR > 10f);
        Line(hasStep
            ? "РЁРђР“ Р•РЎРўР¬: СЃС‚РѕРїР° РїРѕРґРЅРёРјР°РµС‚СЃСЏ Рё РІС‹РЅРѕСЃРёС‚СЃСЏ"
            : "РЁРђР“Рђ РќР•Рў: СЃС‚РѕРїР° РЅРµ РїРѕРґРЅРёРјР°РµС‚СЃСЏ РёР»Рё РЅРµ РІС‹РЅРѕСЃРёС‚СЃСЏ");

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