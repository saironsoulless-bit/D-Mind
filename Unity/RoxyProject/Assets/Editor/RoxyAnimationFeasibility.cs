using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р“Р›РђР’РќР«Р™ Р—РђРњР•Р : Р”РћРЎРўРР–РРњРђ Р›Р РђРќРРњРђР¦РРЇ Р¤РР—РР§Р•РЎРљР?
///
/// Р—Рђ 20 Р РђРЈРќР”РћР’ РЇ РќР• РЎР”Р•Р›РђР› Р­РўРћР“Рћ Р—РђРњР•Р Рђ. Рђ РѕРЅ СЂРµС€Р°РµС‚ РІСЃС‘.
///
/// РРґРµСЏ: РїРѕРґР°С‚СЊ СѓРіР»С‹ РёР· РєР»РёРїР° РќРђРџР РЇРњРЈР® РІ С€Р°СЂРЅРёСЂС‹ (Р±РµР· СЃРµС‚Рё, Р±РµР· РѕР±СѓС‡РµРЅРёСЏ)
/// Рё РїРѕСЃРјРѕС‚СЂРµС‚СЊ вЂ” РїРѕР№РґС‘С‚ Р»Рё РѕРЅР°. Р­С‚Рѕ С‡РёСЃС‚Р°СЏ РїСЂРѕРІРµСЂРєР° С„РёР·РёРєРё:
///
///   вЂў Р•РЎР›Р РџРћР™Р”РЃРў вЂ” Р·РЅР°С‡РёС‚ Р°РЅРёРјР°С†РёСЏ РґРѕСЃС‚РёР¶РёРјР°, РјС‹С€С† С…РІР°С‚Р°РµС‚, Рё СЃРµС‚СЊ
///     РїСЂРѕСЃС‚Рѕ РґРѕР»Р¶РЅР° РІС‹СѓС‡РёС‚СЊ СЌС‚Рё СѓРіР»С‹. Behavioral cloning СЃСЂР°Р±РѕС‚Р°РµС‚.
///
///   вЂў Р•РЎР›Р РЈРџРђР”РЃРў вЂ” Р·РЅР°С‡РёС‚ Р°РЅРёРјР°С†РёСЏ РќР• РґРѕСЃС‚РёР¶РёРјР° СЃ С‚РµРєСѓС‰РёРјРё РјС‹С€С†Р°РјРё.
///     РўРѕРіРґР° РЅРёРєР°РєРѕРµ РѕР±СѓС‡РµРЅРёРµ РЅРµ РїРѕРјРѕР¶РµС‚: РЅР°РґРѕ РјРµРЅСЏС‚СЊ СЃРёР»Сѓ РјС‹С€С†,
///     РїСЂРµРґРµР»С‹ РёР»Рё РјР°СЃСЃС‹. Р РІСЃРµ 20 СЂР°СѓРЅРґРѕРІ РѕР±СѓС‡РµРЅРёСЏ Р±С‹Р»Рё РІРїСѓСЃС‚СѓСЋ.
///
/// Р­С‚Рѕ С‚РѕС‚ СЃР°РјС‹Р№ В«Р·Р°РјРµСЂ, РєРѕС‚РѕСЂС‹Р№ РЅР°РґРѕ Р±С‹Р»Рѕ СЃРґРµР»Р°С‚СЊ СЃРЅР°С‡Р°Р»Р°В».
/// </summary>
public static class RoxyAnimationFeasibility
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/feasibility.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
        "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/Р”РѕСЃС‚РёР¶РёРјР° Р»Рё Р°РЅРёРјР°С†РёСЏ")]
    public static void Run()
    {
        R.Clear();
        Line($"# Р”РћРЎРўРР–РРњРђ Р›Р РђРќРРњРђР¦РРЇ Р¤РР—РР§Р•РЎРљР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("СЌС‚Р°Р»РѕРЅ РЅРµ Р·Р°РіСЂСѓР¶РµРЅ"); Finish(); return; }
        Line($"СЌС‚Р°Р»РѕРЅ: {gait.Name}, РєР°РґСЂРѕРІ {gait.FrameCount}, РґР»РёРЅР° {gait.Duration:F2} СЃ");
        Line($"СЃСѓСЃС‚Р°РІС‹ РІ РєР»РёРїРµ: {string.Join(", ", gait.Joints)}");
        Line("");

        // РЎР РђР’РќРР’РђР•Рњ РўР Р Р’РђР РРђРќРўРђ
        Line("=== РўР Р Р’РђР РРђРќРўРђ РџР РћР“РћРќРђ ===");
        Line("  A) СѓРіР»С‹ РёР· РєР»РёРїР° РЅР°РїСЂСЏРјСѓСЋ, Р·Р°РјРµРґР»РµРЅРёРµ 3x");
        Line("  B) СѓРіР»С‹ РёР· РєР»РёРїР° РЅР°РїСЂСЏРјСѓСЋ, РѕР±С‹С‡РЅР°СЏ СЃРєРѕСЂРѕСЃС‚СЊ 1x");
        Line("  C) СѓРіР»С‹ РёР· РєР»РёРїР° РЅР°РїСЂСЏРјСѓСЋ, Р·Р°РјРµРґР»РµРЅРёРµ 6x (РјРµРґР»РµРЅРЅРµРµ РІСЃРµРіРѕ)");
        Line("");

        foreach (var (label, slow) in new[] {
            ("A) РєР»РёРї 3x", 3f), ("B) РєР»РёРї 1x", 1f), ("C) РєР»РёРї 6x", 6f) })
        {
            var r = Probe(gait, slow);
            Line($"--- {label} ---");
            Line($"  РІРїРµСЂС‘Рґ:      {r.fwd:F2} Рј");
            Line($"  РІС‹СЃРѕС‚Р° РјРёРЅ:  {r.minH:F0}%");
            Line($"  РїРѕРґСЉС‘Рј СЃС‚РѕРї: Р›{r.liftL:F1} Рџ{r.liftR:F1} СЃРј");
            Line($"  РІС‹РЅРѕСЃ СЃС‚РѕРї:  Р›{r.stepL:F1} Рџ{r.stepR:F1} СЃРј");
            Line($"  {(r.fell < 0 ? "РЅРµ СѓРїР°Р»Р°" : $"РЈРџРђР›Рђ РЅР° {r.fell:F1} СЃ")}");
            Line("");
        }

        Line("=== Р’Р«Р’РћР” ===");
        Line("Р•СЃР»Рё С…РѕС‚СЏ Р±С‹ РѕРґРёРЅ РІР°СЂРёР°РЅС‚ РёРґС‘С‚ РІРїРµСЂС‘Рґ Р±РµР· РїР°РґРµРЅРёСЏ вЂ”");
        Line("Р°РЅРёРјР°С†РёСЏ РґРѕСЃС‚РёР¶РёРјР°, Рё СЃРµС‚СЊ РґРѕР»Р¶РЅР° РµС‘ РїСЂРѕСЃС‚Рѕ РІС‹СѓС‡РёС‚СЊ.");
        Line("Р•СЃР»Рё РІСЃРµ РїР°РґР°СЋС‚ вЂ” Р°РЅРёРјР°С†РёСЏ РќР• РґРѕСЃС‚РёР¶РёРјР° СЃ С‚РµРєСѓС‰РёРјРё РјС‹С€С†Р°РјРё,");
        Line("Рё РѕР±СѓС‡РµРЅРёРµ Р±РµСЃРїРѕР»РµР·РЅРѕ: РЅР°РґРѕ РјРµРЅСЏС‚СЊ СЃРёР»Сѓ/РїСЂРµРґРµР»С‹/РјР°СЃСЃС‹.");

        Finish();
    }

    static (float fwd, float minH, float liftL, float liftR, float stepL, float stepR, float fell)
        Probe(RoxyGait gait, float slow)
    {
        // РїСЂРѕРіСЂРµРІ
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

        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        float minFlY = 999f, maxFlY = -999f, minFrY = 999f, maxFrY = -999f;
        float minFlZ = 999f, maxFlZ = -999f, minFrZ = 999f, maxFrZ = -999f;
        float minH = h0, fell = -1f;
        float phase = 0f;
        const float DT = 1f / 60f;

        for (int i = 0; i < 1200; i++)
        {
            phase += DT / slow;
            float phi = Mathf.Repeat(phase / gait.Duration, 1f);

            // РџРћР”РђРЃРњ РЈР“Р›Р« РР— РљР›РРџРђ РќРђРџР РЇРњРЈР® вЂ” Р‘Р•Р— РЎР•РўР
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

            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            float h = rig.pelvis.position.y;
            minH = Mathf.Min(minH, h);
            if (fell < 0f && h < h0 * 0.70f) fell = i * DT;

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

        float fwd = Vector3.Dot(rig.pelvis.position - start, Vector3.forward);
        return (fwd, 100f * minH / Mathf.Max(0.01f, h0),
                (maxFlY - minFlY) * 100f, (maxFrY - minFrY) * 100f,
                (maxFlZ - minFlZ) * 100f, (maxFrZ - minFrZ) * 100f, fell);
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}