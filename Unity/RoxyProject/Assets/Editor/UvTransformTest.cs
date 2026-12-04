using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Проверяет гипотезу: UV меша FBX не «чужие», а с другим преобразованием
/// (отражение/сдвиг/масштаб). Перебираем варианты через
/// mainTextureScale / mainTextureOffset и смотрим, где тело окрасится верно.
/// </summary>
public static class UvTransformTest
{
    const string Fbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string Glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Перебор UV-преобразований")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);

        // текстуры из GLB
        var glb = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>(Glb));
        var tex = new Dictionary<string, Texture>();
        foreach (var s in glb.GetComponentsInChildren<SkinnedMeshRenderer>())
            foreach (var m in s.sharedMaterials)
                if (m != null && m.mainTexture != null) tex[Norm(m.name)] = m.mainTexture;
        Object.DestroyImmediate(glb);

        var body = tex["matroxybody"];
        var hair = tex["miroxyhair"];
        var eye = tex["matemissiveeyeroxy"];
        Debug.Log($"[UVT] body={body.name} {body.width}x{body.height}");

        // варианты преобразования для ТЕЛА
        var variants = new (string name, Vector2 t, Vector2 o)[]
        {
            ("as_is",      new Vector2(1, 1),   new Vector2(0, 0)),
            ("flipV",      new Vector2(1, -1),  new Vector2(0, 1)),
            ("flipU",      new Vector2(-1, 1),  new Vector2(1, 0)),
            ("flipUV",     new Vector2(-1, -1), new Vector2(1, 1)),
            ("swap",       new Vector2(1, 1),   new Vector2(0, 0)),   // отдельно: не трогаем
            ("rot180",     new Vector2(-1, -1), new Vector2(1, 1)),
        };

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        int idx = 0;

        foreach (var v in variants)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var a in go.GetComponentsInChildren<Animator>(true))
            { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }
            Physics.SyncTransforms();

            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mats = smr.sharedMaterials;
                var nm = new Material[mats.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    string k = mats[i] != null ? Norm(mats[i].name) : "";
                    var m = new Material(Shader.Find("Universal Render Pipeline/Lit")
                                          ?? Shader.Find("Standard"));
                    m.color = Color.white;
                    if (k.Contains("hair")) { m.mainTexture = hair; }
                    else if (k.Contains("eye") || k.Contains("emissive")) { m.mainTexture = eye; }
                    else
                    {
                        m.mainTexture = body;
                        m.mainTextureScale = v.t;
                        m.mainTextureOffset = v.o;
                        // для URP
                        m.SetTextureScale("_BaseMap", v.t);
                        m.SetTextureOffset("_BaseMap", v.o);
                    }
                    nm[i] = m;
                }
                smr.sharedMaterials = nm;
            }

            var rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            go.transform.localScale *= 1.5f / b.size.y;
            Physics.SyncTransforms();
            rs = go.GetComponentsInChildren<Renderer>();
            b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            go.transform.position += new Vector3(0f, -b.min.y, 0f);

            Shot($"{OutDir}/UVT_{idx}_{v.name}.png");
            Object.DestroyImmediate(go);
            idx++;
        }
        Debug.Log("[UVT] готово");
    }

    static string Norm(string n)
    {
        string s = n; int d = s.IndexOf('.');
        if (d > 0) s = s.Substring(0, d);
        return s.Replace(" ", "").Replace("_", "").ToLowerInvariant();
    }

    static void Shot(string path)
    {
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.4f;
        sunGo.transform.rotation = Quaternion.Euler(40f, -25f, 0f);

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 34f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
        camGo.transform.position = new Vector3(0f, 0.95f, 2.6f);
        camGo.transform.LookAt(new Vector3(0f, 0.9f, 0f));

        const int W = 700, H = 900;
        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var t = new Texture2D(W, H, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        t.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, t.EncodeToPNG());
        Debug.Log($"[UVT] {path}");
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(t);
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(sunGo);
    }
}
