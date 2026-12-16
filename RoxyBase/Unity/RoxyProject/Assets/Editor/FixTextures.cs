using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ТЕКСТУРЫ НА МАСТЕР-МЕШ.
///
/// У T-Pose.fbx три сабмеша: EmissiveEye, Hair, Body.
/// В GLB те же материалы уже с текстурами. Сопоставляем по имени
/// материала и переносим текстуру на меш FBX.
/// </summary>
public static class FixTextures
{
    const string Fbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string Glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Починить текстуры")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);

        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Glb);
        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        if (glbPrefab == null || fbxPrefab == null) { Debug.LogError("[Tex] нет префабов"); return; }

        // ---- материалы GLB: имя -> текстура ----
        var glbTex = new Dictionary<string, Texture>();
        var glb = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
        try
        {
            foreach (var smr in glb.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (var m in smr.sharedMaterials)
                {
                    if (m == null) continue;
                    string key = Norm(m.name);
                    if (!glbTex.ContainsKey(key) && m.mainTexture != null)
                        glbTex[key] = m.mainTexture;
                }
        }
        finally { Object.DestroyImmediate(glb); }

        Debug.Log("[Tex] материалы GLB: " +
                  string.Join(", ", glbTex.Select(kv => kv.Key + "=" +
                      (kv.Value != null ? kv.Value.name : "нет"))));

        // ---- применяем к мешу FBX ----
        var fbx = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
        try
        {
            fbx.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var a in fbx.GetComponentsInChildren<Animator>(true))
            { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }
            Physics.SyncTransforms();

            int applied = 0;
            foreach (var smr in fbx.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mats = smr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string key = Norm(mats[i].name);
                    if (!glbTex.TryGetValue(key, out var tex)) continue;

                    var nm = new Material(Shader.Find("Universal Render Pipeline/Lit")
                                          ?? Shader.Find("Standard"));
                    nm.name = key;
                    nm.mainTexture = tex;
                    nm.color = Color.white;
                    mats[i] = nm;
                    applied++;
                    Debug.Log($"[Tex] {smr.name}[{i}] {key} <- {tex.name}");
                }
                smr.sharedMaterials = mats;
            }
            Debug.Log($"[Tex] применено материалов: {applied}");

            var rs = fbx.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            fbx.transform.localScale *= 1.75f / b.size.y;
            Physics.SyncTransforms();
            rs = fbx.GetComponentsInChildren<Renderer>();
            b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            fbx.transform.position += new Vector3(0f, -b.min.y, 0f);
            Physics.SyncTransforms();

            Render(OutDir + "/TEX_fbx_front.png", new Vector3(0f, 1.0f, 3.6f), new Vector3(0f, 0.95f, 0f));
            Render(OutDir + "/TEX_fbx_head.png", new Vector3(0.4f, 1.62f, 1.1f), new Vector3(0f, 1.5f, 0f));
        }
        finally { Object.DestroyImmediate(fbx); }
    }

    static string Norm(string n)
    {
        string s = n;
        int d = s.IndexOf('.');
        if (d > 0) s = s.Substring(0, d);
        return s.Replace(" ", "").Replace("_", "").ToLowerInvariant();
    }

    static void Render(string path, Vector3 pos, Vector3 look)
    {
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.3f;
        sunGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 38f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
        camGo.transform.position = pos;
        camGo.transform.LookAt(look);

        const int W = 1000, H = 1100;
        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Debug.Log($"[Tex] {path}");
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(sunGo);
    }
}
