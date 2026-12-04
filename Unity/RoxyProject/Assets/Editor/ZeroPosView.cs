using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Рендерит клип Roxy_ZeroPos — эtaлонную нулевую позу модели.
/// Сравниваем её с текущей bind-позой.
/// </summary>
public static class ZeroPosView
{
    const string Fbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Показать ZeroPos")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.25f;
        sunGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var clips = AssetDatabase.LoadAllAssetsAtPath(Fbx)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview"))
            .ToList();

        var zero = clips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("zeropos"));
        if (zero == null)
        {
            Debug.LogError("[Zero] клип ZeroPos не найден");
            foreach (var c in clips.Take(5)) Debug.Log("   " + c.name);
            return;
        }

        Debug.Log($"[Zero] найден: {zero.name} ({zero.length:F2}s)");

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        foreach (var a in go.GetComponentsInChildren<Animator>(true))
        {
            a.runtimeAnimatorController = null;
            a.enabled = false;
        }

        Fit(go);

        // сэмплируем нулевую позу
        zero.SampleAnimation(go, 0f);

        // печатаем ключевые кости
        foreach (var n in new[] { "Root_jnt_03_8", "Spine_jnt_04_9", "Neck_jnt_06_11",
                                  "Head_jnt_07_12", "TailBase_jnt_079_122",
                                  "HairB_jnt_028_45", "L_IndexA_jnt_043_65",
                                  "L_Ankle_jnt_068_104" })
        {
            var t = go.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == n);
            if (t == null) continue;
            var q = t.localRotation;
            Debug.Log($"  {n,-26} rot=({q.x:F3},{q.y:F3},{q.z:F3},{q.w:F3})");
        }

        Shoot(OutDir + "/ZERO_front.png", new Vector3(0f, 1.0f, 3.9f));
        Shoot(OutDir + "/ZERO_back.png", new Vector3(0f, 1.0f, -3.9f));
        Shoot(OutDir + "/ZERO_side.png", new Vector3(3.9f, 1.0f, 0f));

        Debug.Log("[Zero] готово");
    }

    static void Fit(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        if (b.size.y < 1e-4f) return;

        go.transform.localScale *= 1.75f / b.size.y;
        Physics.SyncTransforms();

        rs = go.GetComponentsInChildren<Renderer>();
        b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0f, -b.min.y, 0f);
        Physics.SyncTransforms();
    }

    static void Shoot(string path, Vector3 camPos)
    {
        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 40f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
        camGo.transform.position = camPos;
        camGo.transform.LookAt(new Vector3(0f, 0.95f, 0f));

        const int W = 1000, H = 1000;
        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        File.WriteAllBytes(path, tex.EncodeToPNG());
        Debug.Log($"[Zero] {path}");

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
    }
}
