using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р§РўРћ Р›РћРњРђР•Рў РЎРўРћР™РљРЈ: РЈР“Р›Р« РР›Р РЎРР›Рђ.
///
/// Р—Р°РјРµСЂ stand_test: СЃ СЃРµС‚СЊСЋ 12%, Р° СЃ СЃРµС‚СЊСЋ + С‚РѕР»С‡РѕРє 99%. Р—РЅР°С‡РёС‚ СЃРµС‚СЊ
/// РёРЅРѕРіРґР° РїРѕРїР°РґР°РµС‚ РІ С…РѕСЂРѕС€СѓСЋ РІРµС‚РєСѓ, РёРЅРѕРіРґР° РІ РїР»РѕС…СѓСЋ вЂ” С€СѓРј.
///
/// Р—Р°РјРµСЂ activation: РїСЂРё РџРћРЎРўРћРЇРќРќРћР™ Р°РєС‚РёРІР°С†РёРё 0.6-1.0 Рё С†РµР»Рё В«РїРѕР·Р° РїРѕРєРѕСЏВ»
/// РѕРЅР° СЃС‚РѕРёС‚ 99% СЃС‚Р°Р±РёР»СЊРЅРѕ. Р—РЅР°С‡РёС‚ СЃРёР»Р° РґРѕСЃС‚Р°С‚РѕС‡РЅР°.
///
/// Р“РёРїРѕС‚РµР·Р°: СЃРµС‚СЊ Р»РѕРјР°РµС‚ СЃС‚РѕР№РєСѓ С‚РµРј, С‡С‚Рѕ Р·Р°РґР°С‘С‚ Р‘РћР›Р¬РЁРР• РЈР“Р›Р«. Р”Р»СЏ СЃС‚РѕСЏРЅРёСЏ
/// РЅСѓР¶РЅС‹ РјР°Р»С‹Рµ РєРѕСЂСЂРµРєС†РёРё, Р° РЅРµ РїРѕР»РЅС‹Р№ РґРёР°РїР°Р·РѕРЅ СЃСѓСЃС‚Р°РІР°.
///
/// РџСЂРѕРІРµСЂСЏРµРј: РїРѕСЃС‚РѕСЏРЅРЅР°СЏ СЃРёР»Р° 0.9 + СѓРіР»С‹, РјР°СЃС€С‚Р°Р±РёСЂРѕРІР°РЅРЅС‹Рµ РЅР° k.
/// </summary>
public static class RoxyAngleProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/angle_scale.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/РњР°СЃС€С‚Р°Р± СѓРіР»РѕРІ")]
    public static void Run()
    {
        R.Clear();
        Line($"# РњРђРЎРЁРўРђР‘ РЈР“Р›РћР’  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("СЃРёР»Р° | РјР°СЃС€С‚Р°Р± СѓРіР»Р° | РІС‹СЃРѕС‚Р° | Р¦Рњ | РІРµСЂРґРёРєС‚");
        Line("-----|--------------|--------|-----|--------");

        foreach (float force in new[] { 0.7f, 0.9f, 1.0f })
        {
            foreach (float k in new[] { 0f, 0.05f, 0.1f, 0.2f, 0.4f, 1.0f })
            {
                var (h, com) = RunOne(force, k);
                string v = h > 85f ? "РЎРўРћРРў" : (h > 50f ? "РїСЂРѕСЃРµР»Р°" : "СѓРїР°Р»Р°");
                Line($"{force,4:F1} | {k,12:F2} | {h,5:F0}% | {com,4:F1} СЃРј | {v}");
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static (float, float) RunOne(float force, float angleScale)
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

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        body.ResetState();

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        float minH = h0;
        float comSum = 0f;

        // СЃРёРЅСѓСЃРѕРёРґР°Р»СЊРЅС‹Р№ В«СѓРіРѕР»В» вЂ” РёРјРёС‚Р°С†РёСЏ РІС‹С…РѕРґР° СЃРµС‚Рё, Р°РјРїР»РёС‚СѓРґР° РїРѕ k
        for (int i = 0; i < 600; i++)
        {
            float t = i / 60f;
            int idx = 0;
            foreach (var m in mus.All)
            {
                var j = m.joint;
                if (j == null) { idx++; continue; }

                // РїСЃРµРІРґРѕ-РІС‹С…РѕРґ СЃРµС‚Рё: РјРµРґР»РµРЅРЅР°СЏ РІРѕР»РЅР°, СЂР°Р·РЅР°СЏ РґР»СЏ СЃСѓСЃС‚Р°РІРѕРІ
                float wave = Mathf.Sin(t * 2f + idx * 0.7f) * angleScale;

                j.rotationDriveMode = RotationDriveMode.Slerp;
                var d = j.slerpDrive;
                d.positionSpring = RoxyMuscles.SpringFor(m.group) * force;
                d.positionDamper = RoxyMuscles.DamperFor(m.group) * Mathf.Max(0.15f, force);
                d.maximumForce = RoxyMuscles.ForceFor(m.group) * force;
                j.slerpDrive = d;

                // РґРёР°РїР°Р·РѕРЅ СЃСѓСЃС‚Р°РІР°
                float lo = j.lowAngularXLimit.limit;
                float hi = j.highAngularXLimit.limit;
                if (m.bone.Contains("Knee") || m.bone.Contains("Elbow"))
                { float t2 = lo; lo = -hi; hi = -t2; }
                float ang = Mathf.Lerp(0f, wave >= 0 ? hi : lo, Mathf.Abs(wave));

                j.targetRotation = Mathf.Abs(ang) < 0.01f
                    ? Quaternion.identity
                    : Quaternion.AngleAxis(ang, m.axisLocal);
                idx++;
            }

            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
            minH = Mathf.Min(minH, hips.position.y);
            comSum += body.comError;
        }

        return (100f * minH / h0, comSum / 600f * 100f);
    }
}