using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р РђРЎРџР Р•Р”Р•Р›Р•РќРР• comError вЂ” РљРђР›РР‘Р РћР’РљРђ Р­РљРЎРџРћРќР•РќРўР«.
///
/// РќРµРєСЂРѕР»РѕРі РїСЂРµРґР»Р°РіР°Р» РЅР°РіСЂР°РґСѓ 0.30 * exp(-15 * comError). Р—Р°РєР°Р·С‡РёРє РІРµСЂРЅРѕ
/// РїСЂРµРґСѓРїСЂРµРґРёР»: РєРѕСЌС„С„РёС†РёРµРЅС‚ 15 РїСЂРёРІСЏР·Р°РЅ Рє РјР°СЃС€С‚Р°Р±Сѓ РѕС€РёР±РєРё. Р•СЃР»Рё РѕРЅ РЅРµ С‚РѕС‚,
/// СЌРєСЃРїРѕРЅРµРЅС‚Р° Р»РёР±Рѕ СЃС…Р»РѕРїРЅРµС‚СЃСЏ РІ 0 (РЅРµС‚ РіСЂР°РґРёРµРЅС‚Р°), Р»РёР±Рѕ Р±СѓРґРµС‚ РІСЃРµРіРґР° ~1
/// (РїРµСЂРµСЃС‚Р°РЅРµС‚ СЂР°Р·Р»РёС‡Р°С‚СЊ).
///
/// РњРµСЂСЏРµРј СЂРµР°Р»СЊРЅРѕРµ СЂР°СЃРїСЂРµРґРµР»РµРЅРёРµ comError РЅР°:
///   вЂў С‚РµРєСѓС‰РµРј РѕР±СѓС‡РµРЅРЅРѕРј РјРѕР·РіРµ
///   вЂў СЃР»СѓС‡Р°Р№РЅС‹С… РјРѕР·РіР°С… (РєР°Рє РІ РЅР°С‡Р°Р»Рµ СЌРІРѕР»СЋС†РёРё)
///   вЂў РїР°РґР°СЋС‰РµР№ РєСѓРєР»Рµ (С…СѓРґС€РёР№ СЃР»СѓС‡Р°Р№)
///
/// Р РїРѕРґР±РёСЂР°РµРј k С‚Р°Рє, С‡С‚РѕР±С‹ exp(-k*x) РґР°РІР°Р» СЂР°Р·Р±СЂРѕСЃ 0.1..0.9 РЅР° СЂР°Р±РѕС‡РµРј
/// РґРёР°РїР°Р·РѕРЅРµ.
/// </summary>
public static class RoxyComCalibration
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/com_calibration.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/РљР°Р»РёР±СЂРѕРІРєР° РЅР°РіСЂР°РґС‹ Р¦Рњ")]
    public static void Run()
    {
        R.Clear();
        Line($"# РљРђР›РР‘Р РћР’РљРђ РќРђР“Р РђР”Р« Р¦Рњ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var trained = Collect("РѕР±СѓС‡РµРЅРЅС‹Р№ РјРѕР·Рі", false);
        var random = Collect("СЃР»СѓС‡Р°Р№РЅС‹Р№ РјРѕР·Рі", true);

        Line("");
        Line("=== Р РђРЎРџР Р•Р”Р•Р›Р•РќРР• comError (СЃРј) ===");
        Line($"{"СЃР»СѓС‡Р°Р№",-18} | {"РјРёРЅ",7} | {"25%",7} | {"РјРµРґРёР°РЅР°",8} | {"75%",7} | {"95%",7} | {"РјР°РєСЃ",7}");
        Line("-------------------|---------|---------|----------|---------|---------|--------");
        Report("РѕР±СѓС‡РµРЅРЅС‹Р№", trained);
        Report("СЃР»СѓС‡Р°Р№РЅС‹Р№", random);

        // РїРѕРґРѕР±СЂР°С‚СЊ k
        Line("");
        Line("=== РџРћР”Р‘РћР  РљРћР­Р¤Р¤РР¦РР•РќРўРђ k Р”Р›РЇ exp(-k*x) ===");
        Line("k   | exp РЅР° 1 СЃРј | exp РЅР° 5 СЃРј | exp РЅР° 10 СЃРј | exp РЅР° 20 СЃРј | РіРѕРґРёС‚СЃСЏ?");
        Line("----|-------------|-------------|--------------|--------------|---------");

        float bestK = 15f; float bestScore = -1f;
        foreach (float k in new[] { 3f, 5f, 8f, 10f, 15f, 20f, 30f, 50f })
        {
            float e1 = Mathf.Exp(-k * 0.01f);
            float e5 = Mathf.Exp(-k * 0.05f);
            float e10 = Mathf.Exp(-k * 0.10f);
            float e20 = Mathf.Exp(-k * 0.20f);

            // С…РѕСЂРѕС€РёР№ k: РЅР° 1 СЃРј РµС‰С‘ РІС‹СЃРѕРєРѕ, РЅР° 20 СЃРј СѓР¶Рµ РїРѕС‡С‚Рё 0, СЂР°Р±РѕС‡РёР№
            // РґРёР°РїР°Р·РѕРЅ (2-10 СЃРј) РґР°С‘С‚ Р·Р°РјРµС‚РЅС‹Р№ СЂР°Р·Р±СЂРѕСЃ
            bool range = e1 > 0.7f && e20 < 0.2f && e5 > 0.15f && e5 < 0.85f;
            Line($"{k,3:F0} | {e1,11:F3} | {e5,11:F3} | {e10,12:F3} | {e20,12:F3} | {(range ? "РґР°" : "")}");

            if (range && k > bestScore) { bestScore = k; bestK = k; }
        }

        Line("");
        Line($"РџРћР”РћР‘Р РђРќРќР«Р™ k = {bestK:F0}");
        Line($"  РЅР° РѕС€РёР±РєРµ 2.7 СЃРј (РЅР°С€ Р·Р°РјРµСЂ СЃС‚РѕР№РєРё): exp = {Mathf.Exp(-bestK * 0.027f):F3}");
        Line($"  РЅР° РѕС€РёР±РєРµ 5 СЃРј: exp = {Mathf.Exp(-bestK * 0.05f):F3}");
        Line($"  РЅР° РѕС€РёР±РєРµ 10 СЃРј: exp = {Mathf.Exp(-bestK * 0.10f):F3}");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Report(string name, List<float> data)
    {
        if (data.Count == 0) { Line($"{name,-18} | РЅРµС‚ РґР°РЅРЅС‹С…"); return; }
        var s = data.OrderBy(v => v).ToList();
        float min = s[0], p25 = s[s.Count / 4], med = s[s.Count / 2];
        float p75 = s[s.Count * 3 / 4], p95 = s[Mathf.Min(s.Count - 1, (int)(s.Count * 0.95f))];
        float max = s[s.Count - 1];
        Line($"{name,-18} | {min * 100,7:F1} | {p25 * 100,7:F1} | {med * 100,8:F1} | " +
             $"{p75 * 100,7:F1} | {p95 * 100,7:F1} | {max * 100,7:F1}");
    }

    static List<float> Collect(string label, bool randomBrain)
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
        cord.brainPath = BrainPath;
        cord.EnsureInit();

        if (randomBrain)
        {
            cord.brain = new RoxyBrain(cord.SensorCount, 32, cord.MotorCount);
            cord.brain.Randomize(new System.Random(777));
        }
        else cord.LoadBrain();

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
        cord.active = true;

        var list = new List<float>();
        float minH = rig.pelvis.position.y;

        for (int i = 0; i < 600; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
            if (i > 30) list.Add(body.comError);
            minH = Mathf.Min(minH, rig.pelvis.position.y);
        }

        Line($"{label}: РІС‹СЃРѕС‚Р° {100f * minH / 0.87f:F0}%, Р·Р°РјРµСЂРѕРІ {list.Count}");
        return list;
    }
}