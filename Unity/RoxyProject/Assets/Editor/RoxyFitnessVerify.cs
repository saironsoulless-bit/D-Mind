using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РџР РћР’Р•Р РљРђ: РќР• РђР РўР•Р¤РђРљРў Р›Р Р¤РРўРќР•РЎ 0.997.
///
/// РћР±СѓС‡РµРЅРёРµ РґР°Р»Рѕ 0.997 СЃ РїРµСЂРІРѕРіРѕ РїРѕРєРѕР»РµРЅРёСЏ вЂ” РІСЃРµ РєРѕРјРїРѕРЅРµРЅС‚С‹ РёРґРµР°Р»СЊРЅС‹.
/// Р­С‚Рѕ РїРѕРґРѕР·СЂРёС‚РµР»СЊРЅРѕ: Р»РёР±Рѕ РґРµС‚РµСЂРјРёРЅРёР·Рј РІС‹Р»РµС‡РёР» РІСЃС‘, Р»РёР±Рѕ РїРѕР·Р° РїРѕРєРѕСЏ
/// В«Р·Р°Р»РёРїР»Р°В» Рё РєСѓРєР»Р° РїСЂРѕСЃС‚Рѕ СЃС‚РѕРёС‚ РІ Р·Р°С…РІР°С‡РµРЅРЅРѕР№ РїРѕР·Рµ Р±РµР· СЂРµР°Р»СЊРЅРѕР№ СЂР°Р±РѕС‚С‹.
///
/// РџСЂРѕРІРµСЂСЏРµРј:
///   1. СЂРµР°Р»СЊРЅРѕ Р»Рё СЃРµС‚СЊ С‡С‚Рѕ-С‚Рѕ РґРµР»Р°РµС‚ (РјРµРЅСЏСЋС‚СЃСЏ Р»Рё РІС‹С…РѕРґС‹)
///   2. РїР°РґР°РµС‚ Р»Рё РѕРЅР° Р‘Р•Р— СЃРµС‚Рё (РєРѕРЅС‚СЂРѕР»СЊ)
///   3. СЃС‚РѕРёС‚ Р»Рё РѕРЅР°, РµСЃР»Рё РїРѕРґС‚РѕР»РєРЅСѓС‚СЊ
///   4. РєР°РєРёРµ СЃРёР»С‹ СЂРµР°Р»СЊРЅРѕ РїРѕРґР°СЋС‚СЃСЏ
/// </summary>
public static class RoxyFitnessVerify
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/fitness_verify.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/РџСЂРѕРІРµСЂРєР° С„РёС‚РЅРµСЃР°")]
    public static void Run()
    {
        R.Clear();
        Line($"# РџР РћР’Р•Р РљРђ Р¤РРўРќР•РЎРђ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        Line($"РјРѕР·Рі: {(File.Exists(brainPath) ? "РµСЃС‚СЊ" : "РќР•Рў")}");

        // --- 1. РЎ РЎР•РўР¬Р® ---
        Line("");
        Line("=== 1. РЎ РќР•Р™Р РћРЎР•РўР¬Р® (10 СЃ) ===");
        RunTrial(true, 0f);

        // --- 2. Р‘Р•Р— РЎР•РўР (РєРѕРЅС‚СЂРѕР»СЊ) ---
        Line("");
        Line("=== 2. Р‘Р•Р— РЎР•РўР (РєРѕРЅС‚СЂРѕР»СЊ, РґРѕР»Р¶РЅР° СѓРїР°СЃС‚СЊ) ===");
        RunTrial(false, 0f);

        // --- 3. РЎ РЎР•РўР¬Р® + РўРћР›Р§РћРљ ---
        Line("");
        Line("=== 3. РЎ РЎР•РўР¬Р® + РўРћР›Р§РћРљ 200 Рќ РІР±РѕРє ===");
        RunTrial(true, 200f);

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void RunTrial(bool useBrain, float pushForce)
    {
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
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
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

        cord.active = useBrain;

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        float minH = h0;
        float maxCom = 0f, maxTilt = 0f;

        // СЃС‚Р°С‚РёСЃС‚РёРєР° РїРѕ РІС‹С…РѕРґР°Рј СЃРµС‚Рё
        float outMin = 999f, outMax = -999f;
        float forceSum = 0f; int forceN = 0;

        for (int i = 0; i < 600; i++)
        {
            if (pushForce > 0f && i == 180)
            {
                var chest = Find(root, "Chest");
                if (chest != null)
                {
                    var rb = chest.GetComponent<Rigidbody>();
                    if (rb != null) rb.AddForce(Vector3.right * pushForce, ForceMode.Force);
                }
            }

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, hips.position.y);
            maxCom = Mathf.Max(maxCom, body.comError);
            maxTilt = Mathf.Max(maxTilt, Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg));

            if (useBrain && cord.lastMotor != null)
            {
                foreach (var v in cord.lastMotor)
                {
                    outMin = Mathf.Min(outMin, v);
                    outMax = Mathf.Max(outMax, v);
                }
                // СЃСѓРјРјР° СЂРµР°Р»СЊРЅС‹С… СЃРёР» РїСЂРёРІРѕРґРѕРІ
                foreach (var m in mus.All)
                {
                    forceSum += m.joint.slerpDrive.maximumForce;
                    forceN++;
                }
            }
        }

        float hPct = 100f * minH / h0;
        Line($"  РІС‹СЃРѕС‚Р°: {hPct:F0}%   Р¦Рњ РјР°РєСЃ: {maxCom * 100:F1} СЃРј   РЅР°РєР»РѕРЅ РјР°РєСЃ: {maxTilt:F1}В°");
        if (useBrain)
        {
            Line($"  РІС‹С…РѕРґС‹ СЃРµС‚Рё: РѕС‚ {outMin:F2} РґРѕ {outMax:F2} (РґРёР°РїР°Р·РѕРЅ {outMax - outMin:F2})");
            Line($"  СЃСЂРµРґРЅСЏСЏ СЃРёР»Р° РїСЂРёРІРѕРґР°: {(forceN > 0 ? forceSum / forceN : 0f):F0} РќВ·Рј");
        }
        Line($"  Р’Р•Р Р”РРљРў: {(hPct > 85f ? "РЎРўРћРРў" : "РЈРџРђР›Рђ")}");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}