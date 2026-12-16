using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Рендерит bind-позу модели без каких-либо аниматоров.
/// Просто смотрит, какая поза лежит в FBX.
/// </summary>
public static class BindView
{
    const string Fbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Показать bind-позу")]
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
        if (prefab == null) { Debug.LogError("[Bind] нет модели"); return; }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        // никакой анимации
        foreach (var a in go.GetComponentsInChildren<Animator>(true))
        {
            a.runtimeAnimatorController = null;
            a.enabled = false;
        }

        var rs = go.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        go.transform.localScale *= 1.75f / b.size.y;
        Physics.SyncTransforms();

        rs = go.GetComponentsInChildren<Renderer>();
        b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0f, -b.min.y, 0f);
        Physics.SyncTransforms();

        Debug.Log($"[Bind] рост={b.size.y:F2}, костей={go.GetComponentsInChildren<Transform>().Length}");

        Shoot(OutDir + "/BIND_front.png", new Vector3(0f, 1.0f, 3.9f));
        Shoot(OutDir + "/BIND_back.png", new Vector3(0f, 1.0f, -3.9f));
        Shoot(OutDir + "/BIND_side.png", new Vector3(3.9f, 1.0f, 0f));

        Debug.Log("[Bind] готово");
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
        Debug.Log($"[Bind] {path}");

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
    }
}
