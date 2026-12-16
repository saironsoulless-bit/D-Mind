using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТЕСТ 2: ЛОВЛЯ ЦМ ПРИ ТОЛЧКАХ + замер дрожания (4-й критерий теста 1).
///
/// ПРЕДЫДУЩАЯ ВЕРСИЯ БЫЛА НЕВЕРНА:
///   • применяла AddForce(Impulse) 50-300 Н·с — это удар в 2.8 м/с по груди
///     18 кг, нереалистично жёстко;
///   • путала имена при распаковке кортежа, поэтому «дрожание» показывало
///     высоту (99.167), а «макс скорость» — ошибку ЦМ (0.00).
///
/// Теперь толчок как от человека: сила прикладывается НЕПРЕРЫВНО 0.25 с
/// (15 кадров), то есть 100 Н × 0.25 с = 25 Н·с — ощутимый, но реальный толчок.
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

    [MenuItem("Roxy/ТЕСТ 2: толчки")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЕСТ 2: ЛОВЛЯ ЦМ ПРИ ТОЛЧКАХ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // ---- 1. ДРОЖАНИЕ В ПОКОЕ (4-й критерий теста 1) ----
        var rest = RunOne(0f, Vector3.zero, "push_rest");
        Line("=== ДРОЖАНИЕ В ПОКОЕ ===");
        Line($"  высота таза: {rest.height:F0}%");
        Line($"  сумма угловых скоростей 160 тел: {rest.shake:F2} рад/с");
        Line($"  максимум у одного тела: {rest.maxBody:F2} рад/с");
        Line($"  {(rest.shake < 3f ? "НЕ ДЁРГАЕТСЯ" : "ДЁРГАЕТСЯ")}");
        Line("");

        // ---- 2. ТОЛЧКИ ----
        Line("=== ТОЛЧКИ (сила держится 0.25 с) ===");
        Line("сила | импульс | сторона | высота | ЦМ после | вердикт");
        Line("-----|---------|---------|--------|----------|--------");

        var results = new List<(float f, string dir, float h, float com)>();
        foreach (float f in new[] { 60f, 120f, 200f, 300f })
        {
            foreach (var (dir, vec) in new[] {
                ("вперёд", Vector3.forward), ("назад", Vector3.back),
                ("вбок", Vector3.right), ("вбок2", Vector3.left) })
            {
                var r = RunOne(f, vec, $"push_{f:F0}_{dir}");
                results.Add((f, dir, r.height, r.comAfter));
                string v = r.height > 85f ? "УСТОЯЛА" : (r.height > 50f ? "просела" : "УПАЛА");
                Line($"{f,4:F0} | {f * 0.25f,6:F1} | {dir,-7} | {r.height,5:F0}% | " +
                     $"{r.comAfter,6:F1} см | {v}");
            }
        }

        // ---- 3. ИТОГ ----
        Line("");
        Line("=== ИТОГ ===");
        int ok120 = 0, ok200 = 0, ok300 = 0;
        foreach (var r in results)
        {
            if (r.f <= 120f && r.h > 85f) ok120++;
            if (r.f <= 200f && r.h > 85f) ok200++;
            if (r.f <= 300f && r.h > 85f) ok300++;
        }
        Line($"толчок 60-120 Н (импульс 15-30 Н·с): устояла {ok120} из 8");
        Line($"толчок 60-200 Н (импульс 15-50 Н·с): устояла {ok200} из 12");
        Line($"толчок 60-300 Н (импульс 15-75 Н·с): устояла {ok300} из 16");

        bool pass = ok120 >= 6 && rest.shake < 3f;
        Line("");
        Line(pass ? "ТЕСТ 2 ПРОЙДЕН" : "ТЕСТ 2 НЕ ПРОЙДЕН");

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
            // ТОЛЧОК: непрерывная сила 15 кадров (0.25 с), начиная с 2-й секунды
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

            // дрожание в покое: 3-8 секунда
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