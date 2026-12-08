using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РЁРР РРќРђ РЎРўРћР™РљР РљРђРљ Р›Р•Р§Р•РќРР• Р‘РРЎРўРђР‘РР›Р¬РќРћРЎРўР.
///
/// Р—Р°РјРµСЂ: РїСЂРё РѕРґРёРЅР°РєРѕРІС‹С… СѓСЃР»РѕРІРёСЏС… РѕРЅР° РґР°С‘С‚ С‚Рѕ 12%, С‚Рѕ 100%. Р­С‚Рѕ Р±РёСЃС‚Р°Р±РёР»СЊРЅР°СЏ
/// СЃРёСЃС‚РµРјР° вЂ” СЂР°РІРЅРѕРІРµСЃРёРµ РЅР° РѕСЃС‚СЂРёРµ РЅРѕР¶Р°. Р­РІРѕР»СЋС†РёСЏ РЅРµ РјРѕР¶РµС‚ СЃРѕР№С‚РёСЃСЊ, РїРѕС‚РѕРјСѓ
/// С‡С‚Рѕ С„РёС‚РЅРµСЃ Р·Р°РІРёСЃРёС‚ РѕС‚ С‚РѕРіРѕ, РІ РєР°РєСѓСЋ СЏРјСѓ СѓРїР°Р» РєРѕРЅРєСЂРµС‚РЅС‹Р№ РїСЂРѕРіРѕРЅ.
///
/// РЁРёСЂРёРЅР° СЃС‚РѕР№РєРё СЃРµР№С‡Р°СЃ 0.17 Рј вЂ” РѕС‡РµРЅСЊ СѓР·РєРѕ РґР»СЏ РєСѓРєР»С‹ 105 РєРі СЂРѕСЃС‚РѕРј 1.75 Рј.
/// Р§РµР»РѕРІРµРє СЃС‚РѕРёС‚ СЃ РЅРѕРіР°РјРё РїСЂРёРјРµСЂРЅРѕ РЅР° С€РёСЂРёРЅРµ С‚Р°Р·Р° (0.25-0.30 Рј).
/// РЁРёСЂРѕРєР°СЏ СЃС‚РѕР№РєР° РґР°С‘С‚ Р·Р°РїР°СЃ РїРѕ Р¦Рњ Рё СѓР±РёСЂР°РµС‚ РѕСЃС‚СЂРёРµ.
///
/// Р—Р°РјРµСЂ: РїРµСЂРµР±РёСЂР°РµРј С€РёСЂРёРЅСѓ Рё СЃРјРѕС‚СЂРёРј СЂР°Р·Р±СЂРѕСЃ.
/// </summary>
public static class RoxyStanceProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/stance.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/РЁРёСЂРёРЅР° СЃС‚РѕР№РєРё")]
    public static void Run()
    {
        R.Clear();
        Line($"# РЁРР РРќРђ РЎРўРћР™РљР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("С€РёСЂРёРЅР° | РїРѕРїС‹С‚РєРё             | СЂР°Р·Р±СЂРѕСЃ | РІРµСЂРґРёРєС‚");
        Line("-------|---------------------|---------|--------");

        foreach (float w in new[] { 0.17f, 0.22f, 0.26f, 0.30f, 0.34f, 0.40f })
        {
            var res = new float[3];
            for (int k = 0; k < 3; k++) res[k] = RunOne(w);
            float sp = Mathf.Max(res[0], Mathf.Max(res[1], res[2]))
                     - Mathf.Min(res[0], Mathf.Min(res[1], res[2]));
            float avg = (res[0] + res[1] + res[2]) / 3f;
            string v = sp < 5f ? "РЎРўРђР‘РР›Р¬РќРћ" : (avg > 80f ? "СЃС‚РѕРёС‚, РЅРѕ С€СѓРј" : "С…Р°РѕСЃ");
            Line($"{w,6:F2} | {res[0],4:F0}% {res[1],4:F0}% {res[2],4:F0}% | {sp,6:F1}% | {v}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float RunOne(float width)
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

        // Р РђР—Р”Р’РРќРЈРўР¬ РЎРўРћРџР«: СЌС‚Рѕ С„РёР·РёС‡РµСЃРєР°СЏ РЅР°СЃС‚СЂРѕР№РєР° РїРѕР·С‹, РЅРµ РєРѕРЅС‚СЂРѕР»Р»РµСЂ
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        var hips = Find(root, "Hips");
        if (lf != null && rf != null && hips != null)
        {
            float half = width * 0.5f;
            float cx = hips.position.x;
            var lp = lf.position; lp.x = cx - half; lf.position = lp;
            var rp = rf.position; rp.x = cx + half; rf.position = rp;
            Physics.SyncTransforms();
        }

        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        body.ResetState();

        var pelvis = rig.pelvis;
        float h0 = pelvis.position.y;
        float minH = h0;

        for (int i = 0; i < 600; i++)
        {
            foreach (var m in mus.All)
            {
                var j = m.joint;
                if (j == null) continue;
                j.rotationDriveMode = RotationDriveMode.Slerp;
                var d = j.slerpDrive;
                d.positionSpring = RoxyMuscles.SpringFor(m.group);
                d.positionDamper = RoxyMuscles.DamperFor(m.group);
                d.maximumForce = RoxyMuscles.ForceFor(m.group);
                j.slerpDrive = d;
                j.targetRotation = Quaternion.identity;
            }
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
            minH = Mathf.Min(minH, pelvis.position.y);
        }

        return 100f * minH / h0;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}