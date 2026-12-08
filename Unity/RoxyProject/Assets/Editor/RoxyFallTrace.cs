using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р§РўРћ Р¤РР—РР§Р•РЎРљР РџР РћРРЎРҐРћР”РРў РџР Р РџРђР”Р•РќРР.
///
/// Р—Р°РјРµСЂ muscle_audit: РІС‹СЃРѕС‚Р° 22%, СѓРіР»С‹ СЃСѓСЃС‚Р°РІРѕРІ 177В° (РїРѕР·Р° РїРѕРєРѕСЏ),
/// СЃРµС‚СЊ РІС‹РґР°С‘С‚ РЅРµРЅСѓР»РµРІС‹Рµ РєРѕРјР°РЅРґС‹. Р—РЅР°С‡РёС‚ РѕРЅР° РЅРµ РјРµС€Р°РµС‚ РїР°РґРµРЅРёСЋ, РЅРѕ Рё
/// РЅРµ РїРѕРјРѕРіР°РµС‚.
///
/// РџСЂРѕСЃР»РµР¶РёРІР°РµРј РїРѕ РєР°РґСЂР°Рј: РєСѓРґР° СѓС…РѕРґРёС‚ Р¦Рњ, С‡С‚Рѕ СЃ РіРѕР»РµРЅРѕСЃС‚РѕРїРѕРј,
/// С‡С‚Рѕ СЃ РєРѕР»РµРЅРѕРј, С‡С‚Рѕ СЃ Р±С‘РґСЂР°РјРё. РС‰РµРј РјРѕРјРµРЅС‚, РєРѕРіРґР° С‚РµСЂСЏРµС‚СЃСЏ СЂР°РІРЅРѕРІРµСЃРёРµ.
/// </summary>
public static class RoxyFallTrace
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/fall_trace.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/РўСЂР°СЃСЃРёСЂРѕРІРєР° РїР°РґРµРЅРёСЏ")]
    public static void Run()
    {
        R.Clear();
        Line($"# РўР РђРЎРЎРР РћР’РљРђ РџРђР”Р•РќРРЇ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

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

        var hips = rig.pelvis;
        float h0 = hips.position.y;

        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        var lk = Find(root, "Left Knee");
        var rk = Find(root, "Right Knee");

        Line("");
        Line($"СЃС‚Р°СЂС‚: С‚Р°Р· {h0:F3}");
        Line("");
        Line("t | С‚Р°Р·Y | С‚Р°Р·% | Р¦Рњerr | РЅР°РєР»В° | СЃС‚РѕРїР°L Y | РєРѕР»РµРЅРѕLВ° | РіРѕР»РµРЅРѕСЃС‚В° | Р±РµРґСЂРѕВ°");
        Line("--|------|------|-------|-------|----------|----------|-----------|-------");

        for (int i = 0; i < 180; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            if (i % 10 == 0)
            {
                float kneeAng = AngleOf(lk);
                float ankleAng = AngleOf(lf);
                float hipAng = AngleOf(Find(root, "Left leg"));
                Line($"{i / 60f,4:F1} | {hips.position.y:F3} | {100f * hips.position.y / h0,4:F0}% | " +
                     $"{body.comError * 100,5:F1} | {body.tiltFwdDeg,5:F1} | " +
                     $"{(lf != null ? lf.position.y : 0f),8:F3} | {kneeAng,8:F0} | {ankleAng,9:F0} | {hipAng,6:F0}");
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float AngleOf(Transform t)
    {
        if (t == null) return 0f;
        var j = t.GetComponent<ConfigurableJoint>();
        if (j == null) return 0f;
        return Quaternion.Angle(t.localRotation, Quaternion.identity);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}