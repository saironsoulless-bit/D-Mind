using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Проверяет гипотезу: настоящая bind-поза получается ТОЛЬКО если после
/// отключения Animator вызвать Rebind(). Без Rebind кости остаются
/// в позе последнего проигранного клипа — это и выглядело как «сломанный rest».
/// </summary>
public static class RebindTest
{
    const string Fbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Тест Rebind")]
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

        // ВАРИАНТ А: просто отключить аниматор (как я делал раньше)
        var a = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        a.transform.position = new Vector3(-1.1f, 0f, 0f);
        a.transform.rotation = Quaternion.identity;
        var animA = a.GetComponentInChildren<Animator>();
        if (animA != null) { animA.enabled = false; }   // БЕЗ Rebind
        else { animA = a.AddComponent<Animator>(); animA.enabled = false; }
        Fit(a);

        // ВАРИАНТ Б: отключить + Rebind (как клавиша R в Stage 04)
        var b = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        b.transform.position = new Vector3(1.1f, 0f, 0f);
        b.transform.rotation = Quaternion.identity;
        var animB = b.GetComponentInChildren<Animator>();
        if (animB == null) animB = b.AddComponent<Animator>();
        animB.enabled = false;
        animB.Rebind();                                  // С Rebind
        Fit(b);

        Debug.Log("[RebindTest] А = без Rebind, Б = с Rebind");

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 40f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
        camGo.transform.position = new Vector3(0f, 1.05f, 4.8f);
        camGo.transform.LookAt(new Vector3(0f, 0.95f, 0f));

        Shoot(cam, OutDir + "/REBINDTEST_front.png");

        camGo.transform.position = new Vector3(0f, 1.05f, -4.8f);
        camGo.transform.LookAt(new Vector3(0f, 0.95f, 0f));
        Shoot(cam, OutDir + "/REBINDTEST_back.png");

        Debug.Log("[RebindTest] готово");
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

    static void Shoot(Camera cam, string path)
    {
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
        Debug.Log($"[RebindTest] {path}");

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
    }
}
