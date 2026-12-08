using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р”РћРҐРћР”РРў Р›Р РЎРР›Рђ Р”Рћ РўРћР РЎРђ вЂ” РїСЂСЏРјРѕР№ Р·Р°РјРµСЂ РІ С€Р°СЂРЅРёСЂР°С….
///
/// РЎРљР РРќРЁРћРў Р—РђРљРђР—Р§РРљРђ РїРѕРєР°Р·Р°Р»:
///   РќР°РїСЂСЏР¶РµРЅРёРµ: РЁРµСЏ 0.0%   Р“РѕР»РѕРІР° 0.0%
///   Spine 24.1В° (РїСЂРµРґРµР» В±10В° вЂ” РџР РћР‘РћР™)
///   В«РЅРµ РІС‹РіР»СЏРґРёС‚ РєР°Рє СѓРїСЂР°РІР»СЏРµРјР°СЏ СЃРїРёРЅР°В»
///
/// Р—РЅР°С‡РёС‚ СЃРµС‚СЊ РІС‹РґР°С‘С‚ РєРѕРјР°РЅРґС‹, РЅРѕ РІ С€Р°СЂРЅРёСЂ С‚РѕСЂСЃР° СЃРёР»Р° РЅРµ РїСЂРёС…РѕРґРёС‚,
/// Р›РР‘Рћ РїСЂРёС…РѕРґРёС‚ РЅСѓР»РµРІР°СЏ. РџСЂРѕРІРµСЂСЏРµРј РЅР°РїСЂСЏРјСѓСЋ: РїРѕСЃР»Рµ Think() С‡РёС‚Р°РµРј
/// slerpDrive.positionSpring Рё maximumForce Сѓ РєР°Р¶РґРѕРіРѕ СЃСѓСЃС‚Р°РІР°.
/// </summary>
public static class RoxyTorsoForceProbe
{
    const string ScenePath = "Assets/Scenes/Stage17_Motion.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/torso_force.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Р”РѕС…РѕРґРёС‚ Р»Рё СЃРёР»Р° РґРѕ С‚РѕСЂСЃР°")]
    public static void Run()
    {
        R.Clear();
        Line($"# Р”РћРҐРћР”РРў Р›Р РЎРР›Рђ Р”Рћ РўРћР РЎРђ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // РїСЂРѕРіСЂРµРІ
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
        cord.motorJoints = new[]
        {
            "Left leg", "Right leg", "Left Knee", "Right Knee",
            "Left Foot", "Right Foot", "Spine", "Chest",
            "Left Shoulder", "Right Shoulder", "Neck", "Head",
        };
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit();
        cord.LoadBrain();

        Line($"СЃРµРЅСЃРѕСЂРѕРІ {cord.SensorCount}, РІС‹С…РѕРґРѕРІ {cord.MotorCount}, " +
             $"РјРѕР·Рі {(cord.brain != null ? cord.brain.nIn + "x" + cord.brain.nOut : "РќР•Рў")}");

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line("!!! РњРћР—Р“ РќР• РЎРћР’РџРђР› РџРћ Р РђР—РњР•Р РќРћРЎРўР вЂ” Р±СѓРґРµС‚ СЃР»СѓС‡Р°Р№РЅС‹Р№");
            Finish(); return;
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

        Line("");
        Line("=== РџРћРЎР›Р• Think(): С‡С‚Рѕ СЂРµР°Р»СЊРЅРѕ РІ С€Р°СЂРЅРёСЂР°С… ===");
        Line($"{"СЃСѓСЃС‚Р°РІ",-14} | {"РІС‹С…РѕРґ СЃРµС‚Рё",11} | {"spring",8} | {"maxForce",9} | {"targetВ°",8} | РіСЂСѓРїРїР°");
        Line("---------------|-------------|----------|-----------|----------|--------");

        for (int step = 0; step < 3; step++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
        }

        var motor = cord.lastMotor;
        var names = cord.motorJoints;

        for (int i = 0; i < names.Length; i++)
        {
            Transform t = null;
            foreach (var x in root.GetComponentsInChildren<Transform>(true))
                if (x.name == names[i]) { t = x; break; }
            if (t == null) { Line($"{names[i],-14} | РќР• РќРђР™Р”Р•Рќ"); continue; }
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) { Line($"{names[i],-14} | РЅРµС‚ С€Р°СЂРЅРёСЂР°"); continue; }

            string grp = "-";
            foreach (var m in mus.All) if (m.bone == names[i]) { grp = m.group; break; }

            float forceOut = (motor != null && 2 * names.Length + i < motor.Length)
                ? motor[2 * names.Length + i] : float.NaN;

            var q = j.targetRotation;
            q.ToAngleAxis(out float ang, out Vector3 ax);
            if (ang > 180f) ang = 360f - ang;

            Line($"{names[i],-14} | {forceOut,11:F3} | {j.slerpDrive.positionSpring,8:F0} | " +
                 $"{j.slerpDrive.maximumForce,9:F0} | {ang,8:F1} | {grp}");
        }

        Line("");
        Line("=== Р’Р•Р Р”РРљРў ===");
        Line("Р•СЃР»Рё Сѓ Spine/Chest/Neck/Head maximumForce = 0 вЂ” СЃРёР»Р° РґРѕ РЅРёС… РќР• РґРѕС…РѕРґРёС‚,");
        Line("Рё В«Р±РѕР»С‚Р°СЋС‰Р°СЏСЃСЏ СЃРїРёРЅР°В» РёРјРµРЅРЅРѕ РѕС‚ СЌС‚РѕРіРѕ, Р° РЅРµ РѕС‚ РѕР±СѓС‡РµРЅРёСЏ.");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}