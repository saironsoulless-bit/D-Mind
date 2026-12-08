using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РЎРљРћР›Р¬РљРћ РЎРР›Р« РќРЈР–РќРћ, Р§РўРћР‘Р« РЎРўРћРЇРўР¬.
///
/// РџСЂРѕР±Р»РµРјР°: РѕР±СѓС‡РµРЅРёРµ Р·Р°СЃС‚СЂСЏР»Рѕ. Р›СѓС‡С€РёР№ РІ РїРѕРєРѕР»РµРЅРёРё 0.21-0.37, С…РѕС‚СЏ РѕРґРЅР°
/// СЃР»СѓС‡Р°Р№РЅР°СЏ РѕСЃРѕР±СЊ РґР°Р»Р° СЂРµРєРѕСЂРґ 0.914. Р—РЅР°С‡РёС‚ СЃРёРіРЅР°Р» С€СѓРјРЅС‹Р№.
///
/// РљР»СЋС‡РµРІР°СЏ РіРёРїРѕС‚РµР·Р°: СЃРёР»Р° РјС‹С€С† РїСЂРё Р°РєС‚РёРІР°С†РёРё 0.5 РќР• РґРѕСЃС‚Р°С‚РѕС‡РЅР°, С‡С‚РѕР±С‹
/// РґРµСЂР¶Р°С‚СЊ СЃС‚РѕР№РєСѓ. РўРѕРіРґР° СЃРµС‚СЊ РґРѕР»Р¶РЅР° РїРѕРїР°СЃС‚СЊ РІ СѓР·РєРёР№ РєРѕСЂРёРґРѕСЂ РІС‹СЃРѕРєРёС…
/// Р°РєС‚РёРІР°С†РёР№, Рё СЃР»СѓС‡Р°Р№РЅС‹Р№ РїРѕРёСЃРє РїРѕС‡С‚Рё РІСЃРµРіРґР° РїСЂРѕРјР°С…РёРІР°РµС‚СЃСЏ.
///
/// Р—Р°РјРµСЂ: РїРµСЂРµР±РёСЂР°РµРј Р°РєС‚РёРІР°С†РёСЋ 0..1 СЃ С€Р°РіРѕРј 0.1, РґРµСЂР¶РёРј С†РµР»СЊ = РїРѕР·Р° РїРѕРєРѕСЏ,
/// Рё СЃРјРѕС‚СЂРёРј, РєР°РєР°СЏ РІС‹СЃРѕС‚Р° С‚Р°Р·Р° РїРѕР»СѓС‡Р°РµС‚СЃСЏ С‡РµСЂРµР· 10 СЃРµРєСѓРЅРґ.
/// </summary>
public static class RoxyActivationProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/activation.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/РЎРєРѕР»СЊРєРѕ СЃРёР»С‹ РЅСѓР¶РЅРѕ С‡С‚РѕР±С‹ СЃС‚РѕСЏС‚СЊ")]
    public static void Run()
    {
        R.Clear();
        Line($"# РЎРР›Рђ РњР«РЁР¦ Р”Р›РЇ РЎРўРћР™РљР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Р°РєС‚РёРІ | РІС‹СЃРѕС‚Р° С‚Р°Р·Р° | Р¦Рњ РѕС€РёР±РєР° | РЅР°РєР»РѕРЅ | СЃС‚РѕРїС‹ | РІРµСЂРґРёРєС‚");
        Line("------|-------------|-----------|--------|-------|--------");

        foreach (float act in new[] { 0f, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f,
                                      0.6f, 0.7f, 0.8f, 0.9f, 1.0f })
        {
            var (h, com, tilt, feet) = RunOne(act);
            string verdict = h > 85f ? "РЎРўРћРРў" : (h > 50f ? "РїСЂРѕСЃРµР»Р°" : "СѓРїР°Р»Р°");
            Line($"{act,5:F1} | {h,10:F0}% | {com,8:F1} СЃРј | {tilt,5:F1}В° | {feet,4:F1} СЃРј | {verdict}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static (float heightPct, float comErr, float tilt, float footLift) RunOne(float activation)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        // НЕ ДУБЛИРОВАТЬ ФИЗИКУ: FixedUpdate в RoxyBalance тоже зовёт Step().
        // ЗАМЕР (diff_probe): без этого флага разброс был 2.2/2.7/4.4 с.
        body.externalStep = true;

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // РїРѕСЃС‚Р°РІРёС‚СЊ РІ СЃС‚РѕР№РєСѓ
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        body.ResetState();

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        float fl0 = lf != null ? lf.position.y : 0f;
        float fr0 = rf != null ? rf.position.y : 0f;

        float comSum = 0f, tiltSum = 0f, footMax = 0f;
        float minH = h0;

        for (int i = 0; i < 600; i++)
        {
            // Р’РЎР• РјС‹С€С†С‹: С†РµР»СЊ = РїРѕР·Р° РїРѕРєРѕСЏ, СЃРёР»Р° = activation
            foreach (var m in mus.All) ApplyHold(m, activation);

            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            comSum += body.comError;
            tiltSum += Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg);
            minH = Mathf.Min(minH, hips.position.y);

            if (lf != null) footMax = Mathf.Max(footMax, Mathf.Abs(lf.position.y - fl0));
            if (rf != null) footMax = Mathf.Max(footMax, Mathf.Abs(rf.position.y - fr0));
        }

        return (100f * minH / h0, comSum / 600f * 100f, tiltSum / 600f, footMax * 100f);
    }

    /// <summary>Р”РµСЂР¶Р°С‚СЊ РїРѕР·Сѓ РїРѕРєРѕСЏ СЃ Р·Р°РґР°РЅРЅРѕР№ СЃРёР»РѕР№.</summary>
    static void ApplyHold(RoxyMuscles.Muscle m, float activation)
    {
        var j = m.joint;
        if (j == null) return;
        j.rotationDriveMode = RotationDriveMode.Slerp;

        var d = j.slerpDrive;
        d.positionSpring = RoxyMuscles.SpringFor(m.group) * activation;
        d.positionDamper = RoxyMuscles.DamperFor(m.group) * Mathf.Max(0.15f, activation);
        d.maximumForce = RoxyMuscles.ForceFor(m.group) * activation;
        j.slerpDrive = d;

        j.targetRotation = Quaternion.identity;   // РїРѕР·Р° РїРѕРєРѕСЏ
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}