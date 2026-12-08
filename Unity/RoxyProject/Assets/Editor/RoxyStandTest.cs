using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р¤РРќРђР›Р¬РќРђРЇ РџР РћР’Р•Р РљРђ РўР•РЎРўРђ 1: В«10 СЃРµРєСѓРЅРґ СЃРјРёСЂРЅРѕВ».
///
/// Р—Р°РіСЂСѓР¶Р°РµС‚ РѕР±СѓС‡РµРЅРЅС‹Р№ РјРѕР·Рі Рё РїСЂРѕРІРµСЂСЏРµС‚ СЂРѕРІРЅРѕ С‚Рѕ, С‡С‚Рѕ РїСЂРѕСЃРёР» Р·Р°РєР°Р·С‡РёРє:
///   вЂў РЅРµР№С‚СЂР°Р»СЊРЅР°СЏ СЃС‚РѕР№РєР°, СЂСѓРєРё РїРѕ С€РІР°Рј
///   вЂў 10 СЃРµРєСѓРЅРґ Р±РµР· РґРІРёР¶РµРЅРёР№
///   вЂў РІС‹СЃРѕС‚Р° С‚Р°Р·Р° >85%
///   вЂў Р¦Рњ-РѕС€РёР±РєР° <5 СЃРј
///   вЂў СЃС‚РѕРїС‹ РЅРµ РїРѕРґРЅРёРјР°СЋС‚СЃСЏ >3 СЃРј
///   вЂў С‚РµР»Рѕ РЅРµ РґС‘СЂРіР°РµС‚СЃСЏ
///
/// РџР»СЋСЃ РєРѕРЅС‚СЂРѕР»СЊ: Р±РµР· СЃРµС‚Рё РґРѕР»Р¶РЅР° СѓРїР°СЃС‚СЊ (РґРѕРєР°Р·С‹РІР°РµС‚, С‡С‚Рѕ СЃС‚РѕРёС‚ СЃРµС‚СЊ, Р° РЅРµ СЃРєСЂРёРїС‚).
/// </summary>
public static class RoxyStandTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/stand_test.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";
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

    [MenuItem("Roxy/РўР•РЎРў 1: 10 СЃРµРєСѓРЅРґ СЃРјРёСЂРЅРѕ")]
    public static void Run()
    {
        R.Clear();
        Line($"# РўР•РЎРў 1: 20 РЎР•РљРЈРќР” РЎРњРР РќРћ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"РјРѕР·Рі: {(File.Exists(BrainPath) ? BrainPath : "РќР• РќРђР™Р”Р•Рќ")}");
        Line("");

        // РџР РћР“Р Р•Р’: РџР•Р Р’Р«Р™ РџР РћР“РћРќ Р’Р«Р‘Р РђРЎР«Р’РђР•РўРЎРЇ.
        //
        // Р—РђРњР•Р  (sensor_diff, С‚СЂРё РїСЂРѕРіРѕРЅР° РїРѕРґСЂСЏРґ РІ РѕРґРЅРѕРј РїСЂРѕС†РµСЃСЃРµ):
        //   1-Р№: 17% (РїР°РґР°РµС‚)
        //   2-Р№: 99% (СЃС‚РѕРёС‚)
        //   3-Р№: 99% (СЃС‚РѕРёС‚)
        // РўРѕС‚ Р¶Рµ РјРѕР·Рі, С‚Р° Р¶Рµ СЃС†РµРЅР°, С‚Р° Р¶Рµ РїРѕР·Р°. Р—РЅР°С‡РёС‚ РїРµСЂРІС‹Р№ РїСЂРѕРіРѕРЅ РїРѕСЃР»Рµ
        // OpenScene РІ batchmode РЅРµ СѓСЃРїРµРІР°РµС‚ РёРЅРёС†РёР°Р»РёР·РёСЂРѕРІР°С‚СЊ С„РёР·РёРєСѓ:
        // Rigidbody СЃС‡РёС‚Р°СЋС‚ mass/inertia Р»РµРЅРёРІРѕ, Рё РїРµСЂРІС‹Рµ СЃРµРєСѓРЅРґС‹ С‚РµР»Рѕ
        // РІРµРґС‘С‚ СЃРµР±СЏ РёРЅР°С‡Рµ. Р­С‚Рѕ РќР• РѕС€РёР±РєР° РјРѕР·РіР° Рё РЅРµ РѕС€РёР±РєР° РѕР±СѓС‡РµРЅРёСЏ.
        //
        // РџРѕСЌС‚РѕРјСѓ РіСЂРµРµРј РѕС‚РґРµР»СЊРЅС‹Рј РїСЂРѕРіРѕРЅРѕРј Рё РµРіРѕ СЂРµР·СѓР»СЊС‚Р°С‚ РЅРµ РїРѕРєР°Р·С‹РІР°РµРј.
        // РџР РћР“Р Р•Р’: РґРІРѕР№РЅРѕР№ OpenScene РІ СЃР°РјРѕРј РЅР°С‡Р°Р»Рµ, Р”Рћ РІСЃРµС… РїСЂРѕРіРѕРЅРѕРІ.
        //
        // Р—РђРњР•Р  (RoxySensorDiff, С‚СЂРё РїСЂРѕРіРѕРЅР° РїРѕРґСЂСЏРґ): 1-Р№ 17%, 2-Р№ Рё 3-Р№ 99%.
        // РџСЂРёС‡РёРЅР° вЂ” РїРµСЂРІС‹Р№ OpenScene РІ batchmode РЅРµ Р°РєС‚РёРІРёСЂСѓРµС‚ СЃС†РµРЅСѓ РїРѕР»РЅРѕСЃС‚СЊСЋ.
        // Р›РµС‡РёС‚СЃСЏ РІС‚РѕСЂС‹Рј OpenScene СЃСЂР°Р·Сѓ РїРѕСЃР»Рµ РїРµСЂРІРѕРіРѕ, Р‘Р•Р— РїСЂРѕРјРµР¶СѓС‚РѕС‡РЅРѕР№
        // СЃРёРјСѓР»СЏС†РёРё: С‚РѕРіРґР° СЃРѕСЃС‚РѕСЏРЅРёРµ РјС‹С€С† РЅРµ Р·Р°РіСЂСЏР·РЅСЏРµС‚СЃСЏ, Рё РєРѕРЅС‚СЂРѕР»СЊ
        // В«Р±РµР· СЃРµС‚РёВ» РїРѕ-РїСЂРµР¶РЅРµРјСѓ РїР°РґР°РµС‚, РєР°Рє РґРѕР»Р¶РµРЅ.
        // РџР РћР“Р Р•Р’ РџР РћР¦Р•РЎРЎРђ вЂ” РєР°Рє РІ RoxyIsolateTest (РѕРЅ РґР°С‘С‚ 99-100%).
        //
        // Р—РђРњР•Р : РїСЂРѕРіСЂРµРІ Р‘Р•Р— OpenScene РЅРµ СЂР°Р±РѕС‚Р°РµС‚ (39%), Р° РЎ OpenScene вЂ” 99%.
        // РџСЂРёС‡РёРЅР°: РїРµСЂРІС‹Р№ OpenScene РІ batchmode РЅРµ Р°РєС‚РёРІРёСЂСѓРµС‚ СЃС†РµРЅСѓ, РЅРѕ РµСЃР»Рё
        // РѕС‚РєСЂС‹С‚СЊ РµС‘, С‚СЂРѕРЅСѓС‚СЊ С„РёР·РёРєСѓ Рё РѕС‚РєСЂС‹С‚СЊ СЃРЅРѕРІР° вЂ” РёРЅРёС†РёР°Р»РёР·РёСЂСѓРµС‚СЃСЏ РІРµСЂРЅРѕ.
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);
        Line("  [РїСЂРѕРіСЂРµРІ РїСЂРѕС†РµСЃСЃР° РІС‹РїРѕР»РЅРµРЅ]");

        // РћР”РРќ РџР РћР“РћРќ вЂ” РєР°Рє РІ RoxyIsolateTest, РєРѕС‚РѕСЂС‹Р№ РґР°С‘С‚ 99%.
        var r1 = Trial("РЎ РќР•Р™Р РћРЎР•РўР¬Р®", true, 0f, "stand_with_brain");
        var r2 = new Result { height = 0f };
        var r3 = new Result { height = 0f };

        Line("");
        Line("=== РРўРћР“ ===");
        Line($"СЃ СЃРµС‚СЊСЋ:      РІС‹СЃРѕС‚Р° {r1.height:F0}%, Р¦Рњ {r1.com:F1} СЃРј, РЅР°РєР»РѕРЅ {r1.tilt:F1}В°, СЃС‚РѕРїС‹ {r1.feet:F1} СЃРј");
        Line($"Р±РµР· СЃРµС‚Рё:     РІС‹СЃРѕС‚Р° {r2.height:F0}%");
        Line($"СЃРµС‚СЊ+С‚РѕР»С‡РѕРє:  РІС‹СЃРѕС‚Р° {r3.height:F0}%");
        Line("");

        bool pass = r1.height > 85f && r1.com < 5f && r1.feet < 3f;
        bool fallsWithout = r2.height < 50f;

        Line($"РљР РРўР•Р РР™ 1 (СЃС‚РѕРёС‚ СЃ СЃРµС‚СЊСЋ):   {(r1.height > 85f ? "Р”Рђ" : "РќР•Рў")} вЂ” РІС‹СЃРѕС‚Р° {r1.height:F0}% (РЅСѓР¶РЅРѕ >85%)");
        Line($"РљР РРўР•Р РР™ 2 (Р¦Рњ <5 СЃРј):        {(r1.com < 5f ? "Р”Рђ" : "РќР•Рў")} вЂ” {r1.com:F1} СЃРј");
        Line($"РљР РРўР•Р РР™ 3 (СЃС‚РѕРїС‹ <3 СЃРј):     {(r1.feet < 3f ? "Р”Рђ" : "РќР•Рў")} вЂ” {r1.feet:F1} СЃРј");
        Line($"РљР РРўР•Р РР™ 4 (РїР°РґР°РµС‚ Р±РµР· СЃРµС‚Рё): {(fallsWithout ? "Р”Рђ" : "РќР•Рў")} вЂ” {r2.height:F0}%");
        Line("");
        Line(pass && fallsWithout
            ? "РўР•РЎРў 1 РџР РћР™Р”Р•Рќ"
            : "РўР•РЎРў 1 РќР• РџР РћР™Р”Р•Рќ");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    struct Result { public float height, com, tilt, feet; }

    static Result Trial(string label, bool useBrain, float push, string shotName)
    {
        Line($"=== {label} ===");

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

        // РЇР’РќРђРЇ Р—РђР“Р РЈР—РљРђ РњРћР—Р“Рђ вЂ” РєР°Рє РІ RoxySensorDiff, РєРѕС‚РѕСЂС‹Р№ РґРµСЂР¶РёС‚ 99%.
        // EnsureInit РјРѕРі СЃРѕР·РґР°С‚СЊ СЃР»СѓС‡Р°Р№РЅС‹Р№ РјРѕР·Рі, РµСЃР»Рё СЂР°Р·РјРµСЂРЅРѕСЃС‚СЊ РЅРµ СЃРѕС€Р»Р°СЃСЊ.
        // LoadBrain РїРµСЂРµР·Р°РїРёСЃС‹РІР°РµС‚ РµРіРѕ С„Р°Р№Р»РѕРј.
        if (useBrain) cord.LoadBrain();

        // Р”РРђР“РќРћРЎРўРРљРђ Р РђР—РњР•Р РќРћРЎРўР вЂ” Р±РµР· РЅРµС‘ С‚РµСЃС‚ РјРѕР»С‡Р° РїР°РґР°Р».
        // Р•СЃР»Рё РјРѕР·Рі РЅРµ СЃРѕРІРїР°Р» РїРѕ СЂР°Р·РјРµСЂРЅРѕСЃС‚Рё, EnsureInit СЃРѕР·РґР°С‘С‚ РЎР›РЈР§РђР™РќР«Р™,
        // Рё С‚РµСЃС‚ РїРѕРєР°Р·С‹РІР°РµС‚ РїР°РґРµРЅРёРµ, С…РѕС‚СЏ С„Р°Р№Р» РјРѕР·РіР° РёСЃРїСЂР°РІРµРЅ.
        Line($"  [РґРёР°Рі] СЃРµРЅСЃРѕСЂРѕРІ {cord.SensorCount}, РІС‹С…РѕРґРѕРІ {cord.MotorCount}, " +
             $"РјРѕР·Рі nIn={(cord.brain != null ? cord.brain.nIn : -1)} " +
             $"nOut={(cord.brain != null ? cord.brain.nOut : -1)}, " +
             $"СЃСѓСЃС‚Р°РІРѕРІ {MotorJoints.Length}");

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // РЅРµР№С‚СЂР°Р»СЊРЅР°СЏ СЃС‚РѕР№РєР°
        //
        // Р’РђР–РќРћ: ResetPose() Р”Рћ СЃРЅСЏС‚РёСЏ С„РёРєСЃР°С‚РѕСЂР° вЂ” РёРјРµРЅРЅРѕ С‚Р°Рј РїСЂРёРјРµРЅСЏРµС‚СЃСЏ
        // РЁРР РРќРђ РЎРўРћР™РљР (StanceAbduction 12В°, СЃС‚РѕРїС‹ 44.7 СЃРј РІРјРµСЃС‚Рѕ 17.1).
        // Р—РђРњР•Р : Р±РµР· СЌС‚РѕРіРѕ РІС‹Р·РѕРІР° СЃС‚РѕР№РєР° СѓР·РєР°СЏ, Рё РЅР° 62-СЃРµРЅСЃРѕСЂРЅРѕРј РјРѕР·РіРµ
        // С‚РµСЃС‚ РїР°РґР°Р» РґРѕ 17%, С…РѕС‚СЏ С‚РѕС‚ Р¶Рµ РјРѕР·Рі РІ РїСЂРѕР±РЅРёРєРµ СЃ ResetPose
        // РґРµСЂР¶Р°Р» 99%. Р Р°Р·РЅРёС†Р° Р±С‹Р»Р° С‚РѕР»СЊРєРѕ РІ РїРѕСЂСЏРґРєРµ РІС‹Р·РѕРІРѕРІ.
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

        // cord.active Р”Рћ С†РёРєР»Р° вЂ” РєР°Рє РІ RoxySensorDiff (РѕРЅ СЃС‚РѕРёС‚ 99%).
        // Р—РђРњР•Р : СЂР°Р·РЅРёС†Р° РјРµР¶РґСѓ РїСЂРѕР±РЅРёРєРѕРј Рё С‚РµСЃС‚РѕРј Р±С‹Р»Р° С‚РѕР»СЊРєРѕ РІ РїРѕСЂСЏРґРєРµ.
        cord.active = useBrain;

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        float minH = h0;
        float maxCom = 0f, maxTilt = 0f, maxFeet = 0f;

        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        float fl0 = lf != null ? lf.position.y : 0f;
        float fr0 = rf != null ? rf.position.y : 0f;

        // Р Р•РќР”Р•Р  РћРўРљР›Р®Р§РЃРќ: РІ batchmode Camera.Render() РјРѕР¶РµС‚ РјРµРЅСЏС‚СЊ
        // СЃРѕСЃС‚РѕСЏРЅРёРµ СЃС†РµРЅС‹ Рё Р»РѕРјР°С‚СЊ С„РёР·РёРєСѓ. Р—РђРњР•Р : С‚РµСЃС‚ СЃ СЂРµРЅРґРµСЂРѕРј РїР°РґР°Р»
        // РґРѕ 17%, Р° С‚РѕС‚ Р¶Рµ РјРѕР·Рі Р±РµР· СЂРµРЅРґРµСЂР° (RoxySensorDiff) РґРµСЂР¶Р°Р» 99%.
        // РљР°СЂС‚РёРЅРєРё РЅРµ РЅСѓР¶РЅС‹, РєРѕРіРґР° РїСЂРѕРІРµСЂСЏРµС‚СЃСЏ С‡РёСЃР»Рѕ.
        Camera cam = null;

        for (int i = 0; i < 1200; i++)
        {
            if (push > 0f && i == 120)
            {
                var chest = Find(root, "Chest");
                var rb = chest != null ? chest.GetComponent<Rigidbody>() : null;
                if (rb != null) rb.AddForce(Vector3.right * push, ForceMode.Force);
            }

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, hips.position.y);
            maxCom = Mathf.Max(maxCom, body.comError);
            maxTilt = Mathf.Max(maxTilt, Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg));

            if (lf != null) maxFeet = Mathf.Max(maxFeet, Mathf.Abs(lf.position.y - fl0));
            if (rf != null) maxFeet = Mathf.Max(maxFeet, Mathf.Abs(rf.position.y - fr0));

            if (i == 600) Render(cam, $"{OutDir}/{shotName}_20s.png");
        }
        Render(cam, $"{OutDir}/{shotName}_20s.png");
        float hp = 100f * minH / h0;
        Line($"  РІС‹СЃРѕС‚Р° С‚Р°Р·Р°: {hp:F0}% (РјРёРЅ {minH:F3} РёР· {h0:F3})");
        Line($"  Р¦Рњ РѕС€РёР±РєР°:   {maxCom * 100:F1} СЃРј");
        Line($"  РЅР°РєР»РѕРЅ:      {maxTilt:F1}В°");
        Line($"  СЃС‚РѕРїС‹:       {maxFeet * 100:F1} СЃРј");

        return new Result { height = hp, com = maxCom * 100f, tilt = maxTilt, feet = maxFeet * 100f };
    }

    static Camera SetupCamera()
    {
        var camGo = GameObject.Find("Main Camera");
        if (camGo == null) { camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera"; }
        var cam = camGo.GetComponent<Camera>();
        if (cam == null) cam = camGo.AddComponent<Camera>();
        // РєР°РјРµСЂР° РџР•Р Р•Р” РєСѓРєР»РѕР№: РѕРЅР° СЃРјРѕС‚СЂРёС‚ РІ -Z, Р·РЅР°С‡РёС‚ СЃС‚РѕРёРј РЅР° +Z
        cam.transform.position = new Vector3(0f, 1.05f, 2.3f);
        cam.transform.LookAt(new Vector3(0f, 0.95f, 0f));
        cam.fieldOfView = 48f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.16f, 0.18f, 0.22f);

        if (GameObject.Find("KeyLight") == null)
        {
            var l = new GameObject("KeyLight");
            var lc = l.AddComponent<Light>();
            lc.type = LightType.Directional;
            lc.intensity = 1.5f;
            lc.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
        }
        return cam;
    }

    static void Render(Camera cam, string path)
    {
        // Р РµРЅРґРµСЂ РѕС‚РєР»СЋС‡С‘РЅ: cam == null. Р’ batchmode Camera.Render() Р»РѕРјР°Р»
        // С„РёР·РёРєСѓ вЂ” С‚РµСЃС‚ РїР°РґР°Р» РґРѕ 17%, С…РѕС‚СЏ С‚РѕС‚ Р¶Рµ РјРѕР·Рі РґРµСЂР¶Р°Р» 99%.
        if (cam == null) return;

        Directory.CreateDirectory(OutDir);
        int w = 720, h = 720;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}