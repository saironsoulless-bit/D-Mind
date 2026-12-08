using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р—РђРњР•Р  Р§Р•РўР«Р РЃРҐ РњР•РўР РРљ, РљРђРљ РџР РћРЎРР› Р—РђРљРђР—Р§РРљ:
///   вЂў Р°РјРїР»РёС‚СѓРґР° РєРѕР»РµРЅРµР№
///   вЂў comError (РѕС€РёР±РєР° Р¦Рњ)
///   вЂў forward speed (СЃРєРѕСЂРѕСЃС‚СЊ РІРїРµСЂС‘Рґ, Рј/СЃ)
///   вЂў phase (С„Р°Р·Р° РїРѕС…РѕРґРєРё Рё РµС‘ РїСЂРѕРіСЂРµСЃСЃ)
///
/// Р—РђРљРђР—Р§РРљ: В«СЏ РІРёРґРµР» С‚РІРѕРё РѕС‚С‡С‘С‚С‹ РіРґРµ С‡С‚Рѕ-С‚Рѕ РіРѕРІРѕСЂРёС‚СЃСЏ РїСЂРѕ С€Р°РіРё, РЅРё 1
/// СЏ РІ РїР»РµРµСЂРµ РЅРµ СѓРІРёРґРµР»В». Р—РЅР°С‡РёС‚ РјРѕРё С†РёС„СЂС‹ РЅРµ РѕС‚СЂР°Р¶Р°Р»Рё СЂРµР°Р»СЊРЅРѕСЃС‚СЊ.
/// Р—РґРµСЃСЊ вЂ” С‡РµС‚С‹СЂРµ С‡РµСЃС‚РЅС‹С… С‡РёСЃР»Р°, РїРѕ РєРѕС‚РѕСЂС‹Рј РІРёРґРЅРѕ, РµСЃС‚СЊ С€Р°Рі РёР»Рё РЅРµС‚.
///
/// Р¤РђР—Рђ Р’РђР–РќРђ: РµСЃР»Рё phase РЅРµ РїСЂРѕС…РѕРґРёС‚ РїРѕР»РЅС‹Р№ РєСЂСѓРі 0->1, Р·РЅР°С‡РёС‚ РјРѕР·Рі
/// РІРѕРѕР±С‰Рµ РЅРµ Р·РЅР°РµС‚, РіРґРµ РѕРЅ РІ С†РёРєР»Рµ С€Р°РіР°, Рё С€Р°РіР° Р±С‹С‚СЊ РЅРµ РјРѕР¶РµС‚.
/// </summary>
public static class RoxyMetricsProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/metrics.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head", "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/Р§РµС‚С‹СЂРµ РјРµС‚СЂРёРєРё")]
    public static void Run()
    {
        R.Clear();
        Line($"# Р§Р•РўР«Р Р• РњР•РўР РРљР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // РїСЂРѕРіСЂРµРІ РїСЂРѕС†РµСЃСЃР°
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
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_trained.json";
        cord.EnsureInit();
        cord.LoadBrain();

        Line($"СЃРµРЅСЃРѕСЂРѕРІ {cord.SensorCount}, РІС‹С…РѕРґРѕРІ {cord.MotorCount}, " +
             $"РјРѕР·Рі {(cord.brain != null ? cord.brain.nIn + "x" + cord.brain.nOut : "РќР•Рў")}");

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line("!!! Р РђР—РњР•Р РќРћРЎРўР¬ РќР• РЎРћР’РџРђР›Рђ вЂ” РјРѕР·Рі СЃР»СѓС‡Р°Р№РЅС‹Р№");
            Finish(); return;
        }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // РўРћР§РќРћ РљРђРљ Р’ РўР•РЎРўР•: РїСЂРѕРіСЂРµРІ С„РёР·РёРєРё 5 С€Р°РіРѕРІ Р”Рћ СЃС‚Р°СЂС‚Р°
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

        // РїРѕР·Р° РїРѕРєРѕСЏ РґР»СЏ Р°РјРїР»РёС‚СѓРґС‹
        var rest = new System.Collections.Generic.Dictionary<string, Quaternion>();
        foreach (var mn in MotorJoints)
        {
            var t = Find(root, mn);
            if (t != null) rest[mn] = t.localRotation;
        }

        float h0 = rig.pelvis.position.y;
        Vector3 startPos = rig.pelvis.position;

        body.ResetState();
        cord.active = true;

        var minAng = new System.Collections.Generic.Dictionary<string, float>();
        var maxAng = new System.Collections.Generic.Dictionary<string, float>();
        foreach (var mn in MotorJoints) { minAng[mn] = 999f; maxAng[mn] = -999f; }

        float gaitPhase = 0f;
        const float DT = 1f / 60f;
        const float GaitSlowdown = 3f;

        float minComErr = 0f, maxComErr = 0f, sumComErr = 0f;
        float minPhase = 999f, maxPhase = -999f;
        int phaseWraps = 0;
        float prevPhase = 0f;
        int n = 0;
        float fallTime = -1f;

        Line("");
        Line($"{"t",3} | {"С‚Р°Р·%",5} | {"Р›РєРѕР»РµРЅРѕ",8} | {"РџРєРѕР»РµРЅРѕ",8} | {"Р¦РњСЃРј",6} | {"РІРїРµСЂС‘Рґ Рј/СЃ",10} | {"phase",6}");
        Line("----|-------|----------|----------|--------|------------|-------");

        float prevFwd = 0f;
        for (int i = 0; i < 1200; i++)   // 20 СЃРµРєСѓРЅРґ
        {
            // С„Р°Р·Р° вЂ” РєР°Рє РІ С‚СЂРµРЅРµСЂРµ
            gaitPhase += DT / GaitSlowdown;
            cord.gaitPhase = Mathf.Repeat(gaitPhase / 1f, 1f);
            float phase = cord.gaitPhase;

            if (phase < prevPhase - 0.5f) phaseWraps++;
            prevPhase = phase;
            minPhase = Mathf.Min(minPhase, phase);
            maxPhase = Mathf.Max(maxPhase, phase);

            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            // Р°РјРїР»РёС‚СѓРґР° РєРѕР»РµРЅРµР№
            foreach (var mn in MotorJoints)
            {
                var t = Find(root, mn);
                if (t == null || !rest.ContainsKey(mn)) continue;
                var j = t.GetComponent<ConfigurableJoint>();
                Quaternion d = t.localRotation * Quaternion.Inverse(rest[mn]);
                Vector3 ax = j != null ? j.axis.normalized : Vector3.right;
                float a = 2f * Mathf.Atan2(
                    Vector3.Dot(new Vector3(d.x, d.y, d.z), ax), d.w) * Mathf.Rad2Deg;
                a = Mathf.Abs(a);
                if (a < minAng[mn]) minAng[mn] = a;
                if (a > maxAng[mn]) maxAng[mn] = a;
            }

            // Р¦Рњ
            float comErr = body.comError;
            minComErr = n == 0 ? comErr : Mathf.Min(minComErr, comErr);
            maxComErr = Mathf.Max(maxComErr, comErr);
            sumComErr += comErr;

            // forward speed
            float fwd = Vector3.Dot(rig.pelvis.position - startPos, Vector3.forward);
            float speed = (fwd - prevFwd) / DT;
            prevFwd = fwd;

            if (fallTime < 0f && rig.pelvis.position.y < h0 * 0.70f)
                fallTime = i * DT;

            if (i % 60 == 0)
            {
                float pct = 100f * rig.pelvis.position.y / h0;
                float kL = maxAng["Left Knee"] - minAng["Left Knee"];
                float kR = maxAng["Right Knee"] - minAng["Right Knee"];
                Line($"{i * DT,3:F0} | {pct,5:F0} | {kL,8:F1} | {kR,8:F1} | " +
                     $"{comErr * 100,6:F2} | {speed,10:F3} | {phase,6:F2}");
            }
            n++;
        }

        float endPct = 100f * rig.pelvis.position.y / h0;
        float endFwd = Vector3.Dot(rig.pelvis.position - startPos, Vector3.forward);

        Line("");
        Line("=== РРўРћР“ ===");
        Line($"Р°РјРїР»РёС‚СѓРґР° Р›Р•Р’РћР“Рћ РєРѕР»РµРЅР°:  {maxAng["Left Knee"] - minAng["Left Knee"]:F1}В°");
        Line($"Р°РјРїР»РёС‚СѓРґР° РџР РђР’РћР“Рћ РєРѕР»РµРЅР°: {maxAng["Right Knee"] - minAng["Right Knee"]:F1}В°");
        Line($"comError: РјРёРЅ {minComErr * 100:F2} СЃРј, РјР°РєСЃ {maxComErr * 100:F2} СЃРј, СЃСЂРµРґРЅРµРµ {sumComErr / n * 100:F2} СЃРј");
        Line($"forward: {endFwd:F3} Рј Р·Р° 20 СЃ, СЃСЂРµРґРЅСЏСЏ СЃРєРѕСЂРѕСЃС‚СЊ {endFwd / 20f:F3} Рј/СЃ");
        Line($"phase: РїСЂРѕС€Р»Р° {minPhase:F2}..{maxPhase:F2}, РїРѕР»РЅС‹С… РєСЂСѓРіРѕРІ {phaseWraps}");
        Line($"РІС‹СЃРѕС‚Р°: {endPct:F0}% РѕС‚ СЃС‚Р°СЂС‚Р°");
        Line($"РїР°РґРµРЅРёРµ: {(fallTime < 0 ? "РЅРµ СѓРїР°Р»Р°" : fallTime.ToString("F1") + " СЃ")}");
        Line("");
        Line("=== Р§РўРћ Р­РўРћ Р—РќРђР§РРў ===");
        Line($"  phase РєСЂСѓРіРѕРІ: {phaseWraps} вЂ” РµСЃР»Рё 0, РјРѕР·Рі РЅРµ Р·РЅР°РµС‚ С†РёРєР» С€Р°РіР°");
        Line($"  СЃРєРѕСЂРѕСЃС‚СЊ: {endFwd / 20f:F3} Рј/СЃ вЂ” Сѓ С‡РµР»РѕРІРµРєР° 1.4 Рј/СЃ");
        Line($"  РєРѕР»РµРЅРѕ: {maxAng["Left Knee"] - minAng["Left Knee"]:F0}В° вЂ” Сѓ С‡РµР»РѕРІРµРєР° 60В° РІ С€Р°РіРµ");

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