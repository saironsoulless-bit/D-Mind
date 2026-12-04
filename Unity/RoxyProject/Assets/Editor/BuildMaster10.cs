using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СБОРКА МАСТЕР-СКЕЛЕТА ИЗ ОРИГИНАЛОВ.
///
///   • Model\T-Pose.fbx — база, 101 кость, Humanoid, Mixamo нативно
///   • Animations\roxanne_wolf...glb — 59 доп. костей (хвост-хвосты,
///     jiggle, глаза, веки, наплечники) по таблице GlbExtraBones
///
/// Результат — скелет на ~160 костей, с маячками по группам.
/// </summary>
public static class BuildMaster10
{
    const string Fbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string Glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string ScenePath = "Assets/Scenes/Stage10_Master.unity";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Собрать мастер-скелет 10")]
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
        if (fbxPrefab == null || glbPrefab == null) { Debug.LogError("[M10] нет префабов"); return; }

        var fbx = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
        fbx.name = "ROXY_MASTER";
        fbx.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var a in fbx.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }

        var glb = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
        glb.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var a in glb.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }

        Physics.SyncTransforms();

        var sb = new StringBuilder();
        sb.AppendLine("=== СБОРКА МАСТЕР-СКЕЛЕТА ===");
        sb.AppendLine($"FBX до порта:  {fbx.GetComponentsInChildren<Transform>().Length} трансформов");
        sb.AppendLine($"GLB источник:  {glb.GetComponentsInChildren<Transform>().Length} трансформов");

        // ---- выравнивание масштаба: кости GLB ставятся по мировым
        // позициям, поэтому источник надо привести к росту FBX ----
        float hF = H(fbx), hG = H(glb);
        if (hF > 0.01f && hG > 0.01f)
        {
            float k = hF / hG;
            glb.transform.localScale *= k;
            Physics.SyncTransforms();
            Debug.Log($"[M10] масштаб GLB x{k:F4} (рост FBX={hF:F2}, GLB={hG:F2})");
        }
        glb.transform.position += new Vector3(0f, -MinY(glb), 0f);
        fbx.transform.position += new Vector3(0f, -MinY(fbx), 0f);
        Physics.SyncTransforms();

        // ---- порт доп. костей ----
        var porterGo = new GameObject("Porter");
        var porter = porterGo.AddComponent<BonePorter>();
        porter.masterRig = fbx;
        porter.sourceRig = glb;
        porter.Port();
        Debug.Log($"[M10] порт: перенесено={porter.portedCount}, " +
                  $"уже было={porter.skippedCount}, проблем={porter.missingParents.Count}");
        Object.DestroyImmediate(porterGo);
        Object.DestroyImmediate(glb);   // источник больше не нужен — иначе две модели в кадре

        int total = fbx.GetComponentsInChildren<Transform>().Length;
        sb.AppendLine($"FBX после порта: {total} трансформов");

        // ---- состав по группам ----
        var bones = fbx.GetComponentsInChildren<Transform>().Where(t => t != fbx.transform).ToList();
        var groups = bones.GroupBy(b => Cat(b.name)).OrderByDescending(g => g.Count());
        sb.AppendLine();
        sb.AppendLine("--- СОСТАВ ---");
        foreach (var g in groups)
            sb.AppendLine($"  {g.Key,-14} {g.Count(),3}");

        // ---- проверка: доп. кости на месте ----
        var names = new HashSet<string>(bones.Select(b => b.name));
        sb.AppendLine();
        sb.AppendLine("--- ПРОВЕРКА КЛЮЧЕВЫХ КОСТЕЙ ---");
        foreach (var k in new[]
        {
            "Head", "Jaw", "Left Arm", "Left Hand", "Left Index 3",
            "Tail 1", "Tail 5", "Green Hair 1", "Back Hair 4",
            "Jaw_Jiggle_jnt_09_14", "L_EyeALL_jnt_010_16",
            "L_ShoulderPad_jnt_049_75", "L_Eye_jnt_011_17"
        })
            sb.AppendLine($"  {k,-30} {(names.Contains(k) ? "ЕСТЬ" : "НЕТ")}");

        Debug.Log(sb.ToString());

        // ---- маячки ----
        int markers = 0;
        foreach (var b in bones)
        {
            var c = ColorOf(b.name);
            MakeMarker(b.position, c);
            markers++;
        }
        Debug.Log($"[M10] маячков: {markers}");

        Render(OutDir + "/MASTER10_front.png", new Vector3(0f, 1.0f, 4.4f), new Vector3(0f, 0.95f, 0f));
        Render(OutDir + "/MASTER10_back.png", new Vector3(0f, 1.0f, -4.4f), new Vector3(0f, 0.95f, 0f));
        Render(OutDir + "/MASTER10_side.png", new Vector3(4.4f, 1.0f, 0f), new Vector3(0f, 0.95f, 0f));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[M10] готово");
    }

    static float H(GameObject go)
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
        if (s.EndsWith("_end")) return "end-маркеры";
        return "тело";
    }

    static Color ColorOf(string name)
    {
        string n = name.ToLowerInvariant();
        if (n.Contains("hair")) return new Color(0.3f, 0.5f, 1f);
        if (n.Contains("tail")) return new Color(0.2f, 1f, 0.3f);
        if (n.Contains("ear")) return new Color(1f, 0.6f, 0.1f);
        if (n.Contains("jaw")) return new Color(1f, 0.2f, 0.8f);
        if (n.Contains("eye")) return new Color(0.2f, 0.9f, 1f);
        if (n.Contains("jiggle")) return new Color(1f, 0.4f, 0.4f);
        if (n.Contains("pad")) return new Color(0.8f, 0.2f, 0.2f);
        return Color.white;
    }

    static void MakeMarker(Vector3 pos, Color c)
    {
        var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        s.name = "marker";
        s.transform.position = pos;
        s.transform.localScale = Vector3.one * 0.03f;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        mat.color = c;
        mat.SetColor("_BaseColor", c);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", c * 0.7f);
        s.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(s.GetComponent<Collider>());
    }

    static void Render(string path, Vector3 pos, Vector3 look)
    {
        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 40f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.08f, 0.09f, 0.11f);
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
        Debug.Log($"[M10] {path}");
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
    }
}
