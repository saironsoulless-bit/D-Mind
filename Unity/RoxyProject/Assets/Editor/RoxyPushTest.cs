using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РўР•РЎРў 2: Р›РћР’Р›РЇ Р¦Рњ РџР Р РўРћР›Р§РљРђРҐ + Р·Р°РјРµСЂ РґСЂРѕР¶Р°РЅРёСЏ (4-Р№ РєСЂРёС‚РµСЂРёР№ С‚РµСЃС‚Р° 1).
///
/// РџР Р•Р”Р«Р”РЈР©РђРЇ Р’Р•Р РЎРРЇ Р‘Р«Р›Рђ РќР•Р’Р•Р РќРђ:
///   вЂў РїСЂРёРјРµРЅСЏР»Р° AddForce(Impulse) 50-300 РќВ·СЃ вЂ” СЌС‚Рѕ СѓРґР°СЂ РІ 2.8 Рј/СЃ РїРѕ РіСЂСѓРґРё
///     18 РєРі, РЅРµСЂРµР°Р»РёСЃС‚РёС‡РЅРѕ Р¶С‘СЃС‚РєРѕ;
///   вЂў РїСѓС‚Р°Р»Р° РёРјРµРЅР° РїСЂРё СЂР°СЃРїР°РєРѕРІРєРµ РєРѕСЂС‚РµР¶Р°, РїРѕСЌС‚РѕРјСѓ В«РґСЂРѕР¶Р°РЅРёРµВ» РїРѕРєР°Р·С‹РІР°Р»Рѕ
///     РІС‹СЃРѕС‚Сѓ (99.167), Р° В«РјР°РєСЃ СЃРєРѕСЂРѕСЃС‚СЊВ» вЂ” РѕС€РёР±РєСѓ Р¦Рњ (0.00).
///
/// РўРµРїРµСЂСЊ С‚РѕР»С‡РѕРє РєР°Рє РѕС‚ С‡РµР»РѕРІРµРєР°: СЃРёР»Р° РїСЂРёРєР»Р°РґС‹РІР°РµС‚СЃСЏ РќР•РџР Р•Р Р«Р’РќРћ 0.25 СЃ
/// (15 РєР°РґСЂРѕРІ), С‚Рѕ РµСЃС‚СЊ 100 Рќ Г— 0.25 СЃ = 25 РќВ·СЃ вЂ” РѕС‰СѓС‚РёРјС‹Р№, РЅРѕ СЂРµР°Р»СЊРЅС‹Р№ С‚РѕР»С‡РѕРє.
/// </summary>
public static class RoxyPushTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/push_test.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/РўР•РЎРў 2: С‚РѕР»С‡РєРё")]
    public static void Run()
    {
        R.Clear();
        Line($"# РўР•РЎРў 2: Р›РћР’Р›РЇ Р¦Рњ РџР Р РўРћР›Р§РљРђРҐ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // ---- 1. Р”Р РћР–РђРќРР• Р’ РџРћРљРћР• (4-Р№ РєСЂРёС‚РµСЂРёР№ С‚РµСЃС‚Р° 1) ----
        var rest = RunOne(0f, Vector3.zero, "push_rest");
        Line("=== Р”Р РћР–РђРќРР• Р’ РџРћРљРћР• ===");
        Line($"  РІС‹СЃРѕС‚Р° С‚Р°Р·Р°: {rest.height:F0}%");
        Line($"  СЃСѓРјРјР° СѓРіР»РѕРІС‹С… СЃРєРѕСЂРѕСЃС‚РµР№ 160 С‚РµР»: {rest.shake:F2} СЂР°Рґ/СЃ");
        Line($"  РјР°РєСЃРёРјСѓРј Сѓ РѕРґРЅРѕРіРѕ С‚РµР»Р°: {rest.maxBody:F2} СЂР°Рґ/СЃ");
        Line($"  {(rest.shake < 3f ? "РќР• Р”РЃР Р“РђР•РўРЎРЇ" : "Р”РЃР Р“РђР•РўРЎРЇ")}");
        Line("");

        // ---- 2. РўРћР›Р§РљР ----
        Line("=== РўРћР›Р§РљР (СЃРёР»Р° РґРµСЂР¶РёС‚СЃСЏ 0.25 СЃ) ===");
        Line("СЃРёР»Р° | РёРјРїСѓР»СЊСЃ | СЃС‚РѕСЂРѕРЅР° | РІС‹СЃРѕС‚Р° | Р¦Рњ РїРѕСЃР»Рµ | РІРµСЂРґРёРєС‚");
        Line("-----|---------|---------|--------|----------|--------");

        var results = new List<(float f, string dir, float h, float com)>();
        foreach (float f in new[] { 60f, 120f, 200f, 300f })
        {
            foreach (var (dir, vec) in new[] {
                ("РІРїРµСЂС‘Рґ", Vector3.forward), ("РЅР°Р·Р°Рґ", Vector3.back),
                ("РІР±РѕРє", Vector3.right), ("РІР±РѕРє2", Vector3.left) })
            {
                var r = RunOne(f, vec, $"push_{f:F0}_{dir}");
                results.Add((f, dir, r.height, r.comAfter));
                string v = r.height > 85f ? "РЈРЎРўРћРЇР›Рђ" : (r.height > 50f ? "РїСЂРѕСЃРµР»Р°" : "РЈРџРђР›Рђ");
                Line($"{f,4:F0} | {f * 0.25f,6:F1} | {dir,-7} | {r.height,5:F0}% | " +
                     $"{r.comAfter,6:F1} СЃРј | {v}");
            }
        }

        // ---- 3. РРўРћР“ ----
        Line("");
        Line("=== РРўРћР“ ===");
        int ok120 = 0, ok200 = 0, ok300 = 0;
        foreach (var r in results)
        {
            if (r.f <= 120f && r.h > 85f) ok120++;
            if (r.f <= 200f && r.h > 85f) ok200++;
            if (r.f <= 300f && r.h > 85f) ok300++;
        }
        Line($"С‚РѕР»С‡РѕРє 60-120 Рќ (РёРјРїСѓР»СЊСЃ 15-30 РќВ·СЃ): СѓСЃС‚РѕСЏР»Р° {ok120} РёР· 8");
        Line($"С‚РѕР»С‡РѕРє 60-200 Рќ (РёРјРїСѓР»СЊСЃ 15-50 РќВ·СЃ): СѓСЃС‚РѕСЏР»Р° {ok200} РёР· 12");
        Line($"С‚РѕР»С‡РѕРє 60-300 Рќ (РёРјРїСѓР»СЊСЃ 15-75 РќВ·СЃ): СѓСЃС‚РѕСЏР»Р° {ok300} РёР· 16");

        bool pass = ok120 >= 6 && rest.shake < 3f;
        Line("");
        Line(pass ? "РўР•РЎРў 2 РџР РћР™Р”Р•Рќ" : "РўР•РЎРў 2 РќР• РџР РћР™Р”Р•Рќ");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    struct Res { public float height, comAfter, shake, maxBody; }

    static Res RunOne(float force, Vector3 dir, string shotName)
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

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        float minH = h0;
        float comAfter = 0f;

        float shakeSum = 0f; int shakeFrames = 0; float maxBody = 0f;
        var chest = Find(root, "Chest");

        for (int i = 0; i < 600; i++)
        {
            // РўРћР›Р§РћРљ: РЅРµРїСЂРµСЂС‹РІРЅР°СЏ СЃРёР»Р° 15 РєР°РґСЂРѕРІ (0.25 СЃ), РЅР°С‡РёРЅР°СЏ СЃ 2-Р№ СЃРµРєСѓРЅРґС‹
            if (force > 0f && i >= 120 && i < 135 && chest != null)
            {
                var rb = chest.GetComponent<Rigidbody>();
                if (rb != null) rb.AddForce(dir * force, ForceMode.Force);
            }

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, hips.position.y);

            // РґСЂРѕР¶Р°РЅРёРµ РІ РїРѕРєРѕРµ: 3-8 СЃРµРєСѓРЅРґР°
            if (force == 0f && i > 180 && i < 480)
            {
                float sum = 0f;
                foreach (var rb in rig.bodies)
                {
                    if (rb == null) continue;
                    float w = rb.angularVelocity.magnitude;
                    sum += w;
                    if (w > maxBody) maxBody = w;
                }
                shakeSum += sum;
                shakeFrames++;
            }

            if (force > 0f && i == 240) comAfter = body.comError * 100f;
        }

        if (force == 0f) Render(shotName);

        return new Res
        {
            height = 100f * minH / h0,
            comAfter = comAfter,
            shake = shakeFrames > 0 ? shakeSum / shakeFrames : 0f,
            maxBody = maxBody
        };
    }

    static void Render(string name)
    {
        var camGo = GameObject.Find("Main Camera");
        if (camGo == null) { camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera"; }
        var cam = camGo.GetComponent<Camera>();
        if (cam == null) cam = camGo.AddComponent<Camera>();
        cam.transform.position = new Vector3(0f, 1.05f, 2.3f);
        cam.transform.LookAt(new Vector3(0f, 0.95f, 0f));
        cam.fieldOfView = 48f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.16f, 0.18f, 0.22f);

        if (GameObject.Find("KeyLight") == null)
        {
            var l = new GameObject("KeyLight");
            var lc = l.AddComponent<Light>();
            lc.type = LightType.Directional;
            lc.intensity = 1.5f;
            lc.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
        }

        Directory.CreateDirectory(OutDir);
        int w = 640, h = 640;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes($"{OutDir}/{name}.png", tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}