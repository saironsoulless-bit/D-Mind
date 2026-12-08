using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РџРћРЁРђР“РћР’РћР• РЎР РђР’РќР•РќРР•: РїРѕС‡РµРјСѓ 62-СЃРµРЅСЃРѕСЂРЅС‹Р№ РјРѕР·Рі РїР°РґР°РµС‚, Р° 58-СЃРµРЅСЃРѕСЂРЅС‹Р№ СЃС‚РѕРёС‚.
///
/// РўС‘РїР»С‹Р№ СЃС‚Р°СЂС‚ РїСЂРѕРІРµСЂРµРЅ: СЂР°СЃС…РѕР¶РґРµРЅРёРµ 0.000000 РЅР° СЃРёРЅС‚РµС‚РёС‡РµСЃРєРѕРј РІС…РѕРґРµ.
/// Р—РЅР°С‡РёС‚ РїСЂРѕР±Р»РµРјР° РќР• РІ РІРµСЃР°С…, Р° РІ С‚РѕРј, Р§РўРћ СЂРµР°Р»СЊРЅРѕ РїСЂРёС…РѕРґРёС‚ СЃ РґР°С‚С‡РёРєРѕРІ.
///
/// РџРµС‡Р°С‚Р°РµРј РїРµСЂРІС‹Рµ 20 С€Р°РіРѕРІ СЃРёРјСѓР»СЏС†РёРё РґР»СЏ РѕР±РѕРёС… РјРѕР·РіРѕРІ:
///   вЂў РІС‹СЃРѕС‚Сѓ С‚Р°Р·Р°;
///   вЂў РїРµСЂРІС‹Рµ 12 СЃРµРЅСЃРѕСЂРѕРІ (РѕР±С‰РёРµ);
///   вЂў СЃРµРЅСЃРѕСЂС‹ РѕСЃСЏР·Р°РЅРёСЏ Рё С„Р°Р·С‹ вЂ” РіРґРµ РјРѕР¶РµС‚ Р±С‹С‚СЊ СЃРґРІРёРі.
/// Р•СЃР»Рё СЃРµРЅСЃРѕСЂС‹ СЂР°СЃС…РѕРґСЏС‚СЃСЏ вЂ” РІРёРґРЅРѕ, РЅР° РєР°РєРѕРј РёРЅРґРµРєСЃРµ.
/// </summary>
public static class RoxySensorDiff
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/sensor_diff.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder",
    };

    [MenuItem("Roxy/РЎСЂР°РІРЅРµРЅРёРµ СЃРµРЅСЃРѕСЂРѕРІ 58 vs 62")]
    public static void Run()
    {
        R.Clear();
        Line($"# РЎР РђР’РќР•РќРР• РЎР•РќРЎРћР РћР’  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // РџР РћР“РћРќ Р’ РўРћРњ Р–Р• РџРћР РЇР”РљР•, Р§РўРћ Р’ РўР•РЎРўР•: СЃРЅР°С‡Р°Р»Р° Р±РµР· СЃРµС‚Рё,
        // РїРѕС‚РѕРј СЃ СЃРµС‚СЊСЋ. Р•СЃР»Рё С‚СЂРµС‚РёР№ РїСЂРѕРіРѕРЅ РїР°РґР°РµС‚ вЂ” РґРµР»Рѕ РІ СЃРѕСЃС‚РѕСЏРЅРёРё СЃС†РµРЅС‹,
        // РєРѕС‚РѕСЂРѕРµ РѕСЃС‚Р°С‘С‚СЃСЏ РѕС‚ РїСЂРµРґС‹РґСѓС‰РµРіРѕ РїСЂРѕРіРѕРЅР°.
        Probe("1-Р№: Р±РµР· СЃРµС‚Рё", "C:/SAIRON/Roxy/Brain/roxy_brain.json", 10);
        Probe("2-Р№: СЃ СЃРµС‚СЊСЋ", "C:/SAIRON/Roxy/Brain/roxy_brain.json", 10);
        Probe("3-Р№: СЃ СЃРµС‚СЊСЋ", "C:/SAIRON/Roxy/Brain/roxy_brain.json", 10);

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Probe(string label, string brainPath, int jointCount)
    {
        Line($"=== {label} ({jointCount} СЃСѓСЃС‚Р°РІРѕРІ) ===");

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

        // Р’РђР–РќРћ: СЃРїРёСЃРѕРє СЃСѓСЃС‚Р°РІРѕРІ Р·Р°РІРёСЃРёС‚ РѕС‚ СЂР°Р·РјРµСЂР° РјРѕР·РіР°!
        var joints = new string[jointCount];
        Array.Copy(MotorJoints, joints, Mathf.Min(jointCount, MotorJoints.Length));

        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = joints;
        cord.brainPath = brainPath;
        cord.EnsureInit();
        cord.LoadBrain();

        Line($"  SensorCount={cord.SensorCount}, РјРѕР·Рі nIn={(cord.brain != null ? cord.brain.nIn : -1)} " +
             $"nOut={(cord.brain != null ? cord.brain.nOut : -1)}");
        Line($"  MotorCount={cord.MotorCount}");

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line("  РњРћР—Р“ РќР• РЎРћР’РџРђР› РџРћ Р РђР—РњР•Р РќРћРЎРўР вЂ” Р±СѓРґРµС‚ СЃР»СѓС‡Р°Р№РЅС‹Р№!");
            Line("");
            return;
        }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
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

        for (int i = 0; i < 1200; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            if (i == 0 || i == 60 || i == 300 || i == 600 || i == 900 || i == 1199)
            {
                float pct = 100f * rig.pelvis.position.y / h0;
                var s = cord.lastSensors;
                var o = cord.lastMotor;
                Line($"  С€Р°Рі {i,3}: С‚Р°Р· {pct,5:F0}%");
                if (s != null)
                {
                    var sb = new StringBuilder("    СЃРµРЅСЃРѕСЂС‹ 0..11: ");
                    for (int q = 0; q < Mathf.Min(12, s.Length); q++) sb.Append($"{s[q],5:F2}");
                    Line(sb.ToString());
                    sb = new StringBuilder($"    СЃРµРЅСЃРѕСЂС‹ {s.Length - 8}..{s.Length - 1}: ");
                    for (int q = Mathf.Max(0, s.Length - 8); q < s.Length; q++) sb.Append($"{s[q],5:F2}");
                    Line(sb.ToString());
                }
                if (o != null)
                {
                    var sb = new StringBuilder("    РІС‹С…РѕРґС‹ 0..7: ");
                    for (int q = 0; q < Mathf.Min(8, o.Length); q++) sb.Append($"{o[q],6:F2}");
                    Line(sb.ToString());
                }
            }
        }

        float endPct = 100f * rig.pelvis.position.y / h0;
        Line($"  РРўРћР“: РєРѕРЅРµС‡РЅР°СЏ РІС‹СЃРѕС‚Р° {endPct:F0}%");
        Line("");
    }
}