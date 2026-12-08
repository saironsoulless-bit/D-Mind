using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РўРћР§РќР«Р™ РўР•РЎРў: РћР”РРќ РїСЂРѕРіРѕРЅ, РєРѕРїРёСЏ Р»РѕРіРёРєРё RoxySensorDiff, РЅРѕ СЃ Р·Р°РјРµСЂРѕРј
/// РЅР° 20 СЃРµРєСѓРЅРґ. Р•СЃР»Рё Р·РґРµСЃСЊ 99% вЂ” Р·РЅР°С‡РёС‚ RoxyStandTest РґРµР»Р°РµС‚ С‡С‚Рѕ-С‚Рѕ РµС‰С‘,
/// С‡РµРіРѕ РЅРµС‚ РІ РїСЂРѕР±РЅРёРєРµ. Р•СЃР»Рё 17% вЂ” Р·РЅР°С‡РёС‚ СЂР°Р·РЅРёС†Р° РІ СЃР°РјРѕРј РїСЂРѕРіРѕРЅРµ.
///
/// Р­С‚РѕС‚ СЃРєСЂРёРїС‚ РќРђРњР•Р Р•РќРќРћ РїРѕРІС‚РѕСЂСЏРµС‚ RoxySensorDiff СЃС‚СЂРѕС‡РєР° РІ СЃС‚СЂРѕС‡РєСѓ,
/// С‡С‚РѕР±С‹ РёР·РѕР»РёСЂРѕРІР°С‚СЊ РїСЂРёС‡РёРЅСѓ.
/// </summary>
public static class RoxyIsolateTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/isolate.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder",
    };

    [MenuItem("Roxy/РР·РѕР»РёСЂСѓСЋС‰РёР№ С‚РµСЃС‚ СЃС‚РѕР№РєРё")]
    public static void Run()
    {
        R.Clear();
        Line($"# РР—РћР›РР РЈР®Р©РР™ РўР•РЎРў  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // РџР РћР“Р Р•Р’ РџР РћР¦Р•РЎРЎРђ: РїРµСЂРІС‹Р№ OpenScene РІ batchmode РЅРµ Р°РєС‚РёРІРёСЂСѓРµС‚
        // СЃС†РµРЅСѓ РїРѕР»РЅРѕСЃС‚СЊСЋ. Р—РђРњР•Р : 1-Р№ РїСЂРѕРіРѕРЅ 17%, 2-Р№ Рё 3-Р№ вЂ” 99%.
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);
        Line("  [РїСЂРѕРіСЂРµРІ РїСЂРѕС†РµСЃСЃР° РІС‹РїРѕР»РЅРµРЅ]");

        // === РўРћР§РќРђРЇ РљРћРџРРЇ RoxySensorDiff.Probe ===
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

        Line($"СЃРµРЅСЃРѕСЂРѕРІ {cord.SensorCount}, РІС‹С…РѕРґРѕРІ {cord.MotorCount}, " +
             $"РјРѕР·Рі {cord.brain?.nIn}x{cord.brain?.nOut}, СЃСѓСЃС‚Р°РІРѕРІ {MotorJoints.Length}");

        // Р”РРђР“РќРћРЎРўРРљРђ РџР›Р•Р§: С‡С‚Рѕ СЂРµР°Р»СЊРЅРѕ РІ РёС… С€Р°СЂРЅРёСЂР°С…
        foreach (var nm in new[] { "Left Shoulder", "Right Shoulder" })
        {
            Transform tt = null;
            foreach (var x in root.GetComponentsInChildren<Transform>(true))
                if (x.name == nm) { tt = x; break; }
            if (tt == null) { Line($"  {nm}: РќР• РќРђР™Р”Р•Рќ"); continue; }
            var jj = tt.GetComponent<ConfigurableJoint>();
            if (jj == null) { Line($"  {nm}: РЅРµС‚ С€Р°СЂРЅРёСЂР°"); continue; }
            var q = jj.targetRotation;
            q.ToAngleAxis(out float aa, out Vector3 ax);
            Line($"  {nm}: target={aa:F1}В° РѕСЃСЊ({ax.x:F2},{ax.y:F2},{ax.z:F2}) " +
                 $"spring={jj.slerpDrive.positionSpring:F0} maxF={jj.slerpDrive.maximumForce:F0}");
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

        float h0 = rig.pelvis.position.y;
        float minH = h0;

        Line("");
        Line($"{"t",3} | {"РІС‹СЃРѕС‚Р°",8} | {"РЅР°РєР»РѕРЅ",7}");
        Line("----|----------|--------");

        for (int i = 0; i < 1200; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, rig.pelvis.position.y);

            if (i % 120 == 0)
            {
                float pct = 100f * rig.pelvis.position.y / h0;
                float tilt = Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg);
                Line($"{i / 60f,3:F0} | {pct,6:F0}% | {tilt,5:F1}В°");
            }
        }

        float endPct = 100f * rig.pelvis.position.y / h0;
        float minPct = 100f * minH / h0;
        Line("");
        Line($"РРўРћР“: РєРѕРЅРµС‡РЅР°СЏ {endPct:F0}%, РјРёРЅРёРјР°Р»СЊРЅР°СЏ {minPct:F0}%");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}