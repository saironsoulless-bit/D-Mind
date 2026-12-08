using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р’Р›РРЇР•Рў Р›Р body.Step() РќРђ Р¤РР—РРљРЈ.
///
/// РџСЂРѕС‚РёРІРѕСЂРµС‡РёРµ РІ Р·Р°РјРµСЂР°С…:
///   activation (Р‘Р•Р— body.Step): Р°РєС‚РёРІ 1.0 в†’ СЃС‚РѕРёС‚ 100%
///   angle_scale (РЎ body.Step):  СЃРёР»Р° 1.0, СѓРіРѕР» 0 в†’ РїР°РґР°РµС‚ 11%
///
/// Р•СЃР»Рё RoxyBalance.Step() РјРµРЅСЏРµС‚ С„РёР·РёРєСѓ вЂ” РІСЃРµ Р·Р°РјРµСЂС‹ СЃ РЅРёРј РЅРµРІРµСЂРЅС‹.
/// РћРЅ РґРѕР»Р¶РµРЅ С‚РѕР»СЊРєРѕ Р§РРўРђРўР¬ (enabledBalance = false), РЅРѕ РїСЂРѕРІРµСЂРёРј С‡РёСЃР»РѕРј.
/// </summary>
public static class RoxyStepProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/step_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Р’Р»РёСЏРµС‚ Р»Рё body.Step")]
    public static void Run()
    {
        R.Clear();
        Line($"# Р’Р›РРЇРќРР• body.Step()  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("body.Step | РїРѕРїС‹С‚РєРё            | СЂР°Р·Р±СЂРѕСЃ");
        Line("----------|--------------------|--------");

        foreach (bool useStep in new[] { false, true })
        {
            var res = new float[3];
            for (int k = 0; k < 3; k++) res[k] = RunOne(useStep);
            float sp = Mathf.Max(res[0], Mathf.Max(res[1], res[2]))
                     - Mathf.Min(res[0], Mathf.Min(res[1], res[2]));
            Line($"{(useStep ? "Р’Р«Р—Р«Р’РђР•РўРЎРЇ" : "РЅРµС‚"),-9} | {res[0],5:F0}% {res[1],5:F0}% {res[2],5:F0}% | {sp,5:F1}%");
        }

        // РѕС‚РґРµР»СЊРЅРѕ: С‡С‚Рѕ РёРјРµРЅРЅРѕ РґРµР»Р°РµС‚ Step
        Line("");
        Line("=== Р§РўРћ РњР•РќРЇР•Рў Step ===");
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
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        var hips = rig.pelvis;
        var rb = hips.GetComponent<Rigidbody>();
        Vector3 v0 = rb.linearVelocity;
        Line($"  РґРѕ Step: enabledBalance={body.enabledBalance} useDirectTorque={body.useDirectTorque}");
        Line($"  РґРѕ Step: СЃРєРѕСЂРѕСЃС‚СЊ С‚Р°Р·Р° {v0.magnitude:F4}, СЃРёР» РЅР° С‚РµР»Рµ {CountForces(rig)}");

        body.Step(1f / 60f);
        Physics.SyncTransforms();

        Vector3 v1 = rb.linearVelocity;
        Line($"  РїРѕСЃР»Рµ Step: СЃРєРѕСЂРѕСЃС‚СЊ С‚Р°Р·Р° {v1.magnitude:F4}, СЃРёР» РЅР° С‚РµР»Рµ {CountForces(rig)}");
        Line($"  {(Mathf.Abs(v1.magnitude - v0.magnitude) > 0.001f ? "STEP РњР•РќРЇР•Рў Р¤РР—РРљРЈ вЂ” СЌС‚Рѕ Р±Р°Рі!" : "Step С‚РѕР»СЊРєРѕ С‡РёС‚Р°РµС‚ вЂ” РѕРє")}");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static int CountForces(RagdollRig rig)
    {
        int n = 0;
        foreach (var rb in rig.bodies)
            if (rb != null && rb.linearVelocity.sqrMagnitude > 1e-8f) n++;
        return n;
    }

    static float RunOne(bool useStep)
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

        for (int i = 0; i < 600; i++)
        {
            foreach (var m in mus.All)
            {
                var j = m.joint;
                if (j == null) continue;
                j.rotationDriveMode = RotationDriveMode.Slerp;
                var d = j.slerpDrive;
                d.positionSpring = RoxyMuscles.SpringFor(m.group) * 1.0f;
                d.positionDamper = RoxyMuscles.DamperFor(m.group);
                d.maximumForce = RoxyMuscles.ForceFor(m.group);
                j.slerpDrive = d;
                j.targetRotation = Quaternion.identity;   // РїРѕР·Р° РїРѕРєРѕСЏ
            }
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (useStep) body.Step(1f / 60f);
            minH = Mathf.Min(minH, hips.position.y);
        }

        return 100f * minH / h0;
    }
}