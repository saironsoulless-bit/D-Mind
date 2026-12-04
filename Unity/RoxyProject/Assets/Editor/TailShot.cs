using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// КРУПНЫЙ ПЛАН ХВОСТА: оригинал против нашего клипа.
/// Слева — GLB в Idle, справа — мастер с нашим W_Roxy_Idle_LOOP.
/// </summary>
public static class TailShot
{
    const string Glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string Fbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string Out = "C:/SAIRON/Roxy/Docs/screens/TAIL_compare.png";

    [MenuItem("Roxy/Крупный план хвоста")]
    public static void Run()
    {
        var src = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>(Glb));
        var tgt = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
        src.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        tgt.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        foreach (var a in src.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.enabled = false; }
        foreach (var a in tgt.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }

        var glbMap = Index(src);
        var fbxMap = Index(tgt);
        float hF = H(tgt), hG = H(src);
        float k = (hF > 0.01f && hG > 0.01f) ? hF / hG : 1f;

        // порт
        var f2g = new System.Collections.Generic.Dictionary<Transform, Transform>();
        foreach (var kv in RoxyBoneMap.FbxToGlb)
            if (fbxMap.TryGetValue(kv.Key, out var f) && glbMap.TryGetValue(kv.Value, out var g)) f2g[f] = g;
        var g2f = new System.Collections.Generic.Dictionary<Transform, Transform>();
        foreach (var kv in f2g) if (!g2f.ContainsKey(kv.Value)) g2f[kv.Value] = kv.Key;

        foreach (var kv in RoxyBoneMap.GlbExtraBones)
        {
            if (!glbMap.TryGetValue(kv.Key, out var g)) continue;
            if (fbxMap.ContainsKey(kv.Key)) continue;
            Transform aG = g.parent, aF = null;
            while (aG != null) { if (g2f.TryGetValue(aG, out var fnd)) { aF = fnd; break; } aG = aG.parent; }
            if (aF == null) continue;
            Vector3 off = (g.position - aG.position) * k;
            var bone = new GameObject(kv.Key);
            bone.transform.SetParent(aF, false);
            bone.transform.position = aF.position + off;
            bone.transform.rotation = aF.rotation;
        }
        Physics.SyncTransforms();

        // перевес кончика
        fbxMap = Index(tgt);
        if (fbxMap.TryGetValue("TailEND_jnt_085_128", out var te) && fbxMap.TryGetValue("Tail 5_end", out var t5e))
        {
            Vector3 wp = t5e.position;
            t5e.SetParent(te, true);
            t5e.position = wp;
            Physics.SyncTransforms();
        }

        var sc = AssetDatabase.LoadAllAssetsAtPath(Glb).OfType<AnimationClip>()
            .FirstOrDefault(c => c.name.ToLowerInvariant().Contains("roxy_idle_loop"));
        var tc = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            "Assets/Roxy/Animations/WolfMaster/W_Roxy_Idle_LOOP.anim");
        if (sc != null) sc.SampleAnimation(src, 0f);
        if (tc != null) tc.SampleAnimation(tgt, 0f);
        Physics.SyncTransforms();

        src.transform.position = new Vector3(-0.9f, 0f, 0f);
        tgt.transform.position = new Vector3(0.9f, 0f, 0f);
        Physics.SyncTransforms();

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.4f;
        sunGo.transform.rotation = Quaternion.Euler(35f, 150f, 0f);

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 50f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.11f, 0.14f);
        camGo.transform.position = new Vector3(0f, 0.85f, -2.6f);
        camGo.transform.LookAt(new Vector3(0f, 0.75f, -0.35f));

        const int W = 1500, H2 = 1000;
        var rt = new RenderTexture(W, H2, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H2, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H2), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Out, tex.EncodeToPNG());
        Debug.Log($"[TS] {Out}");

        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(sunGo);
        Object.DestroyImmediate(src);
        Object.DestroyImmediate(tgt);
    }

    static float H(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 0f;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b.size.y;
    }

    static System.Collections.Generic.Dictionary<string, Transform> Index(GameObject g)
    {
        var d = new System.Collections.Generic.Dictionary<string, Transform>();
        foreach (var t in g.GetComponentsInChildren<Transform>())
            if (t != g.transform && !d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }
}
