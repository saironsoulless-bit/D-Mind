using System;
using Stopwatch = System.Diagnostics.Stopwatch;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РџР РћР¤РР›РР РћР’РђРќРР• РћР¦Р•РќРљР: С‡С‚Рѕ Р·Р°РЅРёРјР°РµС‚ РІСЂРµРјСЏ РІ Evaluate().
/// </summary>
public static class RoxyTrainerProfile
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/trainer_profile.log";

    [MenuItem("Roxy/РџСЂРѕС„РёР»СЊ РѕР±СѓС‡РµРЅРёСЏ")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        Line($"# РџР РћР¤РР›Р¬ РћР‘РЈР§Р•РќРРЇ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();
        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        // НЕ ДУБЛИРОВАТЬ ФИЗИКУ: FixedUpdate в RoxyBalance тоже зовёт Step().
        // ЗАМЕР (diff_probe): без этого флага разброс был 2.2/2.7/4.4 с.
        body.externalStep = true;
        skin.rig = rig; skin.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        const int N = 300;

        // --- С‚РѕР»СЊРєРѕ С„РёР·РёРєР° ---
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < N; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        sw.Stop();
        double tPhysics = sw.Elapsed.TotalMilliseconds / N;
        Line($"  С„РёР·РёРєР°:            {tPhysics:F2} РјСЃ/С€Р°Рі");

        // --- С„РёР·РёРєР° + СЃРµРЅСЃРѕСЂС‹ Р±Р°Р»Р°РЅСЃР° ---
        sw.Restart();
        for (int i = 0; i < N; i++)
        {
            body.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        sw.Stop();
        double tBalance = sw.Elapsed.TotalMilliseconds / N;
        Line($"  + СЃРµРЅСЃРѕСЂС‹ Р¦Рњ:      {tBalance:F2} РјСЃ/С€Р°Рі (РґРµР»СЊС‚Р° {tBalance - tPhysics:F2})");

        // --- С„РёР·РёРєР° + СЃРµРЅСЃРѕСЂС‹ + РєРѕР¶Р° ---
        sw.Restart();
        for (int i = 0; i < N; i++)
        {
            body.Step(1f / 60f);
            skin.Sense();
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        sw.Stop();
        double tSkin = sw.Elapsed.TotalMilliseconds / N;
        Line($"  + РєРѕР¶Р°:            {tSkin:F2} РјСЃ/С€Р°Рі (РґРµР»СЊС‚Р° {tSkin - tBalance:F2})");

        Line("");
        Line($"  РРўРћР“Рћ РЅР° 600 С€Р°РіРѕРІ: {tSkin * 600 / 1000:F2} СЃ");
        Line($"  РЅР° 16000 РѕС†РµРЅРѕРє:    {tSkin * 600 * 16000 / 1000 / 3600:F1} С‡Р°СЃРѕРІ");
        Line("");
        Line($"  РґРѕР»СЏ РєРѕР¶Рё: {(tSkin - tBalance) / tSkin * 100:F0}%");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}