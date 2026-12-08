using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р РђРЎРЎРўРђР’РРўР¬ РЎРўРћРџР« РќРђ РЁРР РРќРЈ РџР›Р•Р§ вЂ” Р Р—РђРњР•Р РРўР¬, Р§РўРћ РџР•Р Р•РќРћРЎ РџРћРЁРЃР›.
///
/// Р—РђРљРђР—Р§РРљ: В«РґР»СЏ РїРµСЂРµРЅРѕСЃР° РЅСѓР¶РЅРѕ СЂР°СЃСЃС‚Р°РІРёС‚СЊ РЅРѕРіРё РЅР° С€РёСЂРёРЅРµ РїР»РµС‡ Рё СЃРјРѕС‚СЂРµС‚СЊ,
/// С‡С‚РѕР±С‹ С‚Р°Р· Рё СЃРїРёРЅР°, РѕСЃС‚Р°РІР°СЏСЃСЊ РІ РїСЂСЏРјРѕРј РїРѕР»РѕР¶РµРЅРёРё, РїРµСЂРµРјРµС‰Р°Р»РёСЃСЊ РѕС‚ РѕРґРЅРѕР№
/// РЅРѕРіРё Рє РґСЂСѓРіРѕР№В».
///
/// Р—РђРњР•Р  (stance_width): СЃС‚РѕРїС‹ 17.1 СЃРј, РїР»РµС‡Рё 22.8 СЃРј вЂ” СЃС‚РѕР№РєР° РЈР–Р• РїР»РµС‡
/// РІ 1.3 СЂР°Р·Р°. РџСЂРѕРІРµСЂСЏРµРј РіРёРїРѕС‚РµР·Сѓ: СЂР°Р·РІРµРґС‘Рј СЃС‚РѕРїС‹ РѕС‚РІРµРґРµРЅРёРµРј Р±С‘РґРµСЂ РЅР°
/// В±11.4 СЃРј (РїРѕРґ РїР»РµС‡Рё), Рё РїРѕСЃРјРѕС‚СЂРёРј, РґР°С‘С‚ Р»Рё СЌС‚Рѕ РїРµСЂРµРЅРѕСЃ РІРµСЃР° Р‘Р•Р— РЅР°РєР»РѕРЅР°.
///
/// РњРµСЂСЏРµРј С‚СЂРё РІРµС‰Рё РѕРґРЅРѕРІСЂРµРјРµРЅРЅРѕ:
///   1. РґРѕР»СЏ РІРµСЃР° РЅР° Р»РµРІРѕР№/РїСЂР°РІРѕР№ РЅРѕРіРµ (РґРёР°РїР°Р·РѕРЅ = Р°РјРїР»РёС‚СѓРґР° РїРµСЂРµРЅРѕСЃР°);
///   2. РЅР°РєР»РѕРЅ С‚Р°Р·Р° (РґРѕР»Р¶РµРЅ РѕСЃС‚Р°РІР°С‚СЊСЃСЏ РјР°Р»С‹Рј вЂ” С‚Р°Р· РїСЂСЏРјРѕР№);
///   3. РЅР°РєР»РѕРЅ РєРѕСЂРїСѓСЃР° РІРїРµСЂС‘Рґ/РІР±РѕРє.
/// </summary>
public static class RoxyWideStanceProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    const string OutLog = "C:/SAIRON/Roxy/Docs/wide_stance.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/РЁРёСЂРѕРєР°СЏ СЃС‚РѕР№РєР° Рё РїРµСЂРµРЅРѕСЃ")]
    public static void Run()
    {
        R.Clear();
        Line($"# РЁРР РћРљРђРЇ РЎРўРћР™РљРђ Р РџР•Р Р•РќРћРЎ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("РЎС‚РѕРїС‹ СЂР°Р·РІРѕРґРёРј РѕС‚РІРµРґРµРЅРёРµРј Р±С‘РґРµСЂ РґРѕ С€РёСЂРёРЅС‹ РїР»РµС‡, Р·Р°С‚РµРј РєР°С‡Р°РµРј");
        Line("РІРµСЃ РІ СЃС‚РѕСЂРѕРЅС‹ Рё СЃРјРѕС‚СЂРёРј: РёРґС‘С‚ РїРµСЂРµРЅРѕСЃ, Рё РѕСЃС‚Р°С‘С‚СЃСЏ Р»Рё С‚Р°Р· РїСЂСЏРјС‹Рј?");
        Line("");
        Line($"{"СЂРёСЃСѓРЅРѕРє",-14} | {"С€РёСЂРёРЅР° СЃС‚РѕРї",12} | {"РІРµСЃ L",-14} | {"Р°РјРїР»РёС‚СѓРґР°",9} | {"РЅР°РєР»РѕРЅ С‚Р°Р·Р°",11}");
        Line("---------------|--------------|----------------|-----------|------------");

        // 1) РєР°Рє РµСЃС‚СЊ
        var a = Trial(0f);
        Line($"{"РєР°Рє РµСЃС‚СЊ",-14} | {a.feet * 100,10:F1}СЃРј | " +
             $"{a.minShare:F2}..{a.maxShare:F2} | {a.amp * 100,7:F0}% | {a.tilt,9:F1}В°");

        // 2) СЂР°Р·РІРµРґРµРЅС‹ РѕС‚РІРµРґРµРЅРёРµРј Р±С‘РґРµСЂ
        var b = Trial(12f);
        Line($"{"РѕС‚РІРµРґРµРЅС‹ 12В°",-14} | {b.feet * 100,10:F1}СЃРј | " +
             $"{b.minShare:F2}..{b.maxShare:F2} | {b.amp * 100,7:F0}% | {b.tilt,9:F1}В°");

        var c = Trial(20f);
        Line($"{"РѕС‚РІРµРґРµРЅС‹ 20В°",-14} | {c.feet * 100,10:F1}СЃРј | " +
             $"{c.minShare:F2}..{c.maxShare:F2} | {c.amp * 100,7:F0}% | {c.tilt,9:F1}В°");

        Line("");
        Line("РђРјРїР»РёС‚СѓРґР° = СЂР°Р·РјР°С… РґРѕР»Рё РІРµСЃР°. РќР°РєР»РѕРЅ С‚Р°Р·Р° вЂ” СЃСЂРµРґРЅРёР№ Р·Р° РїСЂРѕРіРѕРЅ.");
        Line("");
        if (c.amp > a.amp * 1.5f)
            Line("Р’Р«Р’РћР”: С€РёСЂРѕРєР°СЏ СЃС‚РѕР№РєР° Р”РђРЃРў Р±РѕР»СЊС€Рµ РїРµСЂРµРЅРѕСЃР° вЂ” РіРёРїРѕС‚РµР·Р° РІРµСЂРЅР°.");
        else
            Line("Р’Р«Р’РћР”: С€РёСЂРёРЅР° СЃС‚РѕР№РєРё СЃР°РјР° РїРѕ СЃРµР±Рµ РїРµСЂРµРЅРѕСЃ РЅРµ РґР°С‘С‚ вЂ”");
        Line("Р·РЅР°С‡РёС‚ РЅСѓР¶РЅР° РЅР°РіСЂР°РґР° Р·Р° РїРµСЂРµРЅРѕСЃ РџР Р РЈРЎР›РћР’РР РїСЂСЏРјРѕРіРѕ С‚Р°Р·Р°,");
        Line("РёРЅР°С‡Рµ СЃРµС‚СЊ Р±СѓРґРµС‚ РЅР°РєР»РѕРЅСЏС‚СЊСЃСЏ РІРјРµСЃС‚Рѕ РїРµСЂРµРЅРѕСЃР°.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    struct StanceResult
    {
        public float feet, minShare, maxShare, amp, tilt;
    }

    static StanceResult Trial(float abductDeg)
    {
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
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();

        // Р РђР—Р’Р•РЎРўР Р‘РЃР”Р Рђ: РѕС‚РІРµРґРµРЅРёРµ С‡РµСЂРµР· Р±РѕРєРѕРІСѓСЋ РѕСЃСЊ (SetTarget2D)
        if (abductDeg > 0f)
        {
            mus.RestoreAll();
            mus.SetTarget2D("Left leg", 0f, abductDeg);
            mus.SetTarget2D("Right leg", 0f, -abductDeg);
            for (int i = 0; i < 40; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        }

        for (int w = 0; w < 5; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();
        cord.active = true;

        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        float feet = (lf != null && rf != null) ? rf.position.x - lf.position.x : 0f;

        float minS = 1f, maxS = 0f, tiltSum = 0f;
        int n = 0;

        for (int i = 0; i < 900; i++)
        {
            // РєР°С‡Р°РµРј РІРµСЃ РІ СЃС‚РѕСЂРѕРЅС‹ РІСЂСѓС‡РЅСѓСЋ вЂ” РїСЂРѕРІРµСЂСЏРµРј РњР•РҐРђРќРР§Р•РЎРљРЈР® РІРѕР·РјРѕР¶РЅРѕСЃС‚СЊ
            float ab = abductDeg > 0f
                ? Mathf.Sin(i * (1f / 60f) * 2f * Mathf.PI * 0.2f) * abductDeg
                : 0f;
            if (abductDeg > 0f)
            {
                mus.SetTarget2D("Left leg", 0f, abductDeg + ab);
                mus.SetTarget2D("Right leg", 0f, -abductDeg + ab);
            }

            cord.Think(1f / 60f);
            if (abductDeg > 0f)
            {
                mus.SetTarget2D("Left leg", 0f, abductDeg + ab);
                mus.SetTarget2D("Right leg", 0f, -abductDeg + ab);
            }
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            if (i > 60)
            {
                float wl = skin.weightLeft, wr = skin.weightRight;
                if (wl + wr > 1f)
                {
                    float s = wl / (wl + wr);
                    if (s < minS) minS = s;
                    if (s > maxS) maxS = s;
                }
                tiltSum += Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg);
                n++;
            }
        }

        return new StanceResult
        {
            feet = feet,
            minShare = minS,
            maxShare = maxS,
            amp = maxS - minS,
            tilt = n > 0 ? tiltSum / n : 0f,
        };
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}