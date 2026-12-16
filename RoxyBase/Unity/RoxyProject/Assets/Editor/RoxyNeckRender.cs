using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ВИЗУАЛЬНЫЙ ЗАМЕР ШЕИ: рендер сбоку, спереди, сзади + тест толчка.
///
/// Заказчик: «собери плеер, посмотри шею визуально».
/// Плеер даёт только фронтальный вид. Здесь рендерим четыре ракурса
/// с одним и тем же мозгом, чтобы оценить изгиб шеи.
///
/// Вопросы:
///   • Шея сбоку: изгиб 11° заметен? Уродливо или нормально?
///   • Шея спереди: голова ровно? Не вывернута?
///   • Толчок: шея держится или складывается?
/// </summary>
public static class RoxyNeckRender
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutDir = "C:/SAIRON/Roxy/Docs/neck";
    const string OutLog = "C:/SAIRON/Roxy/Docs/neck_render.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    [MenuItem("Roxy/Рендер шеи (4 ракурса)")]
    public static void Run()
    {
        R.Clear();
        Directory.CreateDirectory(OutDir);
        Line($"# РЕНДЕР ШЕИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        body.externalStep = true;
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = Joints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit(); cord.LoadBrain();

        // камера и свет
        var camGo = new GameObject("RenderCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
        cam.fieldOfView = 32f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 50f;

        var lightGo = new GameObject("RenderLight");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.4f;
        lightGo.transform.rotation = Quaternion.Euler(45f, 30f, 0f);

        var fillGo = new GameObject("FillLight");
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = 0.6f;
        fillGo.transform.rotation = Quaternion.Euler(15f, -140f, 0f);

        // сброс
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
            if (rb != null && !rb.isKinematic)
            { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();
        cord.active = true;

        // 8 с на стабилизацию
        for (int i = 0; i < 480; i++) { cord.Think(1f / 60f); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); body.Step(1f / 60f); }

        var head = Find(rig, "Head");
        var chest = Find(rig, "Chest");
        Vector3 focus = chest != null ? (chest.position + head.position) * 0.5f : rig.pelvis.position + Vector3.up;

        Line("=== РАКУРСЫ (фокус на шее) ===");
        Shot(cam, focus, new Vector3(0f, 0f, -2.4f), "01_front");
        Shot(cam, focus, new Vector3(2.4f, 0f, 0f), "02_side");
        Shot(cam, focus, new Vector3(0f, 0f, 2.4f), "03_back");
        Shot(cam, focus, new Vector3(1.7f, 0f, -1.7f), "04_three_quarter");

        // крупный план шеи
        Vector3 neckFocus = chest != null && head != null
            ? (chest.position + head.position) * 0.5f : focus;
        Shot(cam, neckFocus, new Vector3(0.85f, 0f, 0f), "05_side_closeup", 1.1f);
        Shot(cam, neckFocus, new Vector3(0f, 0f, -0.85f), "06_front_closeup", 1.1f);

        Line("");
        Line("=== ЗАМЕР ГЕОМЕТРИИ ===");
        var pel = rig.pelvis;
        var sp = Find(rig, "Spine"); var nk = Find(rig, "Neck");
        Line($"  таз X={pel.position.x:F3}  грудь X={(chest != null ? chest.position.x : 0f):F3}  " +
             $"шея X={(nk != null ? nk.position.x : 0f):F3}  голова X={(head != null ? head.position.x : 0f):F3}");
        Line($"  сдвиг головы вбок: {((head != null ? head.position.x : 0f) - pel.position.x) * 100:F1} см");
        Line($"  высота головы над тазом: {((head != null ? head.position.y : 0f) - pel.position.y) * 100:F1} см");

        Line("");
        Line("=== ТОЛЧОК: ДЕРЖИТ ЛИ ШЕЯ ===");
        var crb = chest != null ? chest.GetComponent<Rigidbody>() : null;
        if (crb != null)
        {
            for (int i = 0; i < 15; i++)
            {
                crb.AddForce(Vector3.forward * 120f, ForceMode.Force);
                cord.Think(1f / 60f); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); body.Step(1f / 60f);
            }
            for (int i = 0; i < 90; i++) { cord.Think(1f / 60f); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); body.Step(1f / 60f); }
            Line($"  после толчка 120 Н: голова X={(head != null ? head.position.x : 0f):F3} " +
                 $"сдвиг {((head != null ? head.position.x : 0f) - pel.position.x) * 100:F1} см");
            Shot(cam, focus, new Vector3(2.4f, 0f, 0f), "07_side_after_push");
            Shot(cam, focus, new Vector3(0f, 0f, -2.4f), "08_front_after_push");
        }

        Line("");
        Line($"  PNG сохранены в {OutDir}");

        Finish();
    }

    static void Shot(Camera cam, Vector3 focus, Vector3 offset, string name, float dist = 1f)
    {
        var pos = focus + offset.normalized * (offset.magnitude * dist);
        cam.transform.position = pos;
        cam.transform.LookAt(focus);

        const int W = 900, H = 900;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;

        string path = Path.Combine(OutDir, name + ".png");
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);

        Line($"  {name}.png  камера {pos.x:F2},{pos.y:F2},{pos.z:F2}");
    }

    static Transform Find(RagdollRig rig, string name)
    {
        foreach (var b in rig.bones) if (b != null && b.name == name) return b;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}