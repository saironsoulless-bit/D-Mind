using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТАВИТ РЯДОМ T-Pose.fbx И GLB (Zero-поза).
///
/// Оригиналы, без конвертаций:
///   • Model\T-Pose.fbx — человеческий скелет, 102 кости
///   • Animations\roxanne_wolf...glb — родной игровой риг, 157 узлов
///
/// Считает: сколько костей общих, что есть только в FBX, что только в GLB.
/// Рендерит обе для визуального сравнения.
/// </summary>
public static class SkeletonDiff
{
    const string Fbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string Glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string ScenePath = "Assets/Scenes/Stage02_Compare.unity";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Сравнить T-Pose и GLB")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.25f;
        sunGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Floor";
        floor.transform.localScale = Vector3.one * 10f;
        var fm = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        fm.color = new Color(0.2f, 0.22f, 0.25f);
        floor.GetComponent<Renderer>().sharedMaterial = fm;

        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Glb);
        if (fbxPrefab == null || glbPrefab == null)
        { Debug.LogError($"[SD] нет префаба: fbx={fbxPrefab != null} glb={glbPrefab != null}"); return; }

        var fbx = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
        fbx.name = "FBX_body";
        fbx.transform.position = new Vector3(-1.0f, 0f, 0f);
        foreach (var a in fbx.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }

        var glb = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
        glb.name = "GLB_body";
        glb.transform.position = new Vector3(1.0f, 0f, 0f);
        foreach (var a in glb.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }

        Physics.SyncTransforms();

        // выравнивание по росту
        float hF = Height(fbx), hG = Height(glb);
        if (hF > 0.01f) fbx.transform.localScale *= 1.75f / hF;
        if (hG > 0.01f) glb.transform.localScale *= 1.75f / hG;
        Physics.SyncTransforms();
        fbx.transform.position += new Vector3(0f, -MinY(fbx), 0f);
        glb.transform.position += new Vector3(0f, -MinY(glb), 0f);
        Physics.SyncTransforms();

        // ---- сравнение костей ----
        var sb = new StringBuilder();
        sb.AppendLine("=== T-Pose.fbx vs GLB ===");

        var fbxBones = fbx.GetComponentsInChildren<Transform>()
                          .Where(t => t != fbx.transform).ToList();
        var glbBones = glb.GetComponentsInChildren<Transform>()
                          .Where(t => t != glb.transform).ToList();

        sb.AppendLine($"костей: FBX={fbxBones.Count}, GLB={glbBones.Count}");

        // нормализованные имена: убираем индексы GLB и пробелы FBX
        var fbxNorm = fbxBones.GroupBy(t => Norm(t.name)).ToDictionary(g => g.Key, g => g.First());
        var glbNorm = glbBones.GroupBy(t => Norm(t.name)).ToDictionary(g => g.Key, g => g.First());

        var common = fbxNorm.Keys.Intersect(glbNorm.Keys).ToList();
        var fbxOnly = fbxNorm.Keys.Except(glbNorm.Keys).ToList();
        var glbOnly = glbNorm.Keys.Except(fbxNorm.Keys).ToList();

        sb.AppendLine($"общих по имени: {common.Count}");
        sb.AppendLine($"только в FBX:   {fbxOnly.Count}");
        sb.AppendLine($"только в GLB:   {glbOnly.Count}");

        sb.AppendLine();
        sb.AppendLine("--- ТОЛЬКО В FBX (чего нет в игре) ---");
        foreach (var n in fbxOnly.OrderBy(x => x)) sb.AppendLine($"    {n}");

        sb.AppendLine();
        sb.AppendLine("--- ТОЛЬКО В GLB (надо добавить в скелет) ---");
        foreach (var n in glbOnly.OrderBy(x => x)) sb.AppendLine($"    {n}");

        sb.AppendLine();
        sb.AppendLine("--- ОБЩИЕ ---");
        foreach (var n in common.OrderBy(x => x)) sb.AppendLine($"    {n}");

        Debug.Log(sb.ToString());

        // ---- рендер ----
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        Render(OutDir + "/COMPARE_front.png", new Vector3(0f, 1.1f, 5.2f), new Vector3(0f, 0.9f, 0f));
        Render(OutDir + "/COMPARE_side.png", new Vector3(5.2f, 1.1f, 0f), new Vector3(0f, 0.9f, 0f));
        Debug.Log("[SD] готово");
    }

    static string Norm(string n)
    {
        string s = n;
        int i = s.IndexOf("_jnt", System.StringComparison.Ordinal);
        if (i >= 0) s = s.Substring(0, i);
        s = s.Replace(" ", "").Replace("_", "").ToLowerInvariant();
        s = s.Replace("left", "l").Replace("right", "r");
        return s;
    }

    static float Height(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 0f;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b.size.y;
    }

    static float MinY(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 0f;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b.min.y;
    }

    static void Render(string path, Vector3 pos, Vector3 look)
    {
        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 42f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.11f, 0.12f, 0.15f);
        camGo.transform.position = pos;
        camGo.transform.LookAt(look);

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
        Debug.Log($"[SD] {path}");

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
    }
}
