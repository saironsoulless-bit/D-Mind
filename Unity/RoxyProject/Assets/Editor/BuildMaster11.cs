using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СБОРКА МАСТЕР-СКЕЛЕТА, ВЕРСИЯ 2.
///
/// Доп. кости ставятся ОТНОСИТЕЛЬНО ближайшей сопоставленной кости:
///   offset = glbBone.position - nearestMappedGlbAncestor.position
///   newPos = mappedFbxAncestor.position + offset * (ростFBX / ростGLB)
///
/// Так уши садятся на уши, хвост на хвост, а не висят в воздухе.
/// </summary>
public static class BuildMaster11
{
    const string Fbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string Glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string ScenePath = "Assets/Scenes/Stage10_Master.unity";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Собрать мастер-скелет 11")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.25f;
        sunGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Glb);
        if (fbxPrefab == null || glbPrefab == null) { Debug.LogError("[M11] нет префабов"); return; }

        var fbx = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
        fbx.name = "ROXY_MASTER";
        fbx.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var a in fbx.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }

        var glb = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
        glb.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var a in glb.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }

        // ВАЖНО: GLB остаётся в bind-позе (это T, как и у FBX).
        // Zero-поза — присед, снимать смещения с неё нельзя:
        // они несравнимы с T-позой FBX.
        Physics.SyncTransforms();
        Debug.Log("[M11] GLB в bind-позе (T)");

        var sb = new StringBuilder();
        var fbxMap = Index(fbx);
        var glbMap = Index(glb);

        float hF = H(fbx), hG = H(glb);
        float scale = (hF > 0.01f && hG > 0.01f) ? hF / hG : 1f;
        sb.AppendLine("=== МАСТЕР-СКЕЛЕТ 11 ===");
        sb.AppendLine($"рост FBX={hF:F3} GLB={hG:F3} масштаб={scale:F4}");

        // ---- сопоставленные пары ----
        var pairFbxToGlb = new Dictionary<Transform, Transform>();   // fbxT -> glbT
        var mappedGlb = new HashSet<Transform>();
        foreach (var kv in RoxyBoneMap.FbxToGlb)
        {
            if (!fbxMap.TryGetValue(kv.Key, out var f)) continue;
            if (!glbMap.TryGetValue(kv.Value, out var g)) continue;
            pairFbxToGlb[f] = g;
            mappedGlb.Add(g);
        }
        // обратный маппинг: одна GLB-кость может соответствовать нескольким
        // именам FBX, поэтому строим вручную и пропускаем дубликаты
        var glbToFbx = new Dictionary<Transform, Transform>();
        foreach (var kv in pairFbxToGlb)
            if (!glbToFbx.ContainsKey(kv.Value)) glbToFbx[kv.Value] = kv.Key;
        sb.AppendLine($"сопоставленных пар: {pairFbxToGlb.Count}");

        // ---- порт доп. костей относительно ближайшего предка ----
        var created = new Dictionary<string, Transform>();   // имя GLB -> новая кость
        int ported = 0, missing = 0;

        foreach (var kv in RoxyBoneMap.GlbExtraBones)
        {
            string glbName = kv.Key;
            if (!glbMap.TryGetValue(glbName, out var g)) { missing++; continue; }
            if (created.ContainsKey(glbName)) continue;

            // ближайший сопоставленный предок
            Transform anchorGlb = g.parent;
            Transform anchorFbx = null;
            while (anchorGlb != null)
            {
                if (glbToFbx.TryGetValue(anchorGlb, out var af)) { anchorFbx = af; break; }
                anchorGlb = anchorGlb.parent;
            }
            if (anchorFbx == null) { missing++; continue; }

            Vector3 offset = (g.position - anchorGlb.position) * scale;
            var bone = new GameObject(glbName);
            bone.transform.SetParent(anchorFbx, false);
            bone.transform.position = anchorFbx.position + offset;
            bone.transform.rotation = anchorFbx.rotation;
            created[glbName] = bone.transform;
            ported++;
        }

        Physics.SyncTransforms();
        int total = fbx.GetComponentsInChildren<Transform>().Length;
        sb.AppendLine($"доп. костей перенесено: {ported}, не найдено: {missing}");
        sb.AppendLine($"итого трансформов: {total}");

        var bones = fbx.GetComponentsInChildren<Transform>().Where(t => t != fbx.transform).ToList();
        sb.AppendLine();
        sb.AppendLine("--- СОСТАВ ---");
        foreach (var g2 in bones.GroupBy(b => Cat(b.name)).OrderByDescending(x => x.Count()))
            sb.AppendLine($"  {g2.Key,-14} {g2.Count(),3}");

        Debug.Log(sb.ToString());

        // ---- удаляем источник и ставим маячки ----
        Object.DestroyImmediate(glb);

        var born = fbx.GetComponentsInChildren<Transform>().Where(t => t != fbx.transform).ToList();
        foreach (var b in born) MakeMarker(b.position, ColorOf(b.name));
        Debug.Log($"[M11] маячков: {born.Count}");

        Render(OutDir + "/MASTER11_front.png", new Vector3(0f, 1.0f, 4.2f), new Vector3(0f, 0.95f, 0f));
        Render(OutDir + "/MASTER11_back.png", new Vector3(0f, 1.0f, -4.2f), new Vector3(0f, 0.95f, 0f));
        Render(OutDir + "/MASTER11_side.png", new Vector3(4.2f, 1.0f, 0f), new Vector3(0f, 0.95f, 0f));
        Render(OutDir + "/MASTER11_head.png", new Vector3(0.5f, 1.65f, 1.2f), new Vector3(0f, 1.5f, 0f));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[M11] готово");
    }

    static string Cat(string n)
    {
        string s = n.ToLowerInvariant();
        if (s.Contains("tail")) return "хвост";
        if (s.Contains("hair")) return "волосы";
        if (s.Contains("ear")) return "уши";
        if (s.Contains("jaw")) return "челюсть";
        if (s.Contains("eye")) return "глаза";
        if (s.Contains("jiggle")) return "jiggle";
        if (s.Contains("pad")) return "наплечники";
        if (s.EndsWith("_end")) return "end";
        return "тело";
    }

    static Color ColorOf(string n)
    {
        string s = n.ToLowerInvariant();
        if (s.Contains("hair")) return new Color(0.3f, 0.5f, 1f);
        if (s.Contains("tail")) return new Color(0.2f, 1f, 0.3f);
        if (s.Contains("ear")) return new Color(1f, 0.6f, 0.1f);
        if (s.Contains("jaw")) return new Color(1f, 0.2f, 0.8f);
        if (s.Contains("eye")) return new Color(0.2f, 0.9f, 1f);
        if (s.Contains("jiggle")) return new Color(1f, 0.35f, 0.35f);
        if (s.Contains("pad")) return new Color(0.9f, 0.2f, 0.2f);
        return Color.white;
    }

    static void MakeMarker(Vector3 pos, Color c)
    {
        var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        s.name = "marker";
        s.transform.position = pos;
        s.transform.localScale = Vector3.one * 0.028f;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        mat.color = c;
        mat.SetColor("_BaseColor", c);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", c * 0.7f);
        s.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(s.GetComponent<Collider>());
    }

    static float H(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 0f;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b.size.y;
    }

    static Dictionary<string, Transform> Index(GameObject g)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in g.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }

    static void Render(string path, Vector3 pos, Vector3 look)
    {
        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 38f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.08f, 0.09f, 0.11f);
        camGo.transform.position = pos;
        camGo.transform.LookAt(look);

        const int W = 1000, H2 = 1100;
        var rt = new RenderTexture(W, H2, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H2, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H2), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Debug.Log($"[M11] {path}");
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
    }
}
