using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РџР РРЎР•Р”: РїРѕР»РЅС‹Р№ С†РёРєР» РІРЅРёР· Рё РІРІРµСЂС…, Р±РµР· РїР°РґРµРЅРёСЏ РЅР° РєРѕР»РµРЅРё.
///
/// Р—РђРљРђР—Р§РРљ: В«РїСѓСЃС‚СЊ СЃРґРµР»Р°РµС‚ РёР· РїРѕР»РѕР¶РµРЅРёСЏ СЃС‚РѕСЏ РїРѕР»РЅС‹Р№ РїСЂРёСЃРµРґ Рё РІРµСЂРЅС‘С‚СЃСЏ
/// РѕР±СЂР°С‚РЅРѕ, РїСЂРёС‡С‘Рј РЅРµ СѓРїР°Р»Р° РЅР° РєРѕР»РµРЅРё Рё РІСЃС‚Р°Р»Р°, Р° РёРјРµРЅРЅРѕ РїРѕР»РЅС‹Р№ СЃРїРµРєС‚СЂ
/// СЂР°Р±РѕС‚С‹ РјС‹С€С† вЂ” РґРµСЂР¶Р°С‚ Рё РїСЂРё РґРІРёР¶РµРЅРёРё РІРЅРёР·, Рё РїСЂРё РґРІРёР¶РµРЅРёРё РІРІРµСЂС…В».
///
/// Р—РђРњР•Р  (knee_bend) РїРѕРґС‚РІРµСЂРґРёР», С‡С‚Рѕ РјРµС…Р°РЅРёРєР° РµСЃС‚СЊ:
///   С†РµР»СЊ -80В° -> РєРѕР»РµРЅРѕ 83В°, С‚Р°Р· РѕРїСѓСЃРєР°РµС‚СЃСЏ 0.877 -> 0.702
/// РўРѕ РµСЃС‚СЊ РїСЂРёСЃРµСЃС‚СЊ РѕРЅР° РњРћР–Р•Рў С„РёР·РёС‡РµСЃРєРё. Р’РѕРїСЂРѕСЃ вЂ” СѓРґРµСЂР¶РёС‚ Р»Рё СЂР°РІРЅРѕРІРµСЃРёРµ.
///
/// РџСЂРѕРІРµСЂСЏРµРј С‚СЂРё С„Р°Р·С‹:
///   1. Р’РќРР—: РѕРїСѓСЃРєР°РЅРёРµ С‚Р°Р·Р° РґРѕ С†РµР»РµРІРѕР№ РіР»СѓР±РёРЅС‹;
///   2. Р”Р•Р Р–РђРўР¬: СѓРґРµСЂР¶Р°РЅРёРµ РІ РЅРёР¶РЅРµР№ С‚РѕС‡РєРµ 1 СЃРµРєСѓРЅРґСѓ;
///   3. Р’Р’Р•Р РҐ: РІРѕР·РІСЂР°С‚ РІ СЃС‚РѕР№РєСѓ.
/// РљСЂРёС‚РµСЂРёРё: С‚Р°Р· РѕРїСѓСЃС‚РёР»СЃСЏ Рё РІРµСЂРЅСѓР»СЃСЏ, РєРѕР»РµРЅРё РіРЅСѓР»РёСЃСЊ, РєСѓРєР»Р° РЅРµ СѓРїР°Р»Р°,
/// СЃС‚РѕРїС‹ РЅРµ РѕС‚СЂС‹РІР°Р»РёСЃСЊ.
/// </summary>
public static class RoxySquatTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    const string OutLog = "C:/SAIRON/Roxy/Docs/squat.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/РўРµСЃС‚ РїСЂРёСЃРµРґР°")]
    public static void Run()
    {
        R.Clear();
        Line($"# РўР•РЎРў РџР РРЎР•Р”Рђ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("РўСЂРё С„Р°Р·С‹: РІРЅРёР·, СѓРґРµСЂР¶Р°РЅРёРµ, РІРІРµСЂС…. РљСѓРєР»Р° РЅРµ РґРѕР»Р¶РЅР° СѓРїР°СЃС‚СЊ.");
        Line("");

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
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        float lf0 = lf.position.y, rf0 = rf.position.y;

        Line($"РёСЃС…РѕРґРЅРѕ: С‚Р°Р· {h0:F3} Рј, СЃС‚РѕРїР° L {lf0:F3}, R {rf0:F3}");
        Line("");
        Line($"{"С„Р°Р·Р°",-12} | {"С‚Р°Р· Y",7} | {"С‚Р°Р· %",6} | {"РєРѕР»РµРЅРѕ L",9} | {"РєРѕР»РµРЅРѕ R",9} | {"СЃС‚РѕРїР° L",8} | {"СЃС‚РѕРїР° R",8} | РІРµСЂРґРёРєС‚");
        Line("-------------|--------|-------|-----------|-----------|----------|----------|--------");

        float minH = h0, maxKneeL = 0f, maxKneeR = 0f, maxFootL = 0f, maxFootR = 0f;
        var lk = Find(root, "Left Knee");
        var rk = Find(root, "Right Knee");
        Quaternion lk0 = lk.localRotation, rk0 = rk.localRotation;

        // ---- Р¤РђР—Рђ 1: Р’РќРР— (2 СЃ) ----
        for (int i = 0; i < 120; i++)
        {
            float t = i / 120f;
            // РїР»Р°РІРЅРѕ РЅР°СЂР°С‰РёРІР°РµРј СЃРіРёР± РєРѕР»РµРЅ Рё РЅР°РєР»РѕРЅ
            mus.SetTarget("Left Knee", -80f * t);
            mus.SetTarget("Right Knee", -80f * t);
            cord.Think(1f / 60f);
            // РІРѕР·РІСЂР°С‰Р°РµРј РєРѕРјР°РЅРґСѓ СЃРµС‚Рё РЅР° РєРѕР»РµРЅРё вЂ” РѕРЅР° РґРѕР»Р¶РЅР° СѓРґРµСЂР¶Р°С‚СЊ
            mus.SetTarget("Left Knee", -80f * t);
            mus.SetTarget("Right Knee", -80f * t);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, rig.pelvis.position.y);
            maxKneeL = Mathf.Max(maxKneeL, Quaternion.Angle(lk.localRotation, lk0));
            maxKneeR = Mathf.Max(maxKneeR, Quaternion.Angle(rk.localRotation, rk0));
            maxFootL = Mathf.Max(maxFootL, Mathf.Abs(lf.position.y - lf0));
            maxFootR = Mathf.Max(maxFootR, Mathf.Abs(rf.position.y - rf0));
        }
        Report(Line, "РІРЅРёР·", rig, h0, lk, rk, lk0, rk0, lf, rf, lf0, rf0);

        // ---- Р¤РђР—Рђ 2: Р”Р•Р Р–РђРўР¬ (1 СЃ) ----
        for (int i = 0; i < 60; i++)
        {
            mus.SetTarget("Left Knee", -80f);
            mus.SetTarget("Right Knee", -80f);
            cord.Think(1f / 60f);
            mus.SetTarget("Left Knee", -80f);
            mus.SetTarget("Right Knee", -80f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, rig.pelvis.position.y);
            maxFootL = Mathf.Max(maxFootL, Mathf.Abs(lf.position.y - lf0));
            maxFootR = Mathf.Max(maxFootR, Mathf.Abs(rf.position.y - rf0));
        }
        Report(Line, "РґРµСЂР¶РёРј", rig, h0, lk, rk, lk0, rk0, lf, rf, lf0, rf0);

        // ---- Р¤РђР—Рђ 3: Р’Р’Р•Р РҐ (2 СЃ) ----
        for (int i = 0; i < 120; i++)
        {
            float t = 1f - i / 120f;
            mus.SetTarget("Left Knee", -80f * t);
            mus.SetTarget("Right Knee", -80f * t);
            cord.Think(1f / 60f);
            mus.SetTarget("Left Knee", -80f * t);
            mus.SetTarget("Right Knee", -80f * t);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, rig.pelvis.position.y);
            maxFootL = Mathf.Max(maxFootL, Mathf.Abs(lf.position.y - lf0));
            maxFootR = Mathf.Max(maxFootR, Mathf.Abs(rf.position.y - rf0));
        }
        Report(Line, "РІРІРµСЂС…", rig, h0, lk, rk, lk0, rk0, lf, rf, lf0, rf0);

        float finalH = rig.pelvis.position.y;
        float minPct = 100f * minH / h0;
        float finalPct = 100f * finalH / h0;

        Line("");
        Line("=== РРўРћР“ ===");
        Line($"  РјРёРЅРёРјР°Р»СЊРЅР°СЏ РІС‹СЃРѕС‚Р° С‚Р°Р·Р°: {minPct:F0}% (РїСЂРёСЃРµР»)");
        Line($"  РєРѕРЅРµС‡РЅР°СЏ РІС‹СЃРѕС‚Р° С‚Р°Р·Р°:    {finalPct:F0}% (РІСЃС‚Р°Р»)");
        Line($"  РјР°РєСЃРёРјР°Р»СЊРЅС‹Р№ СЃРіРёР± РєРѕР»РµРЅР°: L {maxKneeL:F0}В°, R {maxKneeR:F0}В°");
        Line($"  РѕС‚СЂС‹РІ СЃС‚РѕРї: L {maxFootL * 100:F1} СЃРј, R {maxFootR * 100:F1} СЃРј");
        Line("");
        Line($"  РџР РРЎР•Р›:    {(minPct < 85f ? "Р”Рђ" : "РќР•Рў")} вЂ” С‚Р°Р· РѕРїСѓСЃРєР°Р»СЃСЏ РЅРёР¶Рµ 85%");
        Line($"  Р’РЎРўРђР›:     {(finalPct > 90f ? "Р”Рђ" : "РќР•Рў")} вЂ” РІРµСЂРЅСѓР»СЃСЏ РІС‹С€Рµ 90%");
        Line($"  РљРћР›Р•РќР:    {(maxKneeL > 40f && maxKneeR > 40f ? "Р”Рђ" : "РќР•Рў")} вЂ” РіРЅСѓР»РёСЃСЊ Р±РѕР»СЊС€Рµ 40В°");
        Line($"  РќР• РЈРџРђР›:   {(minPct > 55f ? "Р”Рђ" : "РќР•Рў")} вЂ” С‚Р°Р· РЅРµ РїСЂРѕРІР°Р»РёР»СЃСЏ РЅРёР¶Рµ 55%");
        Line($"  РЎРўРћРџР«:     {(maxFootL < 0.05f && maxFootR < 0.05f ? "Р”Рђ" : "РќР•Рў")} вЂ” РЅРµ РѕС‚СЂС‹РІР°Р»РёСЃСЊ Р±РѕР»СЊС€Рµ 5 СЃРј");

        bool pass = minPct < 85f && finalPct > 90f && maxKneeL > 40f && maxKneeR > 40f
                    && minPct > 55f && maxFootL < 0.05f && maxFootR < 0.05f;
        Line("");
        Line(pass ? "РўР•РЎРў РџР РРЎР•Р”Рђ РџР РћР™Р”Р•Рќ" : "РўР•РЎРў РџР РРЎР•Р”Рђ РќР• РџР РћР™Р”Р•Рќ");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Report(Action<string> Line, string phase, RagdollRig rig, float h0,
                       Transform lk, Transform rk, Quaternion lk0, Quaternion rk0,
                       Transform lf, Transform rf, float lf0, float rf0)
    {
        float h = rig.pelvis.position.y;
        float kl = Quaternion.Angle(lk.localRotation, lk0);
        float kr = Quaternion.Angle(rk.localRotation, rk0);
        Line($"{phase,-12} | {h,7:F3} | {100f * h / h0,5:F0}% | {kl,9:F0} | {kr,9:F0} | " +
             $"{(lf.position.y - lf0) * 100,7:F1} | {(rf.position.y - rf0) * 100,7:F1} |");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}