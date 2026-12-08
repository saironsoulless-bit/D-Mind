using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РџРћР§Р•РњРЈ РџРђР”РђР•Рў РќРђ 0.4 РЎ РџР Р РџРћР”РђР§Р• РЈР“Р›РћР’ РР— РљР›РРџРђ.
///
/// Р—РђРњР•Р  (feasibility): РІСЃРµ С‚СЂРё РІР°СЂРёР°РЅС‚Р° (1x, 3x, 6x) РїР°РґР°СЋС‚ РЅР° 0.4 СЃ.
/// Р—РЅР°С‡РёС‚ РґРµР»Рѕ РЅРµ РІ СЃРєРѕСЂРѕСЃС‚Рё, Р° РІ Р¤РР—РРљР•.
///
/// Р“РёРїРѕС‚РµР·С‹:
///   1. РњС‹С€С†С‹ СЃР»Р°Р±С‹Рµ вЂ” РЅРµ РґРµСЂР¶Р°С‚ РІРµСЃ 105 РєРі
///   2. РЎС‚РѕРїС‹ РЅРµ РїСЂРёР¶Р°С‚С‹ Рє РїРѕР»Сѓ вЂ” РЅРµС‚ РѕРїРѕСЂС‹
///   3. РљР»РёРї С‚СЂРµР±СѓРµС‚ РїРѕР·С‹, РЅРµРґРѕСЃС‚РёР¶РёРјРѕР№ СЃ СЌС‚РёРјРё РїСЂРµРґРµР»СЊРјРё
///   4. РњРѕРјРµРЅС‚ РІ СЃСѓСЃС‚Р°РІРµ СЃР»РёС€РєРѕРј РјР°Р» (СЃРёР»Р° x СЂС‹С‡Р°Рі)
///
/// РњРµСЂСЏРµРј РџРћРЁРђР“РћР’Рћ РїРµСЂРІС‹Рµ 0.5 СЃРµРєСѓРЅРґС‹: РІС‹СЃРѕС‚Р°, РЅР°РєР»РѕРЅ, РјРѕРјРµРЅС‚ РІ РєР°Р¶РґРѕРј
/// СЃСѓСЃС‚Р°РІРµ, РєРѕРЅС‚Р°РєС‚ СЃС‚РѕРї СЃ РїРѕР»РѕРј.
/// </summary>
public static class RoxyWhyFall
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/why_fall.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
        "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/РџРѕС‡РµРјСѓ РїР°РґР°РµС‚ РЅР° РєР»РёРїРµ")]
    public static void Run()
    {
        R.Clear();
        Line($"# РџРћР§Р•РњРЈ РџРђР”РђР•Рў РќРђ РљР›РРџР•  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("РЅРµС‚ СЌС‚Р°Р»РѕРЅР°"); Finish(); return; }

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        // НЕ ДУБЛИРОВАТЬ ФИЗИКУ: FixedUpdate в RoxyBalance тоже зовёт Step().
        // ЗАМЕР (diff_probe): без этого флага разброс был 2.2/2.7/4.4 с.
        body.externalStep = true;

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Line($"РІС‹СЃРѕС‚Р° С‚Р°Р·Р° РІ СЃС‚РѕР№РєРµ: {h0:F3} Рј");

        // РІРµСЃ
        float totalMass = 0f;
        foreach (var rb in rig.bodies) if (rb != null) totalMass += rb.mass;
        Line($"РѕР±С‰Р°СЏ РјР°СЃСЃР°: {totalMass:F1} РєРі, РІРµСЃ {totalMass * 9.81f:F0} Рќ");
        Line("");

        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        var chest = RoxyEpisode.Find(root, "Chest");

        Line($"{"t",5} | {"С‚Р°Р·%",5} | {"РЅР°РєР»РѕРЅ",7} | {"Р›СЃС‚РѕРїР° Y",9} | {"РџСЃС‚РѕРїР° Y",9} | {"РєРѕРЅС‚Р°РєС‚ Р›",9} | {"РєРѕРЅС‚Р°РєС‚ Рџ",9}");
        Line("------|-------|---------|-----------|-----------|-----------|----------");

        float phase = 0f;
        const float DT = 1f / 60f;
        float prevH = h0;
        float fallStep = -1f;

        for (int i = 0; i < 60; i++)   // 1 СЃРµРєСѓРЅРґР°
        {
            phase += DT / 3f;
            float phi = Mathf.Repeat(phase / gait.Duration, 1f);

            gait.Sample(phi * gait.Duration, out var ang);
            if (ang != null)
            {
                for (int k = 0; k < MotorJoints.Length; k++)
                {
                    int col = gait.IndexOf(MotorJoints[k]);
                    if (col < 0 || col >= ang.Length) continue;
                    mus.SetTarget(MotorJoints[k], ang[col]);
                }
            }

            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            float h = rig.pelvis.position.y;
            float tilt = Vector3.Angle(chest.position - rig.pelvis.position, Vector3.up);

            // РєРѕРЅС‚Р°РєС‚: СЂР°СЃСЃС‚РѕСЏРЅРёРµ СЃС‚РѕРїС‹ РґРѕ РїРѕР»Р°
            string cL = fl.position.y < 0.14f ? "Р•РЎРўР¬" : "РЅРµС‚";
            string cR = fr.position.y < 0.14f ? "Р•РЎРўР¬" : "РЅРµС‚";

            if (i % 3 == 0)
                Line($"{i * DT,5:F2} | {100f * h / h0,5:F0} | {tilt,7:F1} | " +
                     $"{fl.position.y,9:F3} | {fr.position.y,9:F3} | {cL,9} | {cR,9}");

            if (fallStep < 0f && h < h0 * 0.70f) fallStep = i * DT;
            prevH = h;
        }

        Line("");
        Line($"РїР°РґРµРЅРёРµ РЅР°: {(fallStep < 0 ? "РЅРµС‚" : fallStep.ToString("F2") + " СЃ")}");
        Line("");

        // Р“РРџРћРўР•Р—Рђ 1: СЃРёР»Р° РјС‹С€С†
        Line("=== РЎРР›Рђ РњР«РЁР¦ РџР РћРўРР’ РќРђР“Р РЈР—РљР ===");
        Line($"{"СЃСѓСЃС‚Р°РІ",-14} | {"maxForce",9} | {"РЅР°РґРѕ РґРµСЂР¶Р°С‚СЊ",13}");
        Line("---------------|-----------|--------------");
        foreach (var nm in new[] { "Left leg", "Left Knee", "Left Foot", "Spine", "Chest" })
        {
            var t = RoxyEpisode.Find(root, nm);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            string grp = "-";
            foreach (var m in mus.All) if (m.bone == nm) { grp = m.group; break; }
            float maxF = RoxyMuscles.ForceFor(grp);
            float tone = grp == "ankle" ? 0.55f : grp == "hip" ? 0.30f
                       : grp == "knee" ? 0.20f : grp == "torso" ? 0.45f : 0.30f;
            Line($"{nm,-14} | {maxF * tone,9:F0} | {totalMass * 9.81f,13:F0}");
        }

        Line("");
        Line("=== Р’Р«Р’РћР” ===");
        Line("Р•СЃР»Рё РєРѕРЅС‚Р°РєС‚Р° СЃС‚РѕРї РЅРµС‚ вЂ” РѕРЅР° РІРёСЃРёС‚ РІ РІРѕР·РґСѓС…Рµ Рё РїР°РґР°РµС‚.");
        Line("Р•СЃР»Рё РєРѕРЅС‚Р°РєС‚ РµСЃС‚СЊ, РЅРѕ СЃРёР»С‹ РјР°Р»Рѕ вЂ” РјС‹С€С†С‹ РЅРµ РґРµСЂР¶Р°С‚ РІРµСЃ.");
        Line("Р•СЃР»Рё РІСЃС‘ РІ РїРѕСЂСЏРґРєРµ, Р° РїР°РґР°РµС‚ вЂ” РїСЂРµРґРµР»С‹ С€Р°СЂРЅРёСЂРѕРІ РЅРµ РїСѓСЃРєР°СЋС‚ РїРѕР·Сѓ.");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}