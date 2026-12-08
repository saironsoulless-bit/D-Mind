using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р Р•РЁРђР®Р©РР™ Р—РђРњР•Р : РљР›РРџ + Р‘РђР›РђРќРЎРР РћР’Р©РРљ.
///
/// Р—РђРњР•Р  (feasibility): РєР»РёРї СЃР°Рј РїРѕ СЃРµР±Рµ РїР°РґР°РµС‚ РЅР° 0.4 СЃ РїСЂРё Р»СЋР±РѕР№ СЃРёР»Рµ
/// РјС‹С€С† Рё Р»СЋР±РѕР№ СЃРєРѕСЂРѕСЃС‚Рё. РќРѕ СЌС‚Рѕ РћР–РР”РђР•РњРћ: РєР»РёРї вЂ” СЌС‚Рѕ В«С…РѕРґСЊР±Р° РЅР° РјРµСЃС‚РµВ»,
/// РІ РЅС‘Рј РќР•Рў Р±Р°Р»Р°РЅСЃРёСЂРѕРІРєРё. Р–РёРІРѕР№ С‡РµР»РѕРІРµРє С‚РѕР¶Рµ СѓРїР°РґС‘С‚, РµСЃР»Рё Р±СѓРґРµС‚ РїСЂРѕСЃС‚Рѕ
/// РјР°С…Р°С‚СЊ РЅРѕРіР°РјРё РїРѕ РїСЂРѕРіСЂР°РјРјРµ.
///
/// Р—РЅР°С‡РёС‚ РІРѕРїСЂРѕСЃ РЅРµ В«РґРѕСЃС‚РёР¶РёРј Р»Рё РєР»РёРїВ», Р° В«РґРѕСЃС‚РёР¶РёРј Р»Рё РєР»РёРї Р’РњР•РЎРўР•
/// СЃ Р±Р°Р»Р°РЅСЃРѕРјВ». РџСЂРѕРІРµСЂСЏРµРј: РїРѕРґР°С‘Рј СѓРіР»С‹ РёР· РєР»РёРїР°, Р° RoxyBalance
/// РєРѕСЂСЂРµРєС‚РёСЂСѓРµС‚ РіРѕР»РµРЅРѕСЃС‚РѕРї Рё Р±С‘РґСЂР° РґР»СЏ СЂР°РІРЅРѕРІРµСЃРёСЏ.
///
/// Р•СЃР»Рё С‚Р°Рє РѕРЅР° РџРћР™Р”РЃРў вЂ” Р·РЅР°С‡РёС‚ С…РѕРґСЊР±Р° С„РёР·РёС‡РµСЃРєРё РІРѕР·РјРѕР¶РЅР°, Рё СЃРµС‚СЊ РґРѕР»Р¶РЅР°
/// РІС‹СѓС‡РёС‚СЊ СЂРѕРІРЅРѕ СЌС‚Сѓ РєРѕРјР±РёРЅР°С†РёСЋ: РєР»РёРї + Р±Р°Р»Р°РЅСЃ.
/// Р•СЃР»Рё РЈРџРђР”РЃРў вЂ” РґРµР»Рѕ РІ РіРµРѕРјРµС‚СЂРёРё (РЅРѕРіРё/СЃС‚РѕРїС‹/РїСЂРµРґРµР»С‹), Р° РЅРµ РІ СѓРїСЂР°РІР»РµРЅРёРё.
/// </summary>
public static class RoxyClipPlusBalance
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/clip_balance.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
        "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/РљР»РёРї РїР»СЋСЃ Р±Р°Р»Р°РЅСЃРёСЂРѕРІС‰РёРє")]
    public static void Run()
    {
        R.Clear();
        Line($"# РљР›РРџ + Р‘РђР›РђРќРЎРР РћР’Р©РРљ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("РЅРµС‚ СЌС‚Р°Р»РѕРЅР°"); Finish(); return; }

        // РўР Р Р’РђР РРђРќРўРђ
        foreach (var (label, useBalance, useClip) in new[] {
            ("1) С‚РѕР»СЊРєРѕ РєР»РёРї", false, true),
            ("2) С‚РѕР»СЊРєРѕ Р±Р°Р»Р°РЅСЃ", true, false),
            ("3) РєР»РёРї + Р±Р°Р»Р°РЅСЃ", true, true) })
        {
            var r = Probe(gait, useBalance, useClip);
            Line($"--- {label} ---");
            Line($"  РІРїРµСЂС‘Рґ:      {r.fwd:F2} Рј");
            Line($"  РІС‹СЃРѕС‚Р° РјРёРЅ:  {r.minH:F0}%");
            Line($"  РІС‹РЅРѕСЃР»РёРІРѕСЃС‚СЊ:{r.time:F1} СЃ РёР· 20");
            Line($"  РїРѕРґСЉС‘Рј СЃС‚РѕРї: Р›{r.liftL:F1} Рџ{r.liftR:F1} СЃРј");
            Line($"  РІС‹РЅРѕСЃ СЃС‚РѕРї:  Р›{r.stepL:F1} Рџ{r.stepR:F1} СЃРј");
            Line("");
        }

        Line("=== Р’Р«Р’РћР” ===");
        Line("Р•СЃР»Рё 'РєР»РёРї + Р±Р°Р»Р°РЅСЃ' РёРґС‘С‚ РІРїРµСЂС‘Рґ Рё РЅРµ РїР°РґР°РµС‚ вЂ”");
        Line("С…РѕРґСЊР±Р° Р¤РР—РР§Р•РЎРљР Р’РћР—РњРћР–РќРђ, Рё СЃРµС‚СЊ РґРѕР»Р¶РЅР° РІС‹СѓС‡РёС‚СЊ СЌС‚Сѓ РєРѕРјР±РёРЅР°С†РёСЋ.");

        Finish();
    }

    static (float fwd, float minH, float time, float liftL, float liftR, float stepL, float stepR)
        Probe(RoxyGait gait, bool useBalance, bool useClip)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        // НЕ ДУБЛИРОВАТЬ ФИЗИКУ: FixedUpdate в RoxyBalance тоже зовёт Step().
        // ЗАМЕР (diff_probe): без этого флага разброс был 2.2/2.7/4.4 с.
        body.externalStep = true;

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Vector3 start = rig.pelvis.position;

        body.enabledBalance = useBalance;
        body.ResetState();

        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        float minFlY = 999f, maxFlY = -999f, minFrY = 999f, maxFrY = -999f;
        float minFlZ = 999f, maxFlZ = -999f, minFrZ = 999f, maxFrZ = -999f;
        float minH = h0;
        float phase = 0f, aliveTime = 0f;
        const float DT = 1f / 60f;

        for (int i = 0; i < 1200; i++)
        {
            if (useClip)
            {
                phase += DT / 3f;
                float phi = Mathf.Repeat(phase / gait.Duration, 1f);
                gait.Sample(phi * gait.Duration, out var ang);
                if (ang != null)
                {
                    for (int k = 0; k < MotorJoints.Length; k++)
                    {
                        int col = gait.IndexOf(MotorJoints[k]);
                        if (col < 0 || col >= ang.Length) continue;
                        mus.SetTarget(MotorJoints[k], ang[col]);
                    }
                }
            }

            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            float h = rig.pelvis.position.y;
            minH = Mathf.Min(minH, h);
            if (h > h0 * 0.70f) aliveTime = i * DT;

            if (fl != null)
            {
                minFlY = Mathf.Min(minFlY, fl.position.y); maxFlY = Mathf.Max(maxFlY, fl.position.y);
                float z = fl.position.z - start.z;
                minFlZ = Mathf.Min(minFlZ, z); maxFlZ = Mathf.Max(maxFlZ, z);
            }
            if (fr != null)
            {
                minFrY = Mathf.Min(minFrY, fr.position.y); maxFrY = Mathf.Max(maxFrY, fr.position.y);
                float z = fr.position.z - start.z;
                minFrZ = Mathf.Min(minFrZ, z); maxFrZ = Mathf.Max(maxFrZ, z);
            }
        }

        return (Vector3.Dot(rig.pelvis.position - start, Vector3.forward),
                100f * minH / Mathf.Max(0.01f, h0), aliveTime,
                (maxFlY - minFlY) * 100f, (maxFrY - minFrY) * 100f,
                (maxFlZ - minFlZ) * 100f, (maxFrZ - minFrZ) * 100f);
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}