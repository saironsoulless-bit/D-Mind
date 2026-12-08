using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Р§РўРћ Р Р•РђР›Р¬РќРћ Р”Р•Р›РђР®Рў РњР«РЁР¦Р« РџР Р РЎРўРћР™РљР•.
///
/// Р—Р°РєР°Р·С‡РёРє: В«РѕРЅР° РЅР°СѓС‡РёР»Р°СЃСЊ РЅР°РїСЂСЏРіР°С‚СЊ Р’РЎР• РјС‹С€С†С‹ Рё РґСѓРјР°РµС‚, С‡С‚Рѕ РїРѕР»СѓС‡РёС‚СЃСЏ.
/// РЇ РЅРµ СѓРІРёРґРµР» СЂР°Р±РѕС‚С‹ РіРѕР»РµРЅРµР№, РєРѕР»РµРЅРµР№, Р±С‘РґРµСЂ, СЃРїРёРЅС‹В».
///
/// Р­С‚Рѕ РїСЂРѕРІРµСЂСЏРµРјР°СЏ РіРёРїРѕС‚РµР·Р°. Р‘РёРѕРјРµС…Р°РЅРёРєР° С‡РµР»РѕРІРµРєР° (РёСЃС‚РѕС‡РЅРёРєРё):
///   вЂў РІ СЃРїРѕРєРѕР№РЅРѕР№ СЃС‚РѕР№РєРµ СЂР°Р±РѕС‚Р°СЋС‚ РїРѕС‡С‚Рё РўРћР›Р¬РљРћ РіРѕР»РµРЅРѕСЃС‚РѕРїС‹ вЂ” РєР°РјР±Р°Р»РѕРІРёРґРЅР°СЏ
///     РјС‹С€С†Р° (soleus) РґРµСЂР¶РёС‚ РЅР°РєР»РѕРЅ С‚РµР»Р° РІРїРµСЂС‘Рґ-РЅР°Р·Р°Рґ;
///   вЂў РєРѕР»РµРЅРё РІС‹РїСЂСЏРјР»РµРЅС‹, РЅРѕ РЅРµ Р·Р°Р±Р»РѕРєРёСЂРѕРІР°РЅС‹ вЂ” РєРІР°РґСЂРёС†РµРїСЃ РїРѕС‡С‚Рё РјРѕР»С‡РёС‚;
///   вЂў Р±С‘РґСЂР° СЂР°Р±РѕС‚Р°СЋС‚ С‚РѕР»СЊРєРѕ РЅР° Р±РѕРєРѕРІРѕР№ РЅР°РєР»РѕРЅ (РѕС‚РІРѕРґСЏС‰РёРµ), РїСЂРёС‡С‘Рј
///     В«СЂР°Р·РіСЂСѓР¶Р°СЏВ» РѕРґРЅСѓ РЅРѕРіСѓ Рё РЅР°РіСЂСѓР¶Р°СЏ РґСЂСѓРіСѓСЋ (hip load/unload);
///   вЂў СЃРїРёРЅР° Рё СЂСѓРєРё РїСЂР°РєС‚РёС‡РµСЃРєРё РЅРµ СѓС‡Р°СЃС‚РІСѓСЋС‚.
///
/// Р—РЅР°С‡РёС‚ РїСЂР°РІРёР»СЊРЅР°СЏ СЃС‚РѕР№РєР° вЂ” СЌС‚Рѕ РќР• СЂР°РІРЅРѕРјРµСЂРЅРѕРµ РЅР°РїСЂСЏР¶РµРЅРёРµ, Р°
/// Р°СЃРёРјРјРµС‚СЂРёСЏ: РіРѕР»РµРЅРѕСЃС‚РѕРїС‹ СЂР°Р±РѕС‚Р°СЋС‚, РѕСЃС‚Р°Р»СЊРЅРѕРµ РїРѕС‡С‚Рё РЅРµС‚.
///
/// РњРµСЂСЏРµРј РїРѕ РєР°Р¶РґРѕРјСѓ СЃСѓСЃС‚Р°РІСѓ: СѓРіРѕР», Р°РєС‚РёРІР°С†РёСЋ, РјРѕРјРµРЅС‚.
/// </summary>
public static class RoxyMuscleAudit
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/muscle_audit.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/РђСѓРґРёС‚ СЂР°Р±РѕС‚С‹ РјС‹С€С†")]
    public static void Run()
    {
        R.Clear();
        Line($"# РђРЈР”РРў Р РђР‘РћРўР« РњР«РЁР¦  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Р‘РёРѕРјРµС…Р°РЅРёРєР° С‡РµР»РѕРІРµРєР° РІ СЃРїРѕРєРѕР№РЅРѕР№ СЃС‚РѕР№РєРµ:");
        Line("  РіРѕР»РµРЅРѕСЃС‚РѕРї (РєР°РјР±Р°Р»РѕРІРёРґРЅР°СЏ) вЂ” РћРЎРќРћР’РќРђРЇ СЂР°Р±РѕС‚Р°, Р»РѕРІРёС‚ РЅР°РєР»РѕРЅ РІРїРµСЂС‘Рґ-РЅР°Р·Р°Рґ");
        Line("  РєРѕР»РµРЅРѕ вЂ” РІС‹РїСЂСЏРјР»РµРЅРѕ, РєРІР°РґСЂРёС†РµРїСЃ РїРѕС‡С‚Рё РјРѕР»С‡РёС‚");
        Line("  Р±РµРґСЂРѕ вЂ” РѕС‚РІРѕРґСЏС‰РёРµ РґР»СЏ Р±РѕРєРѕРІРѕРіРѕ РЅР°РєР»РѕРЅР°, РїРѕРїРµСЂРµРјРµРЅРЅРѕ");
        Line("  СЃРїРёРЅР°/СЂСѓРєРё вЂ” РїСЂР°РєС‚РёС‡РµСЃРєРё РЅРµ СѓС‡Р°СЃС‚РІСѓСЋС‚");
        Line("");

        var res = RunStand();

        Line("=== Р§РўРћ Р”Р•Р›РђР›Рђ РЎР•РўР¬ (СЃСЂРµРґРЅРµРµ Р·Р° 20 СЃ) ===");
        Line($"{"СЃСѓСЃС‚Р°РІ",-14} | {"СѓРіРѕР»В°",8} | {"В±СЂР°Р·Р±СЂРѕСЃ",9} | {"Р°РєС‚РёРІ%",8} | {"РјРѕРјРµРЅС‚",8} | РІРµСЂРґРёРєС‚");
        Line("---------------|----------|-----------|---------|----------|--------");

        foreach (var kv in res.OrderByDescending(k => k.Value.active))
        {
            var (ang, sd, act, torque) = kv.Value;
            string v;
            if (kv.Key.Contains("Foot"))
                v = act > 20f ? "СЂР°Р±РѕС‚Р°РµС‚ (РЅСѓР¶РЅРѕ)" : "РњРћР›Р§РРў (РґРѕР»Р¶РµРЅ СЂР°Р±РѕС‚Р°С‚СЊ)";
            else if (kv.Key.Contains("Knee"))
                v = act < 30f ? "РјРѕР»С‡РёС‚ (РЅРѕСЂРјР°)" : "Р—РђР–РђРў (РґРѕР»Р¶РµРЅ РјРѕР»С‡Р°С‚СЊ)";
            else if (kv.Key == "Left leg" || kv.Key == "Right leg")
                v = act < 35f ? "РЅРѕСЂРјР°" : "Р—РђР–РђРўРћ (РЅСѓР¶РЅРѕ РјРµРЅСЊС€Рµ)";
            else
                v = act < 25f ? "РЅРѕСЂРјР°" : "Р—РђР–РђРўРћ (РґРѕР»Р¶РЅРѕ РјРѕР»С‡Р°С‚СЊ)";

            Line($"{kv.Key,-14} | {ang,8:F1} | {sd,9:F2} | {act,8:F0} | {torque,8:F0} | {v}");
        }

        float feetAct = res.Where(k => k.Key.Contains("Foot")).Average(k => k.Value.active);
        float kneeAct = res.Where(k => k.Key.Contains("Knee")).Average(k => k.Value.active);
        float torsoAct = res.Where(k => k.Key == "Spine" || k.Key == "Chest").Average(k => k.Value.active);
        float hipAct = res.Where(k => k.Key.Contains("leg")).Average(k => k.Value.active);

        Line("");
        Line("=== РЎР’РћР”РљРђ ===");
        Line($"  РіРѕР»РµРЅРѕСЃС‚РѕРїС‹: {feetAct:F0}%  (РґРѕР»Р¶РЅС‹ Р±С‹С‚СЊ РіР»Р°РІРЅС‹РјРё)");
        Line($"  РєРѕР»РµРЅРё:      {kneeAct:F0}%  (РґРѕР»Р¶РЅС‹ РїРѕС‡С‚Рё РјРѕР»С‡Р°С‚СЊ)");
        Line($"  Р±С‘РґСЂР°:       {hipAct:F0}%");
        Line($"  РєРѕСЂРїСѓСЃ:      {torsoAct:F0}%  (РґРѕР»Р¶РµРЅ РјРѕР»С‡Р°С‚СЊ)");
        Line("");
        bool balanced = feetAct > kneeAct * 1.5f && feetAct > torsoAct;
        Line(balanced
            ? "Р РђРЎРџР Р•Р”Р•Р›Р•РќРР• РџРћРҐРћР–Р• РќРђ Р§Р•Р›РћР’Р•Р§Р•РЎРљРћР•: РіРѕР»РµРЅРѕСЃС‚РѕРї РІРµРґС‘С‚"
            : "РЎР•РўР¬ Р–РњРЃРў Р’РЎРЃ Р РђР’РќРћРњР•Р РќРћ вЂ” РЅРµ С‡РµР»РѕРІРµС‡РµСЃРєРёР№ РїР°С‚С‚РµСЂРЅ");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Dictionary<string, (float ang, float sd, float active, float torque)> RunStand()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>();
        if (cord == null) cord = root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        // НЕ ДУБЛИРОВАТЬ ФИЗИКУ: FixedUpdate в RoxyBalance тоже зовёт Step().
        // ЗАМЕР (diff_probe): без этого флага разброс был 2.2/2.7/4.4 с.
        body.externalStep = true;
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = MotorJoints;
        cord.brainPath = BrainPath;
        cord.EnsureInit();
        cord.LoadBrain();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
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

        var acc = new Dictionary<string, (float sumAng, float sumAct, float sumTorque, int n,
                                          float minA, float maxA)>();
        foreach (var nm in MotorJoints)
            acc[nm] = (0f, 0f, 0f, 0, 999f, -999f);

        float hipsMin = rig.pelvis.position.y;
        float hips0 = hipsMin;

        for (int i = 0; i < 1200; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
            hipsMin = Mathf.Min(hipsMin, rig.pelvis.position.y);

            if (i < 30) continue;   // РїСЂРѕРїСѓСЃС‚РёС‚СЊ РїРµСЂРІС‹Рµ РїРѕР»СЃРµРєСѓРЅРґС‹

            foreach (var m in mus.All)
            {
                if (!acc.ContainsKey(m.bone)) continue;
                var j = m.joint;
                if (j == null) continue;

                // СѓРіРѕР» РѕС‚ РїРѕР·С‹ РїРѕРєРѕСЏ
                float ang = Quaternion.Angle(j.transform.localRotation, Quaternion.identity);
                // Р°РєС‚РёРІР°С†РёСЏ = РґРѕР»СЏ РѕС‚ РјР°РєСЃРёРјР°Р»СЊРЅРѕР№ СЃРёР»С‹ СЌС‚РѕР№ РіСЂСѓРїРїС‹
                float act = m.joint.slerpDrive.maximumForce /
                            Mathf.Max(1f, RoxyMuscles.ForceFor(m.group)) * 100f;
                float torque = m.joint.slerpDrive.maximumForce;

                var cur = acc[m.bone];
                acc[m.bone] = (cur.sumAng + ang, cur.sumAct + act, cur.sumTorque + torque, cur.n + 1,
                               Mathf.Min(cur.minA, ang), Mathf.Max(cur.maxA, ang));
            }
        }

        Line($"РІС‹СЃРѕС‚Р° С‚Р°Р·Р° Р·Р° 20 СЃ: {100f * hipsMin / hips0:F0}%");
        Line("");

        var outp = new Dictionary<string, (float, float, float, float)>();
        foreach (var kv in acc)
        {
            var v = kv.Value;
            if (v.n == 0) continue;
            outp[kv.Key] = (v.sumAng / v.n, v.maxA - v.minA, v.sumAct / v.n, v.sumTorque / v.n);
        }
        return outp;
    }
}