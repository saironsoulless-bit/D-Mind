using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р”Р’РР“РђР•Рў Р›Р РћРќРђ РќРћР“РђРњР: Р°РјРїР»РёС‚СѓРґР° СѓРіР»РѕРІ СЃСѓСЃС‚Р°РІРѕРІ Р·Р° РїСЂРѕРіРѕРЅ.
///
/// Р—РђРњР•Р  (walk_trace): РѕР±СѓС‡РµРЅРЅС‹Р№ РјРѕР·Рі СЃС‚РѕРёС‚ 100%, РЅР°РєР»РѕРЅ 2.8В°, Р¦Рњ 1.2 СЃРј,
/// РЅРѕ РІРїРµСЂС‘Рґ РїСЂРѕС€С‘Р» 2 СЃРј Р·Р° 14 СЃРµРєСѓРЅРґ вЂ” С‚Рѕ РµСЃС‚СЊ РЎРўРћРРў, Р° РЅРµ С…РѕРґРёС‚.
/// РџСЂРё СЌС‚РѕРј РјРµС‚СЂРёРєРё РїРѕРєР°Р·С‹РІР°Р»Рё СЌС‚Р°Р»РѕРЅ 0.92, С€Р°РіРё 0.67.
///
/// Р—РЅР°С‡РёС‚ РјРµС‚СЂРёРєРё РѕР±РјР°РЅС‹РІР°СЋС‚: fSteps РјРµСЂСЏРµС‚ РїСѓС‚СЊ СЃС‚РѕРї СЃ РїРѕСЂРѕРіРѕРј 0.5 СЃРј/РєР°РґСЂ,
/// Р° СЃС‚РѕСЏ СЂРѕРІРЅРѕ СЃС‚РѕРїР° РїРѕС‡С‚Рё РЅРµ РґРІРёРіР°РµС‚СЃСЏ вЂ” 0.67 СЌС‚Рѕ РјРёРєСЂРѕ-РґСЂРѕР¶Р°РЅРёРµ,
/// Р° РЅРµ С€Р°Рі. РќР°РґРѕ РјРµСЂРёС‚СЊ РђРњРџР›РРўРЈР”РЈ: РЅР°СЃРєРѕР»СЊРєРѕ РіСЂР°РґСѓСЃРѕРІ СЂРµР°Р»СЊРЅРѕ С…РѕРґРёС‚
/// РєР°Р¶РґС‹Р№ СЃСѓСЃС‚Р°РІ Р·Р° РїСЂРѕРіРѕРЅ.
///
/// РљСЂРёС‚РµСЂРёР№ РЅР°СЃС‚РѕСЏС‰РµРіРѕ С€Р°РіР°: РєРѕР»РµРЅРѕ РґРѕР»Р¶РЅРѕ РїСЂРѕР№С‚Рё Р±РѕР»СЊС€Рµ 20В°,
/// Р±РµРґСЂРѕ Р±РѕР»СЊС€Рµ 10В°, СЃС‚РѕРїР° Р±РѕР»СЊС€Рµ 8В°.
/// </summary>
public static class RoxyLegMotionProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/leg_motion.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder",
        "Neck", "Head",
    };

    [MenuItem("Roxy/Р”РІРёРіР°РµС‚ Р»Рё РѕРЅР° РЅРѕРіР°РјРё")]
    public static void Run()
    {
        R.Clear();
        Line($"# Р”Р’РР“РђР•Рў Р›Р РћРќРђ РќРћР“РђРњР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // РџР РћР“Р Р•Р’ РџР РћР¦Р•РЎРЎРђ
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        Compare("СЂР°Р±РѕС‡РёР№ (СЃС‚РѕР№РєР°)", "C:/SAIRON/Roxy/Brain/roxy_62_stand.json");
        Compare("РѕР±СѓС‡РµРЅРЅС‹Р№ (С…РѕРґСЊР±Р°)", "C:/SAIRON/Roxy/Brain/roxy_trained.json");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Compare(string label, string brainPath)
    {
        Line($"=== {label} ===");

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
        cord.brainPath = brainPath;
        cord.EnsureInit();
        cord.LoadBrain();

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line($"  РјРѕР·Рі РЅРµ РїРѕРґРѕС€С‘Р»: {(cord.brain != null ? cord.brain.nIn : -1)} vs {cord.SensorCount}");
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

        // Р·Р°РїРѕРјРёРЅР°РµРј РїРѕР·Сѓ РїРѕРєРѕСЏ СЃСѓСЃС‚Р°РІРѕРІ
        var rest = new System.Collections.Generic.Dictionary<string, Quaternion>();
        var joints = new System.Collections.Generic.Dictionary<string, ConfigurableJoint>();
        foreach (var mn in MotorJoints)
        {
            Transform t = null;
            foreach (var x in root.GetComponentsInChildren<Transform>(true))
                if (x.name == mn) { t = x; break; }
            if (t == null) continue;
            rest[mn] = t.localRotation;
            joints[mn] = t.GetComponent<ConfigurableJoint>();
        }

        var minAng = new System.Collections.Generic.Dictionary<string, float>();
        var maxAng = new System.Collections.Generic.Dictionary<string, float>();
        foreach (var mn in MotorJoints) { minAng[mn] = 999f; maxAng[mn] = -999f; }

        float h0 = rig.pelvis.position.y;
        Vector3 hip0 = rig.pelvis.position;
        float phase = 0f;
        int fallStep = -1;

        for (int i = 0; i < 900; i++)   // 15 СЃРµРєСѓРЅРґ
        {
            phase += 1f / 60f / 3f;     // Р·Р°РјРµРґР»РµРЅРёРµ 3x, РєР°Рє РІ РѕР±СѓС‡РµРЅРёРё
            if (cord != null) cord.gaitPhase = Mathf.Repeat(phase / 1.0f, 1f);

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            // Р¤РРљРЎРР РЈР•Рњ РњРћРњР•РќРў РџРђР”Р•РќРРЇ вЂ” РѕР±СѓС‡РµРЅРёРµ РІРёРґРёС‚ С‚РѕР»СЊРєРѕ 10 СЃ,
            // Р° РїР°РґРµРЅРёРµ РјРѕР¶РµС‚ Р±С‹С‚СЊ РЅР° 11-Р№. РўРѕРіРґР° В«РІС‹СЃРѕС‚Р° 98%В» РІ Р»РѕРіРµ
            // РѕР·РЅР°С‡Р°РµС‚ Р»РёС€СЊ В«Р·Р° РїРµСЂРІС‹Рµ 10 СЃРµРєСѓРЅРґ РЅРµ СѓРїР°Р»Р°В».
            if (i > 0 && rig.pelvis.position.y < h0 * 0.70f && fallStep < 0)
            {
                fallStep = i;
                Line($"  !!! РЈРџРђР›Рђ РЅР° {i / 60f:F1} СЃ (РІС‹СЃРѕС‚Р° {100f * rig.pelvis.position.y / h0:F0}%)");
            }

            if (i < 10) continue;

            foreach (var mn in MotorJoints)
            {
                if (!rest.ContainsKey(mn)) continue;
                Transform t = null;
                foreach (var x in root.GetComponentsInChildren<Transform>(true))
                    if (x.name == mn) { t = x; break; }
                if (t == null) continue;

                Quaternion delta = t.localRotation * Quaternion.Inverse(rest[mn]);
                delta.ToAngleAxis(out float aa, out Vector3 ax);
                if (aa > 180f) aa -= 360f;
                float deg = Mathf.Abs(aa);

                if (deg < minAng[mn]) minAng[mn] = deg;
                if (deg > maxAng[mn]) maxAng[mn] = deg;
            }
        }

        float fwd = Vector3.Dot(rig.pelvis.position - hip0, Vector3.forward);
        float pct = 100f * rig.pelvis.position.y / h0;

        Line($"  РїСЂРѕС€Р»Р° РІРїРµСЂС‘Рґ: {fwd * 100:F1} СЃРј, РєРѕРЅРµС‡РЅР°СЏ РІС‹СЃРѕС‚Р° {pct:F0}%");
        Line("");
        Line($"  {"СЃСѓСЃС‚Р°РІ",-14} | {"Р°РјРїР»РёС‚СѓРґР°",10} | РІРµСЂРґРёРєС‚");
        Line("  ---------------|------------|--------");

        int movingJoints = 0;
        foreach (var mn in MotorJoints)
        {
            if (!maxAng.ContainsKey(mn)) continue;
            float amp = maxAng[mn] - minAng[mn];
            string verdict;
            if (mn.Contains("Knee") && amp > 20f) { verdict = "РЁРђР“РђР•Рў"; movingJoints++; }
            else if ((mn.Contains("leg")) && amp > 10f) { verdict = "РЁРђР“РђР•Рў"; movingJoints++; }
            else if (mn.Contains("Foot") && amp > 8f) { verdict = "РЁРђР“РђР•Рў"; movingJoints++; }
            else verdict = "СЃС‚РѕРёС‚";

            Line($"  {mn,-14} | {amp,8:F1}В° | {verdict}");
        }

        Line("");
        Line($"  Р”Р’РР“РђР•Рў РќРћР“РђРњР: {(movingJoints >= 4 ? "Р”Рђ" : $"РќР•Рў (С‚РѕР»СЊРєРѕ {movingJoints} СЃСѓСЃС‚Р°РІРѕРІ)")}");
        Line("");
    }
}