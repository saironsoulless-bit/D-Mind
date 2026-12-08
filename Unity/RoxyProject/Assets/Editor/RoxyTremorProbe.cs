using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РРЎРўРћР§РќРРљ Р”Р РћР–РђРќРРЇ.
///
/// Р—Р°РјРµСЂ push_test: СЃСѓРјРјР° СѓРіР»РѕРІС‹С… СЃРєРѕСЂРѕСЃС‚РµР№ 84 СЂР°Рґ/СЃ, РјР°РєСЃРёРјСѓРј Сѓ РѕРґРЅРѕРіРѕ
/// С‚РµР»Р° 104 СЂР°Рґ/СЃ. Р­С‚Рѕ 4-Р№ РєСЂРёС‚РµСЂРёР№ С‚РµСЃС‚Р° 1 (В«С‚РµР»Рѕ РЅРµ РґС‘СЂРіР°РµС‚СЃСЏВ») вЂ” РЅРµ РІС‹РїРѕР»РЅРµРЅ.
///
/// РќР°С…РѕРґРёРј РєРѕРЅРєСЂРµС‚РЅС‹Рµ С‚РµР»Р° Рё РёС… РіСЂСѓРїРїС‹.
/// </summary>
public static class RoxyTremorProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/tremor.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/РСЃС‚РѕС‡РЅРёРє РґСЂРѕР¶Р°РЅРёСЏ")]
    public static void Run()
    {
        R.Clear();
        Line($"# РРЎРўРћР§РќРРљ Р”Р РћР–РђРќРРЇ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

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
        for (int w = 0; w < 5; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();
        cord.active = true;

        // РЅР°РєРѕРїРёС‚СЊ РјР°РєСЃРёРјСѓРј СЃРєРѕСЂРѕСЃС‚Рё РїРѕ РєР°Р¶РґРѕРјСѓ С‚РµР»Сѓ
        var maxSpeed = new Dictionary<string, float>();
        var maxLin = new Dictionary<string, float>();
        foreach (var rb in rig.bodies)
            if (rb != null) { maxSpeed[rb.name] = 0f; maxLin[rb.name] = 0f; }

        float hipsMin = rig.pelvis.position.y;
        float hips0 = hipsMin;

        for (int i = 0; i < 600; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            hipsMin = Mathf.Min(hipsMin, rig.pelvis.position.y);

            if (i > 120)
            {
                foreach (var rb in rig.bodies)
                {
                    if (rb == null) continue;
                    float w = rb.angularVelocity.magnitude;
                    if (w > maxSpeed[rb.name]) maxSpeed[rb.name] = w;
                    float v = rb.linearVelocity.magnitude;
                    if (v > maxLin[rb.name]) maxLin[rb.name] = v;
                }
            }
        }

        Line("");
        Line($"РІС‹СЃРѕС‚Р° С‚Р°Р·Р°: {100f * hipsMin / hips0:F0}%");
        Line("");
        Line("=== РўРћРџ-20 РџРћ РЈР“Р›РћР’РћР™ РЎРљРћР РћРЎРўР ===");
        Line($"{"РєРѕСЃС‚СЊ",-26} | {"СѓРіР». РјР°РєСЃ",10} | {"Р»РёРЅ. РјР°РєСЃ",10}");
        foreach (var kv in maxSpeed.OrderByDescending(k => k.Value).Take(20))
            Line($"{kv.Key,-26} | {kv.Value,10:F1} | {maxLin[kv.Key],10:F2}");

        float total = 0f;
        foreach (var kv in maxSpeed) total += kv.Value;
        Line("");
        Line($"РЎРЈРњРњРђ СѓРіР»РѕРІС‹С… СЃРєРѕСЂРѕСЃС‚РµР№: {total:F1} СЂР°Рґ/СЃ");

        // РїРѕ РіСЂСѓРїРїР°Рј
        Line("");
        Line("=== РџРћ Р“Р РЈРџРџРђРњ ===");
        var groups = new Dictionary<string, (float sum, int n)>();
        foreach (var kv in maxSpeed)
        {
            string g = GroupOf(kv.Key);
            var cur = groups.TryGetValue(g, out var x) ? x : (0f, 0);
            groups[g] = (cur.Item1 + kv.Value, cur.Item2 + 1);
        }
        foreach (var kv in groups.OrderByDescending(k => k.Value.sum))
            Line($"  {kv.Key,-14}: СЃСѓРјРјР° {kv.Value.sum,8:F1}, С‚РµР» {kv.Value.n,3}, " +
                 $"СЃСЂРµРґРЅСЏСЏ {kv.Value.sum / Mathf.Max(1, kv.Value.n):F2}");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static string GroupOf(string n)
    {
        if (n.Contains("Index") || n.Contains("Middle") || n.Contains("Ring") ||
            n.Contains("Pinky") || n.Contains("Thumb")) return "РїР°Р»СЊС†С‹";
        if (n.Contains("Hair") || n.Contains("Jiggle")) return "РІРѕР»РѕСЃС‹";
        if (n.StartsWith("Tail")) return "С…РІРѕСЃС‚";
        if (n.Contains("Ear")) return "СѓС€Рё";
        if (n.Contains("Eye") || n.Contains("LID") || n.Contains("Jaw")) return "Р»РёС†Рѕ";
        if (n.Contains("Foot") || n.Contains("Toe")) return "СЃС‚РѕРїС‹";
        if (n.Contains("Knee")) return "РіРѕР»РµРЅРё";
        if (n == "Left leg" || n == "Right leg") return "Р±С‘РґСЂР°";
        if (n == "Hips" || n == "Spine" || n == "Chest" || n == "Neck" || n == "Head") return "РєРѕСЂРїСѓСЃ";
        if (n.Contains("Arm") || n.Contains("Elbow") || n.Contains("Hand") ||
            n.Contains("Shoulder")) return "СЂСѓРєРё";
        return "РїСЂРѕС‡РµРµ";
    }
}