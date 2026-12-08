using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РўР Р•РќР•Р  Р”Р’РЈРҐ РџРђР РђРњР•РўР РћР’: Р”РћР›РЇ РљРћР Р Р•РљР¦РР + РЎР”Р’РР“ Р¦Рњ.
///
/// Р—РђРњР•Р  (hybrid, СЂСѓС‡РЅРѕР№ РїРµСЂРµР±РѕСЂ):
///   РєРѕСЂСЂРµРєС†РёСЏ 0.25, Р¦Рњ 0 СЃРј   -> 2.1 СЃ, РїР°РґРµРЅРёРµ
///   РєРѕСЂСЂРµРєС†РёСЏ 0.10, Р¦Рњ 10 СЃРј  -> 6.2 СЃ, С€Р°Рі РµСЃС‚СЊ (РІС‹РЅРѕСЃ 44 СЃРј)
///
/// Р—РЅР°С‡РёС‚ РїСЂР°РІРёР»СЊРЅР°СЏ Р°СЂС…РёС‚РµРєС‚СѓСЂР°: РљР›РРџ Р¤РРљРЎРР РћР’РђРќ (РґР°С‘С‚ С€Р°Рі),
/// РЎР•РўР¬ Р”Р•Р Р–РРў РўРћР РЎ (СѓР¶Рµ СѓРјРµРµС‚, СЃС‚РѕР№РєР° 99%), Р° РѕР±СѓС‡Р°СЋС‚СЃСЏ Р’РЎР•Р“Рћ 2 Р§РРЎР›Рђ:
///   вЂў clipCorrectionGain вЂ” РЅР°СЃРєРѕР»СЊРєРѕ СЃРµС‚СЊ РїРѕРїСЂР°РІР»СЏРµС‚ РєР»РёРї
///   вЂў comTargetOffsetZ   вЂ” РЅР°СЃРєРѕР»СЊРєРѕ РІРїРµСЂС‘Рґ РґРµСЂР¶Р°С‚СЊ Р¦Рњ
///
/// Р­С‚Рѕ Р·Р°РґР°С‡Р° РІ 20 СЂР°Р· РјРµРЅСЊС€Рµ, С‡РµРј 42 РІС‹С…РѕРґР°. Р РѕРЅР° СЂРµС€Р°РµРјР°:
/// РїСЂРѕСЃС‚СЂР°РЅСЃС‚РІРѕ РїРѕРёСЃРєР° 2D, Р° РЅРµ 42D.
/// </summary>
public static class RoxyWalkTuner
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/tuner.log";
    const string ResultPath = "C:/SAIRON/Roxy/Brain/walk_tuning.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] AllJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    static readonly string[] LegJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot",
    };

    const int POP = 16;
    const int GENS = 30;
    const int STEPS = 900;   // 15 СЃРµРєСѓРЅРґ

    [MenuItem("Roxy/РўСЋРЅРµСЂ С…РѕРґСЊР±С‹ (2 РїР°СЂР°РјРµС‚СЂР°)")]
    public static void Run()
    {
        R.Clear();
        Line($"# РўР®РќР•Р  РҐРћР”Р¬Р‘Р«  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"РїРѕРїСѓР»СЏС†РёСЏ {POP}, РїРѕРєРѕР»РµРЅРёР№ {GENS}, СЌРїРёР·РѕРґ {STEPS / 60f:F0} СЃ");
        Line("");

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Line("РЅРµС‚ СЌС‚Р°Р»РѕРЅР°"); Finish(); return; }

        var rng = new System.Random(12345);

        // РіРµРЅРѕРј: [gain, comZ]
        var pop = new float[POP, 2];
        for (int i = 0; i < POP; i++)
        {
            pop[i, 0] = 0.02f + (float)rng.NextDouble() * 0.40f;   // gain 0.02..0.42
            pop[i, 1] = (float)rng.NextDouble() * 0.20f;           // comZ 0..0.20
        }

        var best = new float[2];
        float bestFit = -1f;

        for (int gen = 1; gen <= GENS; gen++)
        {
            var fit = new float[POP];
            var det = new string[POP];

            for (int i = 0; i < POP; i++)
            {
                var r = Eval(gait, pop[i, 0], pop[i, 1]);
                fit[i] = r.fit;
                det[i] = $"t={r.alive:F1}СЃ fwd={r.fwd:F2}Рј РІС‹РЅРѕСЃ={r.step:F0}СЃРј РїРѕРґСЉС‘Рј={r.lift:F0}СЃРј";
            }

            // РѕС‚Р±РѕСЂ
            var idx = new int[POP];
            for (int i = 0; i < POP; i++) idx[i] = i;
            Array.Sort((float[])fit.Clone(), idx);
            Array.Reverse(idx);

            if (fit[idx[0]] > bestFit)
            {
                bestFit = fit[idx[0]];
                best[0] = pop[idx[0], 0];
                best[1] = pop[idx[0], 1];
            }

            if (gen % 3 == 0 || gen == 1)
                Line($"РїРѕРє {gen,3}: Р»СѓС‡С€РёР№ {fit[idx[0]]:F3} СЂРµРєРѕСЂРґ {bestFit:F3} | " +
                     $"gain {pop[idx[0], 0]:F3} Р¦Рњ {pop[idx[0], 1] * 100:F0}СЃРј | {det[idx[0]]}");

            // СЂР°Р·РјРЅРѕР¶РµРЅРёРµ
            var next = new float[POP, 2];
            for (int i = 0; i < POP; i++)
            {
                if (i < 4)   // СЌР»РёС‚Р°
                {
                    next[i, 0] = pop[idx[i], 0];
                    next[i, 1] = pop[idx[i], 1];
                }
                else
                {
                    int p = idx[rng.Next(0, POP / 2)];
                    next[i, 0] = Mathf.Clamp(pop[p, 0] + (float)(rng.NextDouble() * 2 - 1) * 0.05f, 0.01f, 0.6f);
                    next[i, 1] = Mathf.Clamp(pop[p, 1] + (float)(rng.NextDouble() * 2 - 1) * 0.03f, 0f, 0.25f);
                }
            }
            pop = next;
        }

        Line("");
        Line($"=== Р›РЈР§РЁРР™ Р Р•Р—РЈР›Р¬РўРђРў ===");
        Line($"  gain = {best[0]:F4}");
        Line($"  comTargetOffsetZ = {best[1]:F4} Рј ({best[1] * 100:F1} СЃРј)");
        Line($"  С„РёС‚РЅРµСЃ = {bestFit:F3}");

        // СЃРѕС…СЂР°РЅРёС‚СЊ
        Directory.CreateDirectory(Path.GetDirectoryName(ResultPath));
        var inv = CultureInfo.InvariantCulture;
        File.WriteAllText(ResultPath, string.Format(inv,
            "{{\n  \"clipCorrectionGain\": {0:F4},\n  \"comTargetOffsetZ\": {1:F4},\n  \"fitness\": {2:F4}\n}}\n",
            best[0], best[1], bestFit));
        Line($"  СЃРѕС…СЂР°РЅРµРЅРѕ: {ResultPath}");

        Finish();
    }

    struct Res { public float fit, alive, fwd, step, lift; }

    static Res Eval(RoxyGait gait, float gain, float comZ)
    {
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
        cord.motorJoints = AllJoints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit();
        cord.LoadBrain();
        cord.clipCorrectionGain = gain;
        body.comTargetOffset = new Vector3(0f, 0f, comZ);

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        { Line("!!! СЂР°Р·РјРµСЂРЅРѕСЃС‚СЊ"); return default; }

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Vector3 start = rig.pelvis.position;

        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        float minFlZ = 999f, maxFlZ = -999f, minFrZ = 999f, maxFrZ = -999f;
        float minFlY = 999f, maxFlY = -999f, minFrY = 999f, maxFrY = -999f;
        float alive = 0f, minH = h0;
        bool fell = false;
        float phase = 0f;
        const float DT = 1f / 60f;

        // РЎР‘Р РћРЎ РЎРћРЎРўРћРЇРќРРЇ РџР•Р Р•Р” РљРђР–Р”Р«Рњ Р­РџРР—РћР”РћРњ.
        // Р—РђРњР•Р  (СЂР°СЃС…РѕР¶РґРµРЅРёРµ): С‚СЋРЅРµСЂ РґР°РІР°Р» 8.8 СЃ, Р° С‚РµСЃС‚ СЃ С‚РµРјРё Р¶Рµ
        // РїР°СЂР°РјРµС‚СЂР°РјРё вЂ” 2.1 СЃ. РџСЂРёС‡РёРЅР°: clipBaseAngle РќР• СЃР±СЂР°СЃС‹РІР°Р»СЃСЏ,
        // Рё Р·РЅР°С‡РµРЅРёСЏ РѕС‚ РїСЂРµРґС‹РґСѓС‰РµР№ РѕСЃРѕР±Рё РїСЂРѕС‚РµРєР°Р»Рё РІ СЃР»РµРґСѓСЋС‰РёР№ СЌРїРёР·РѕРґ.
        // 480 СЌРїРёР·РѕРґРѕРІ РїРѕРґСЂСЏРґ РЅР°РєР°РїР»РёРІР°Р»Рё РјСѓСЃРѕСЂ.
        cord.clipBaseAngle = new Dictionary<string, float>();
        cord.active = true;

        for (int i = 0; i < STEPS; i++)
        {
            phase += DT;
            float phi = Mathf.Repeat(phase / gait.Duration, 1f);
            gait.Sample(phi * gait.Duration, out var ang);
            if (ang != null)
            {
                for (int k = 0; k < LegJoints.Length; k++)
                {
                    int col = gait.IndexOf(LegJoints[k]);
                    if (col < 0 || col >= ang.Length) continue;
                    cord.clipBaseAngle[LegJoints[k]] = ang[col];
                }
            }

            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            float h = rig.pelvis.position.y;
            minH = Mathf.Min(minH, h);
            // РќР•РџР Р•Р Р«Р’РќРћР• Р’Р Р•РњРЇ Р”Рћ РџР•Р Р’РћР“Рћ РџРђР”Р•РќРРЇ.
            //
            // Р‘РђР“: Р±С‹Р»Рѕ if (h > h0*0.70f) alive = i*DT вЂ” СЌС‚Рѕ РџРћРЎР›Р•Р”РќРР™
            // РјРѕРјРµРЅС‚ РІС‹С€Рµ 70%, Р° РЅРµ РІСЂРµРјСЏ С…РѕРґСЊР±С‹. Р•СЃР»Рё РѕРЅР° РїР°РґР°РµС‚ РЅР° 2 СЃ,
            // РѕС‚СЃРєР°РєРёРІР°РµС‚ РЅР° 10 СЃ Рё СЃРЅРѕРІР° РїР°РґР°РµС‚ вЂ” alive = 10, С…РѕС‚СЏ С…РѕРґРёР»Р° 2.
            // РР·-Р·Р° СЌС‚РѕРіРѕ С‚СЋРЅРµСЂ РїРѕРєР°Р·С‹РІР°Р» 14.5 СЃ С‚Р°Рј, РіРґРµ СЂРµР°Р»СЊРЅРѕ 2.1 СЃ.
            if (!fell && h < h0 * 0.70f) fell = true;
            if (!fell) alive = (i + 1) * DT;

            if (fl != null)
            {
                float z = fl.position.z - start.z;
                minFlZ = Mathf.Min(minFlZ, z); maxFlZ = Mathf.Max(maxFlZ, z);
                minFlY = Mathf.Min(minFlY, fl.position.y); maxFlY = Mathf.Max(maxFlY, fl.position.y);
            }
            if (fr != null)
            {
                float z = fr.position.z - start.z;
                minFrZ = Mathf.Min(minFrZ, z); maxFrZ = Mathf.Max(maxFrZ, z);
                minFrY = Mathf.Min(minFrY, fr.position.y); maxFrY = Mathf.Max(maxFrY, fr.position.y);
            }
        }

        float fwd = Vector3.Dot(rig.pelvis.position - start, Vector3.forward);
        float step = Mathf.Max(maxFlZ - minFlZ, maxFrZ - minFrZ) * 100f;
        float lift = Mathf.Max(maxFlY - minFlY, maxFrY - minFrY) * 100f;

        // Р¤РРўРќР•РЎ: РІСЂРµРјСЏ РЅР° РЅРѕРіР°С… вЂ” РіР»Р°РІРЅРѕРµ. РџР»СЋСЃ РїСЂРѕРґРІРёР¶РµРЅРёРµ Рё С€Р°Рі.
        float fTime = Mathf.Clamp01(alive / (STEPS * DT));
        float fFwd = Mathf.Clamp01(fwd / 3f);
        float fStep = Mathf.Clamp01(step / 30f);
        float fLift = Mathf.Clamp01(lift / 10f);

        // РЁРђР“ вЂ” РЈРЎР›РћР’РР• Р”РћРџРЈРЎРљРђ: РЅРµС‚ РІС‹РЅРѕСЃР° вЂ” РЅРµС‚ РѕС‡РєРѕРІ
        float fit = fStep < 0.3f ? 0f
                  : (0.55f * fTime + 0.25f * fFwd + 0.15f * fStep + 0.05f * fLift);

        return new Res { fit = fit, alive = alive, fwd = fwd, step = step, lift = lift };
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}