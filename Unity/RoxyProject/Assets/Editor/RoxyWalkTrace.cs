using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РўР РђРЎРЎРР РћР’РљРђ РҐРћР”Р¬Р‘Р«: РєРѕРіРґР° РёРјРµРЅРЅРѕ РѕРЅР° РїР°РґР°РµС‚.
///
/// Р—РђРњР•Р  (walk_test): РѕР±СѓС‡РµРЅРЅС‹Р№ РјРѕР·Рі РїСЂРѕС…РѕРґРёС‚ 102 СЃРј РІРїРµСЂС‘Рґ Р·Р° 10 СЃ вЂ”
/// СЌС‚Рѕ РЅР°СЃС‚РѕСЏС‰Р°СЏ С…РѕРґСЊР±Р°, РЅРµ С‚РѕРїС‚Р°РЅРёРµ. РќРѕ РјРёРЅРёРјР°Р»СЊРЅР°СЏ РІС‹СЃРѕС‚Р° 12%, С‚Рѕ РµСЃС‚СЊ
/// РІ РєРѕРЅС†Рµ РѕРЅР° РїР°РґР°РµС‚. РќР°РґРѕ РїРѕРЅСЏС‚СЊ Р“Р”Р•: СЃСЂР°Р·Сѓ, РІ СЃРµСЂРµРґРёРЅРµ РёР»Рё РЅР° С„РёРЅРёС€Рµ.
///
/// РџРёС€РµРј РїРѕСЃРµРєСѓРЅРґРЅРѕ: СЃРјРµС‰РµРЅРёРµ РІРїРµСЂС‘Рґ, РІС‹СЃРѕС‚Р°, РЅР°РєР»РѕРЅ, РїСѓС‚СЊ СЃС‚РѕРї.
/// </summary>
public static class RoxyWalkTrace
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/walk_trace.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_trained.json";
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

    [MenuItem("Roxy/РўСЂР°СЃСЃРёСЂРѕРІРєР° С…РѕРґСЊР±С‹")]
    public static void Run()
    {
        R.Clear();
        Line($"# РўР РђРЎРЎРР РћР’РљРђ РҐРћР”Р¬Р‘Р«  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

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

        float h0 = rig.pelvis.position.y;
        Vector3 hip0 = rig.pelvis.position;
        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        float phase = 0f;

        Line($"РёСЃС…РѕРґРЅР°СЏ РІС‹СЃРѕС‚Р° С‚Р°Р·Р°: {h0:F3} Рј");
        Line("");
        Line($"{"t",3} | {"РІРїРµСЂС‘Рґ",8} | {"РІС‹СЃРѕС‚Р°",8} | {"РЅР°РєР»РѕРЅ",7} | {"Р¦Рњ",7}");
        Line("----|----------|----------|---------|--------");

        for (int i = 0; i < 1200; i++)   // 20 СЃРµРєСѓРЅРґ
        {
            phase += 1f / 60f;
            if (cord != null && gait != null)
                cord.gaitPhase = Mathf.Repeat(phase / Mathf.Max(0.01f, gait.Duration), 1f);

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            if (i % 30 == 0)
            {
                float fwd = Vector3.Dot(rig.pelvis.position - hip0, Vector3.forward);
                float pct = 100f * rig.pelvis.position.y / h0;
                float tilt = Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg);
                Line($"{i / 60f,3:F0} | {fwd * 100,6:F1}СЃРј | {pct,6:F0}% | {tilt,5:F1}В° | {body.comError * 100,5:F1}СЃРј");
            }
        }

        Line("");
        float endFwd = Vector3.Dot(rig.pelvis.position - hip0, Vector3.forward);
        Line($"РРўРћР“: РїСЂРѕС€Р»Р° {endFwd * 100:F0} СЃРј Р·Р° 20 СЃ");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}