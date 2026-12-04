using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Проверяет все 6 перестановок трёх текстур по трём сабмешам T-Pose.fbx.
/// Если UV совпадают, ровно одна перестановка даст нормальную картинку.
/// </summary>
public static class TexPermute
{
    const string Fbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string Glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Перебор текстур")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);

        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Glb);
        var glb = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
        var tex = new Dictionary<string, Texture>();
        foreach (var smr in glb.GetComponentsInChildren<SkinnedMeshRenderer>())
            foreach (var m in smr.sharedMaterials)
                if (m != null && m.mainTexture != null)
                    tex[Norm(m.name)] = m.mainTexture;
        Object.DestroyImmediate(glb);

        Debug.Log("[TP] текстуры: " + string.Join(", ", tex.Keys));

        var names = new List<string> { "matroxybody", "miroxyhair", "matemissiveeyeroxy" };
        names = names.Where(n => tex.ContainsKey(n)).ToList();
        if (names.Count < 3) { Debug.LogError("[TP] не все текстуры найдены"); return; }

        var perms = new List<List<string>>();
        Permute(names, 0, perms);
        Debug.Log($"[TP] перестановок: {perms.Count}");

        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        int idx = 0;

        foreach (var perm in perms)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var a in go.GetComponentsInChildren<Animator>(true))
            { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }
            Physics.SyncTransforms();

            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mats = new Material[smr.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    var nm = new Material(Shader.Find("Universal Render Pipeline/Lit")
                                          ?? Shader.Find("Standard"));
                    nm.mainTexture = tex[perm[i % perm.Count]];
                    nm.color = Color.white;
                    mats[i] = nm;
                }
                smr.sharedMaterials = mats;
            }

            var rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            go.transform.localScale *= 1.4f / b.size.y;
            Physics.SyncTransforms();
            rs = go.GetComponentsInChildren<Renderer>();
            b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            go.transform.position += new Vector3(0f, -b.min.y, 0f) + new Vector3(idx * 1.1f, 0f, 0f);

            Render($"{OutDir}/PERM_{idx}_{string.Join("-", perm.Select(p => p.Substring(0, 3)))}.png",
                   new Vector3(idx * 1.1f, 0.9f, 2.2f), new Vector3(idx * 1.1f, 0.85f, 0f));

            Object.DestroyImmediate(go);
            idx++;
        }
        Debug.Log("[TP] готово");
    }

    static void Permute(List<string> src, int k, List<List<string>> outp)
    {
        if (k == src.Count) { outp.Add(new List<string>(src)); return; }
        for (int i = k; i < src.Count; i++)
        {
            (src[k], src[i]) = (src[i], src[k]);
            Permute(src, k + 1, outp);
            (src[k], src[i]) = (src[i], src[k]);
        }
    }

    static string Norm(string n)
    {
        string s = n; int d = s.IndexOf('.');
        if (d > 0) s = s.Substring(0, d);
        return s.Replace(" ", "").Replace("_", "").ToLowerInvariant();
    }

    static void Render(string path, Vector3 pos, Vector3 look)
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
        camGo.transform.position = pos;
        camGo.transform.LookAt(look);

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
        Debug.Log($"[TP] {path}");
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(t);
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(sunGo);
    }
}
