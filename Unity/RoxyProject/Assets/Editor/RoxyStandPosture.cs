using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р§РўРћ Р”Р•Р›РђР•Рў РЎР•РўР¬, РљРћР“Р”Рђ Р”Р•Р Р–РРў 20 РЎР•РљРЈРќР”.
///
/// Р—РђРњР•Р : СЃРµС‚СЊ РґРµСЂР¶РёС‚ СЃС‚РѕР№РєСѓ 20 СЃ (РІС‹СЃРѕС‚Р° 99%, Р¦Рњ 2.7 СЃРј).
/// Рђ РєР»РёРї Рё Р±Р°Р»Р°РЅСЃ РїР°РґР°СЋС‚ Р·Р° 0.4-1.5 СЃ.
///
/// Р—РЅР°С‡РёС‚ СЃРµС‚СЊ РЅР°С€Р»Р° РљРђРљРЈР®-РўРћ РџРћР—РЈ, РІ РєРѕС‚РѕСЂРѕР№ СѓСЃС‚РѕР№С‡РёРІРѕ. РќР°РґРѕ РїРѕСЃРјРѕС‚СЂРµС‚СЊ,
/// С‡С‚Рѕ СЌС‚Рѕ Р·Р° РїРѕР·Р°: СѓРіР»С‹ РІСЃРµС… 14 СЃСѓСЃС‚Р°РІРѕРІ Рё РїРѕР»РѕР¶РµРЅРёРµ Р¦Рњ.
///
/// Р“РёРїРѕС‚РµР·Р°: РѕРЅР° РќР• РґРµСЂР¶РёС‚ РЅРѕРіРё РїСЂСЏРјРѕ, Р° СЃС‚Р°РІРёС‚ РёС… С€РёСЂРѕРєРѕ Рё С‡СѓС‚СЊ СЃРѕРіРЅСѓРІ,
/// РїРµСЂРµРЅРѕСЃСЏ РІРµСЃ С‡РµСЂРµР· РєРѕСЃС‚Рё. РљР»РёРї Р¶Рµ С‚СЂРµР±СѓРµС‚ СѓР·РєРѕР№ СЃС‚РѕР№РєРё Рё РїСЂСЏРјС‹С… РЅРѕРі вЂ”
/// Рё РІ СЌС‚РѕРј РїРѕР»РѕР¶РµРЅРёРё СЂР°РІРЅРѕРІРµСЃРёРµ РЅРµРІРѕР·РјРѕР¶РЅРѕ.
/// </summary>
public static class RoxyStandPosture
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/stand_posture.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
        "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/РљР°РєР°СЏ РїРѕР·Р° Сѓ СЃС‚РѕР№РєРё")]
    public static void Run()
    {
        R.Clear();
        Line($"# РџРћР—Рђ РЎРўРћР™РљР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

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
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit();
        cord.LoadBrain();

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line($"СЂР°Р·РјРµСЂРЅРѕСЃС‚СЊ: РјРѕР·Рі {(cord.brain != null ? cord.brain.nIn : -1)} vs {cord.SensorCount}");
            Finish(); return;
        }

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);

        // РїРѕР·Р° РїРѕРєРѕСЏ
        var rest = new System.Collections.Generic.Dictionary<string, Quaternion>();
        foreach (var mn in MotorJoints)
        {
            var t = RoxyEpisode.Find(root, mn);
            if (t != null) rest[mn] = t.localRotation;
        }

        cord.active = true;
        const float DT = 1f / 60f;

        // 5 СЃРµРєСѓРЅРґ
        for (int i = 0; i < 300; i++)
        {
            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);
        }

        Line($"РІС‹СЃРѕС‚Р° С‚Р°Р·Р°: {100f * rig.pelvis.position.y / h0:F0}% РѕС‚ СЃС‚РѕР№РєРё");
        Line($"РѕС€РёР±РєР° Р¦Рњ: {body.comError * 100:F1} СЃРј");
        Line("");

        Line("=== РЈР“Р›Р« РЎРЈРЎРўРђР’РћР’ Р’ РЈРЎРўРћР™Р§РР’РћР™ РџРћР—Р• ===");
        Line($"{"СЃСѓСЃС‚Р°РІ",-14} | {"СѓРіРѕР» РѕС‚ РїРѕРєРѕСЏ",13} | {"РїСЂРµРґРµР»",12}");
        Line("---------------|---------------|------------");
        foreach (var mn in MotorJoints)
        {
            var t = RoxyEpisode.Find(root, mn);
            if (t == null || !rest.ContainsKey(mn)) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            Quaternion d = t.localRotation * Quaternion.Inverse(rest[mn]);
            Vector3 ax = j != null ? j.axis.normalized : Vector3.right;
            float a = 2f * Mathf.Atan2(
                Vector3.Dot(new Vector3(d.x, d.y, d.z), ax), d.w) * Mathf.Rad2Deg;
            if (a > 180f) a -= 360f;
            string lim = j != null ? $"{j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}" : "-";
            Line($"{mn,-14} | {a,13:F1} | {lim,12}");
        }

        Line("");
        Line("=== Р“Р•РћРњР•РўР РРЇ РЎРўРћР™РљР ===");
        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        var hips = rig.pelvis;
        if (fl != null && fr != null && hips != null)
        {
            float width = Vector3.Distance(fl.position, fr.position);
            Line($"  С€РёСЂРёРЅР° РјРµР¶РґСѓ СЃС‚РѕРїР°РјРё: {width * 100:F1} СЃРј");
            Line($"  СЃС‚РѕРїР° Р›: ({fl.position.x:F3}, {fl.position.y:F3}, {fl.position.z:F3})");
            Line($"  СЃС‚РѕРїР° Рџ: ({fr.position.x:F3}, {fr.position.y:F3}, {fr.position.z:F3})");
            Line($"  С‚Р°Р·:     ({hips.position.x:F3}, {hips.position.y:F3}, {hips.position.z:F3})");
            Line("");
            Line($"  Р¦Рњ РЅР°Рґ РѕРїРѕСЂРѕР№: x={body.com.x:F3}, РѕРїРѕСЂР° x={(fl.position.x + fr.position.x) * 0.5f:F3}");
        }

        Line("");
        Line("=== РЎР РђР’РќР•РќРР• РЎ РљР›РРџРћРњ ===");
        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait != null)
        {
            Line($"  РІ РєР»РёРїРµ РЅРѕРіРё: С€РёСЂРёРЅР° РѕРїСЂРµРґРµР»СЏРµС‚СЃСЏ РїРѕР»РѕР¶РµРЅРёРµРј СЃС‚РѕРї");
            Line($"  Сѓ СЃС‚РѕР№РєРё:     {Vector3.Distance(fl.position, fr.position) * 100:F1} СЃРј");
            Line("");
            Line("Р•СЃР»Рё СЃС‚РѕР№РєР° РЁРР Р• РєР»РёРїР° вЂ” Р·РЅР°С‡РёС‚ РєР»РёРї С‚СЂРµР±СѓРµС‚ СѓР·РєРѕР№ СЃС‚РѕР№РєРё,");
            Line("РІ РєРѕС‚РѕСЂРѕР№ РѕРЅР° РЅРµ РјРѕР¶РµС‚ СѓРґРµСЂР¶Р°С‚СЊ СЂР°РІРЅРѕРІРµСЃРёРµ.");
        }

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}