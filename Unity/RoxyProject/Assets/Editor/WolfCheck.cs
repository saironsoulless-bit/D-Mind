using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Проверка переноса: слева источник с оригинальным волчьим клипом,
/// справа FBX-мастер с запечённым клипом. Позы должны совпасть.
/// </summary>
public static class WolfCheck
{
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Проверить перенос волчьих")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.3f;
        sunGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

        // ---- источник ----
        var srcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Roxy/Model/Roxy_Game_Textured.fbx");
        var src = (GameObject)PrefabUtility.InstantiatePrefab(srcPrefab);
        src.transform.position = new Vector3(-1.05f, 0f, 0f);
        src.transform.rotation = Quaternion.identity;

        var srcClip = AssetDatabase.LoadAllAssetsAtPath(
                "Assets/Roxy/Model/Roxy_Game_Textured.fbx")
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview")
                              && c.name.ToLowerInvariant().Contains("roxy_idle_loop"));

        // ---- FBX-мастер ----
        var masterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Roxy/Model/T-Pose.fbx");
        var master = (GameObject)PrefabUtility.InstantiatePrefab(masterPrefab);
        master.transform.position = new Vector3(1.05f, 0f, 0f);
        master.transform.rotation = Quaternion.identity;

        var bakedClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            "Assets/Roxy/Animations/WolfBaked/W_Roxy_Idle_LOOP.anim");

        Debug.Log($"[WolfCheck] srcClip={(srcClip != null ? srcClip.name : "НЕТ")} " +
                  $"baked={(bakedClip != null ? bakedClip.name : "НЕТ")}");

        // размеры
        Fit(src, 1.75f);
        Fit(master, 1.75f);

        // сэмплируем кадр 0
        if (srcClip != null) srcClip.SampleAnimation(src, 0f);
        if (bakedClip != null) bakedClip.SampleAnimation(master, 0f);

        // печать позиций ключевых костей
        LogBones(src, "ИСТОЧНИК");
        LogBones(master, "FBX-МАСТЕР");

        Shoot(OutDir + "/WOLFCHECK_front.png", new Vector3(0f, 1.05f, 4.8f), true);
        Shoot(OutDir + "/WOLFCHECK_back.png", new Vector3(0f, 1.05f, -4.8f), true);

        Debug.Log("[WolfCheck] готово");
    }

    static void LogBones(GameObject go, string label)
    {
        Debug.Log($"--- {label} ---");
        string[] keys = { "Head", "Left Foot", "Right Foot", "Left Hand", "Right Hand",
                          "Tail 1", "Tail 3", "Hips", "Chest" };
        foreach (var k in keys)
        {
            var t = go.GetComponentsInChildren<Transform>()
                .FirstOrDefault(x => x.name.Equals(k, System.StringComparison.OrdinalIgnoreCase));
            if (t == null) continue;
            var p = t.position;
            Debug.Log($"  {k,-14} ({p.x:F2}, {p.y:F2}, {p.z:F2})");
        }
    }

    static void Fit(GameObject go, float height)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        if (b.size.y < 1e-4f) return;

        go.transform.localScale *= height / b.size.y;
        Physics.SyncTransforms();

        rs = go.GetComponentsInChildren<Renderer>();
        b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0f, -b.min.y, 0f);
        Physics.SyncTransforms();
    }

    static void Shoot(string path, Vector3 camPos, bool both)
    {
        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 40f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
        camGo.transform.position = camPos;
        camGo.transform.LookAt(new Vector3(0f, 0.95f, 0f));

        const int W = 1500, H = 1000;
        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        File.WriteAllBytes(path, tex.EncodeToPNG());
        Debug.Log($"[WolfCheck] {path}");

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
    }
}
