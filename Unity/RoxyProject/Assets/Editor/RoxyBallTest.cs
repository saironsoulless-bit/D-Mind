using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РўР•РЎРў РЈРЎРўРћР™Р§РР’РћРЎРўР: С€Р°СЂС‹ Р»РµС‚СЏС‚, РЅРѕРіРё СЃРІРѕР±РѕРґРЅС‹.
///
/// Р—РђРљРђР—Р§РРљ: В«РѕСЃРІРѕР±РѕРґРёС‚СЊ РµР№ РЅРѕРіРё, РїСѓСЃС‚СЊ РёС… РїРµСЂРµРґРІРёР¶РµРЅРёРµ РЅРµ С€С‚СЂР°С„СѓРµС‚СЃСЏ Рё
/// РєРёРґР°С‚СЊ РІ РЅРµС‘ С€Р°СЂС‹ вЂ” РїСѓСЃС‚СЊ СѓС‡РёС‚СЃСЏ Р»РѕРІРёС‚СЊ СЃРµР±СЏ РЅРѕРіРѕР№, РІС‹СЃС‚Р°РІР»СЏС‚СЊ РµС‘.
/// Р•СЃР»Рё 1 С€Р°Рі РЅРµ РїРѕРјРѕР¶РµС‚ вЂ” РјРѕР¶РµС‚ СЃРґРµР»Р°С‚СЊ 2РѕР№ Рё С‚СЂРµС‚РёР№, РєР°Рє С‡РµР»РѕРІРµРєВ».
///
/// РљСЂРёС‚РµСЂРёРё:
///   1. РџР•Р Р•Р–РР›Рђ: РЅРµ СѓРїР°Р»Р° (С‚Р°Р· РЅРµ РЅРёР¶Рµ 85%) РїРѕРґ С€Р°СЂР°РјРё;
///   2. Р”Р’РР“РђР›РђРЎР¬: СЃС‚РѕРїС‹ СЃРјРµС‰Р°Р»РёСЃСЊ С…РѕС‚СЏ Р±С‹ РЅР° 2 СЃРј вЂ” Р·РЅР°С‡РёС‚ РїСЂРѕР±РѕРІР°Р»Р° С€Р°РіР°С‚СЊ,
///      Р° РЅРµ СЃС‚РѕСЏР»Р° СЃС‚Р°С‚СѓРµР№;
///   3. Р’Р•Р РќРЈР›РђРЎР¬: С„РёРЅР°Р»СЊРЅР°СЏ РІС‹СЃРѕС‚Р° Р±Р»РёР·РєР° Рє РёСЃС…РѕРґРЅРѕР№.
///
/// РћС‚РґРµР»СЊРЅРѕ РјРµСЂСЏРµРј, СЃРєРѕР»СЊРєРѕ С€Р°СЂРѕРІ РїРѕРїР°Р»Рѕ Рё РЅР°СЃРєРѕР»СЊРєРѕ СЃРјРµС‰Р°Р»РёСЃСЊ СЃС‚РѕРїС‹.
/// Р­С‚Рѕ РїСЂСЏРјР°СЏ РїСЂРѕРІРµСЂРєР° В«РїРµСЂРµСЃС‚Р°Р»Р° Р±С‹С‚СЊ СЃС‚Р°С‚СѓРµР№В».
/// </summary>
public static class RoxyBallTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/ball_test.log";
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

    [MenuItem("Roxy/РўРµСЃС‚ СѓСЃС‚РѕР№С‡РёРІРѕСЃС‚Рё РїРѕРґ С€Р°СЂР°РјРё")]
    public static void Run()
    {
        R.Clear();
        Line($"# РўР•РЎРў РЈРЎРўРћР™Р§РР’РћРЎРўР РџРћР” РЁРђР РђРњР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // СЃСЂР°РІРЅРёРІР°РµРј Р”Р’Рђ РјРѕР·РіР°: СЂР°Р±РѕС‡РёР№ (СЃС‚РѕР№РєР°) Рё РѕР±СѓС‡РµРЅРЅС‹Р№ (СѓСЃС‚РѕР№С‡РёРІРѕСЃС‚СЊ)
        Compare("СЂР°Р±РѕС‡РёР№ (СЃС‚РѕР№РєР°)", "C:/SAIRON/Roxy/Brain/roxy_brain.json");
        Compare("РѕР±СѓС‡РµРЅРЅС‹Р№ (С€Р°СЂС‹)", "C:/SAIRON/Roxy/Brain/roxy_trained.json");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Compare(string label, string brainPath)
    {
        Line($"=== {label} ===");

        // РџР РћР“Р Р•Р’ РџР РћР¦Р•РЎРЎРђ вЂ” РћР‘РЇР—РђРўР•Р›Р•Рќ Р’ BATCHMODE.
        //
        // Р—РђРњР•Р : РїРµСЂРІС‹Р№ OpenScene РІ batchmode РќР• Р°РєС‚РёРІРёСЂСѓРµС‚ СЃС†РµРЅСѓ РїРѕР»РЅРѕСЃС‚СЊСЋ вЂ”
        // РєРѕРјРїРѕРЅРµРЅС‚С‹ РЅРµ РїРѕР»СѓС‡Р°СЋС‚ Awake, С„РёР·РёРєР° РЅРµ РёРЅРёС†РёР°Р»РёР·РёСЂРѕРІР°РЅР°.
        // Р РµР·СѓР»СЊС‚Р°С‚: РїРµСЂРІС‹Р№ РїСЂРѕРіРѕРЅ 17%, РІС‚РѕСЂРѕР№ Рё С‚СЂРµС‚РёР№ вЂ” 99%. РўРѕС‚ Р¶Рµ РјРѕР·Рі,
        // С‚Р° Р¶Рµ РїРѕР·Р°, С‚Р° Р¶Рµ СЃС†РµРЅР°. Р­С‚Рѕ СЃС‚РѕРёР»Рѕ РЅРµСЃРєРѕР»СЊРєРёС… С‡Р°СЃРѕРІ РїРѕРёСЃРєР°
        // РЅРµСЃСѓС‰РµСЃС‚РІСѓСЋС‰РёС… РѕС€РёР±РѕРє РІ РјРѕР·РіРµ Рё РѕР±СѓС‡РµРЅРёРё.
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
        cord.motorJoints = MotorJoints;
        cord.brainPath = brainPath;
        cord.EnsureInit();
        cord.LoadBrain();

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line($"  РјРѕР·Рі РЅРµ РїРѕРґРѕС€С‘Р»: nIn={(cord.brain != null ? cord.brain.nIn : -1)} " +
                 $"СЃРµРЅСЃРѕСЂРѕРІ {cord.SensorCount}");
            Line("");
            return;
        }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // С€Р°СЂС‹ СЃСЂРµРґРЅРµР№ СЃР»РѕР¶РЅРѕСЃС‚Рё вЂ” С‚Рѕ, РЅР° С‡С‘Рј СѓС‡РёР»Рё РЅР° 20-Рј РїРѕРєРѕР»РµРЅРёРё
        rig.ballMinMass = 0.35f;
        rig.ballMaxMass = 2.5f;
        rig.ballSpeed = 7f;
        rig.spawnRadiusMin = 2.8f;
        rig.spawnRadiusMax = 3.8f;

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

        float h0 = rig.pelvis.position.y;
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        Vector3 lf0 = lf.position, rf0 = rf.position;

        float minH = h0, maxFootMove = 0f;
        int balls = 0;

        for (int i = 0; i < 900; i++)   // 15 СЃРµРєСѓРЅРґ
        {
            // 4 С€Р°СЂР° Р·Р° РїСЂРѕРіРѕРЅ
            if (i > 90 && i % 200 == 0 && balls < 4) { rig.ThrowBall(); balls++; }

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, rig.pelvis.position.y);
            maxFootMove = Mathf.Max(maxFootMove,
                Mathf.Max((lf.position - lf0).magnitude, (rf.position - rf0).magnitude));
        }

        float hEnd = rig.pelvis.position.y;
        float minPct = 100f * minH / h0;
        float endPct = 100f * hEnd / h0;

        bool survived = minPct > 85f;
        bool stepped = maxFootMove > 0.02f;
        bool returned = endPct > 85f;

        Line($"  С€Р°СЂРѕРІ Р±СЂРѕС€РµРЅРѕ: {balls}");
        Line($"  РјРёРЅРёРјР°Р»СЊРЅР°СЏ РІС‹СЃРѕС‚Р°: {minPct:F0}%");
        Line($"  РєРѕРЅРµС‡РЅР°СЏ РІС‹СЃРѕС‚Р°:    {endPct:F0}%");
        Line($"  РјР°РєСЃРёРјР°Р»СЊРЅС‹Р№ СЃРґРІРёРі СЃС‚РѕРїС‹: {maxFootMove * 100:F1} СЃРј");
        Line($"  РџР•Р Р•Р–РР›Рђ: {(survived ? "Р”Рђ" : "РќР•Рў")}");
        Line($"  РЁРђР“РђР›Рђ:   {(stepped ? "Р”Рђ" : "РќР•Рў (СЃС‚РѕСЏР»Р° СЃС‚Р°С‚СѓРµР№)")}");
        Line($"  Р’Р•Р РќРЈР›РђРЎР¬: {(returned ? "Р”Рђ" : "РќР•Рў")}");
        Line("");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}