using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р§РўРћ Р’Р«Р”РђРЃРў РЎР•РўР¬: СѓРіР»С‹ Рё РЎРР›Рђ.
///
/// Р—Р°РјРµСЂ muscle_audit: РІСЃРµ 8 СЃСѓСЃС‚Р°РІРѕРІ РёРјРµСЋС‚ Р°РєС‚РёРІР°С†РёСЋ Р РћР’РќРћ 50%.
/// Р­С‚Рѕ Р·РЅР°С‡РёС‚ РІС‹С…РѕРґС‹ СЃРёР»С‹ = 0 (activation = (0+1)/2 = 0.5), С‚Рѕ РµСЃС‚СЊ СЃРµС‚СЊ
/// РќР• СѓРїСЂР°РІР»СЏРµС‚ СЃРёР»РѕР№. РћРЅР° СЃС‚РѕРёС‚ РЅР° СЂР°РІРЅРѕРјРµСЂРЅС‹С… 50% РїРѕ РІСЃРµРј 46 РјС‹С€С†Р°Рј.
///
/// РџСЂРѕРІРµСЂСЏРµРј СЃС‹СЂС‹Рµ РІС‹С…РѕРґС‹ СЃРµС‚Рё: РїРµСЂРІР°СЏ РїРѕР»РѕРІРёРЅР° вЂ” СѓРіР»С‹, РІС‚РѕСЂР°СЏ вЂ” СЃРёР»Р°.
/// </summary>
public static class RoxyOutputProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/outputs.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Р’С‹С…РѕРґС‹ СЃРµС‚Рё")]
    public static void Run()
    {
        R.Clear();
        Line($"# Р’Р«РҐРћР”Р« РЎР•РўР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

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

        physicsSetup();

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

        Line("");
        Line($"РІС…РѕРґРѕРІ {cord.SensorCount}, РІС‹С…РѕРґРѕРІ {cord.MotorCount}");
        Line("");
        Line("=== РЎР«Р Р«Р• Р’Р«РҐРћР”Р« Р§Р•Р Р•Р— 3 РЎ РЎРўРћР™РљР ===");

        for (int i = 0; i < 180; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
        }

        var m = cord.lastMotor;
        Line($"{"СЃСѓСЃС‚Р°РІ",-12} | {"СѓРіРѕР» (СЃС‹СЂРѕР№)",14} | {"СЃРёР»Р° (СЃС‹СЂРѕР№)",13} | Р°РєС‚РёРІР°С†РёСЏ%");
        Line("-------------|----------------|---------------|----------");
        for (int i = 0; i < MotorJoints.Length; i++)
        {
            float angOut = m[i];
            float fOut = i + MotorJoints.Length < m.Length ? m[i + MotorJoints.Length] : 0f;
            float act = Mathf.Clamp01((fOut + 1f) * 0.5f) * 100f;
            Line($"{MotorJoints[i],-12} | {angOut,14:F3} | {fOut,13:F3} | {act,8:F0}");
        }

        float angMin = 999f, angMax = -999f, fMin = 999f, fMax = -999f;
        for (int i = 0; i < MotorJoints.Length; i++)
        {
            angMin = Mathf.Min(angMin, m[i]);
            angMax = Mathf.Max(angMax, m[i]);
            if (i + MotorJoints.Length < m.Length)
            {
                fMin = Mathf.Min(fMin, m[i + MotorJoints.Length]);
                fMax = Mathf.Max(fMax, m[i + MotorJoints.Length]);
            }
        }
        Line("");
        Line($"РґРёР°РїР°Р·РѕРЅ СѓРіР»РѕРІ: {angMin:F3} .. {angMax:F3}  (СЂР°Р·РјР°С… {angMax - angMin:F3})");
        Line($"РґРёР°РїР°Р·РѕРЅ СЃРёР»С‹:  {fMin:F3} .. {fMax:F3}  (СЂР°Р·РјР°С… {fMax - fMin:F3})");
        Line("");
        if (Mathf.Abs(fMax - fMin) < 0.05f)
            Line("РЎР•РўР¬ РќР• РЈРџР РђР’Р›РЇР•Рў РЎРР›РћР™ вЂ” РІСЃРµ РІС‹С…РѕРґС‹ РѕРґРёРЅР°РєРѕРІС‹Рµ");
        if (Mathf.Abs(angMax - angMin) < 0.05f)
            Line("РЎР•РўР¬ РќР• РЈРџР РђР’Р›РЇР•Рў РЈР“Р›РђРњР вЂ” РІСЃРµ РІС‹С…РѕРґС‹ РѕРґРёРЅР°РєРѕРІС‹Рµ");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void physicsSetup()
    {
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
    }
}