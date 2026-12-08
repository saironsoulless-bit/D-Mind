using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РЎР“РћР Р‘Р›Р•РќРќРћРЎРўР¬: РЅР°СЃРєРѕР»СЊРєРѕ РіРѕР»РѕРІР° РІС‹РЅРµСЃРµРЅР° РІРїРµСЂС‘Рґ РѕС‚РЅРѕСЃРёС‚РµР»СЊРЅРѕ С‚Р°Р·Р°.
///
/// Р—Р°РєР°Р·С‡РёРє: В«РѕРЅР° РІСЃРµРіРґР° РЅР°РєР»РѕРЅРµРЅР° РІРїРµСЂС‘Рґ, РјРµСЂСЊ РїРѕ РїРѕР»РѕР¶РµРЅРёСЋ РіРѕР»РѕРІС‹ вЂ”
/// РѕРЅР° СЃРіРѕСЂР±Р»РµРЅРЅР°СЏВ».
///
/// РњРѕР№ РїСЂРµР¶РЅРёР№ РїРѕРєР°Р·Р°С‚РµР»СЊ РЅР°РєР»РѕРЅР° (up С‚Р°Р·Р°) СЌС‚РѕРіРѕ РќР• РІРёРґРёС‚: С‚Р°Р· РјРѕР¶РµС‚
/// СЃС‚РѕСЏС‚СЊ РІРµСЂС‚РёРєР°Р»СЊРЅРѕ, Р° СЃРїРёРЅР° Рё С€РµСЏ РІС‹РЅРµСЃС‚Рё РіРѕР»РѕРІСѓ РІРїРµСЂС‘Рґ вЂ” СЌС‚Рѕ Рё РµСЃС‚СЊ
/// СЃРіРѕСЂР±Р»РµРЅРЅРѕСЃС‚СЊ. Р§РµР»РѕРІРµРє СЃС‚РѕРёС‚ СЃ РіРѕР»РѕРІРѕР№ РќРђР” С‚Р°Р·РѕРј.
///
/// РњРµСЂСЏРµРј: РіРѕСЂРёР·РѕРЅС‚Р°Р»СЊРЅРѕРµ СЃРјРµС‰РµРЅРёРµ РіРѕР»РѕРІС‹ РѕС‚ С‚Р°Р·Р°, РІРїРµСЂС‘Рґ Рё РІР±РѕРє.
/// РќРѕСЂРјР° РґР»СЏ РїСЂСЏРјРѕР№ РѕСЃР°РЅРєРё: 0 В± 3 СЃРј. РЎРіРѕСЂР±Р»РµРЅРЅРѕСЃС‚СЊ: РіРѕР»РѕРІР° РІРїРµСЂРµРґРё.
/// </summary>
public static class RoxyHunchProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hunch.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/РџСЂРѕРІРµСЂРєР° СЃРіРѕСЂР±Р»РµРЅРЅРѕСЃС‚Рё")]
    public static void Run()
    {
        R.Clear();
        Line($"# РЎР“РћР Р‘Р›Р•РќРќРћРЎРўР¬: Р“РћР›РћР’Рђ РћРўРќРћРЎРРўР•Р›Р¬РќРћ РўРђР—Рђ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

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

        var head = Find(root, "Head");
        var chest = Find(root, "Chest");
        var spine = Find(root, "Spine");

        // ---- РґРѕ СЃРёРјСѓР»СЏС†РёРё: РєР°Рє РІС‹СЃС‚Р°РІР»РµРЅР° РїРѕР·Р° ----
        rig.SetFrozen(true);
        mus.PrepareForStance();
        Physics.SyncTransforms();
        Line("=== РџРћР—Рђ РџРћРљРћРЇ (РґРѕ СЃРёРјСѓР»СЏС†РёРё) ===");
        Report(Line, rig, head, chest, spine);

        // ---- РїРѕСЃР»Рµ 20 СЃ СЃС‚РѕР№РєРё ----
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

        float maxFwd = -999f, sumFwd = 0f; int n = 0;
        for (int i = 0; i < 1200; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            if (i > 60 && head != null && rig.pelvis != null)
            {
                float fwd = Vector3.Dot(head.position - rig.pelvis.position, Vector3.forward);
                maxFwd = Mathf.Max(maxFwd, fwd);
                sumFwd += fwd; n++;
            }
        }

        Line("");
        Line("=== РџРћРЎР›Р• 20 РЎ РЎРўРћР™РљР ===");
        Report(Line, rig, head, chest, spine);

        float avgFwd = n > 0 ? sumFwd / n : 0f;
        Line("");
        Line("=== РРўРћР“ ===");
        Line($"  РіРѕР»РѕРІР° РІРїРµСЂРµРґРё С‚Р°Р·Р°: СЃСЂРµРґРЅРµРµ {avgFwd * 100:F1} СЃРј, РјР°РєСЃРёРјСѓРј {maxFwd * 100:F1} СЃРј");
        Line($"  {(avgFwd > 0.03f ? "РЎР“РћР Р‘Р›Р•РќРќРђРЇ вЂ” РіРѕР»РѕРІР° РІС‹РЅРµСЃРµРЅР° РІРїРµСЂС‘Рґ" : "РѕСЃР°РЅРєР° РїСЂСЏРјР°СЏ")}");
        Line($"  РЅРѕСЂРјР°: |СЃРјРµС‰РµРЅРёРµ| < 3 СЃРј");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Report(Action<string> Line, RagdollRig rig, Transform head, Transform chest, Transform spine)
    {
        if (rig.pelvis == null) { Line("  С‚Р°Р· РЅРµ РЅР°Р№РґРµРЅ"); return; }
        Vector3 hip = rig.pelvis.position;

        void One(string name, Transform t)
        {
            if (t == null) return;
            Vector3 d = t.position - hip;
            float fwd = Vector3.Dot(d, Vector3.forward) * 100f;
            float side = Vector3.Dot(d, Vector3.right) * 100f;
            float up = d.y * 100f;
            Line($"  {name,-8}: РІРїРµСЂС‘Рґ {fwd,6:F1} СЃРј, РІР±РѕРє {side,6:F1} СЃРј, РІРІРµСЂС… {up,6:F1} СЃРј");
        }

        One("Spine", spine);
        One("Chest", chest);
        One("Head", head);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}