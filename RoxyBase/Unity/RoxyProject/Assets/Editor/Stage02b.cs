using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// STAGE 2B: новый GLB в TPost рядом с FBX в T-позе.
/// Замер обеих моделей + рендер для визуальной проверки.
/// </summary>
public static class Stage02b
{
    const string Glb = "Assets/Roxy/Model/talking_roxy.glb";
    const string Fbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string ScenePath = "Assets/Scenes/Stage02b_Tpose.unity";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Собрать Stage 2B (две T-позы)")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.3f;
        sunGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Floor";
        floor.transform.localScale = Vector3.one * 10f;
        var fm = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        fm.color = new Color(0.2f, 0.22f, 0.25f);
        floor.GetComponent<Renderer>().sharedMaterial = fm;

        // ---- GLB ----
        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Glb);
        var glb = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
        glb.name = "GLB_Body";
        glb.transform.position = new Vector3(0.95f, 0f, 0f);
        foreach (var a in glb.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.enabled = false; }

        var tpost = AssetDatabase.LoadAllAssetsAtPath(Glb).OfType<AnimationClip>()
            .FirstOrDefault(c => c.name.ToLowerInvariant().Contains("tpost"));

        if (tpost != null)
        {
            tpost.SampleAnimation(glb, 0f);
            Debug.Log($"[S2B] GLB поза: {tpost.name} ({tpost.length:F3}s, " +
                      $"{AnimationUtility.GetCurveBindings(tpost).Length} кривых)");
        }
        else Debug.LogWarning("[S2B] TPost не найден");

        // ---- FBX ----
        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var fbx = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
        fbx.name = "FBX_Body";
        fbx.transform.position = new Vector3(-0.95f, 0f, 0f);
        foreach (var a in fbx.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }

        Physics.SyncTransforms();

        // ---- выравнивание по росту ----
        float hGlb = Height(glb), hFbx = Height(fbx);
        Debug.Log($"[S2B] рост GLB={hGlb:F3} FBX={hFbx:F3}");
        if (hGlb > 0.01f) glb.transform.localScale *= 1.75f / hGlb;
        if (hFbx > 0.01f) fbx.transform.localScale *= 1.75f / hFbx;
        Physics.SyncTransforms();

        glb.transform.position += new Vector3(0f, -MinY(glb), 0f);
        fbx.transform.position += new Vector3(0f, -MinY(fbx), 0f);
        Physics.SyncTransforms();

        // ---- замер ----
        var sb = new StringBuilder();
        sb.AppendLine("=== STAGE 2B: ЗАМЕР T-ПОЗ ===");
        Measure(sb, glb, "GLB (talking_roxy, TPost)");
        Measure(sb, fbx, "FBX (T-Pose.fbx, bind)");
        Debug.Log(sb.ToString());

        // ---- рендер ----
        Render(OutDir + "/S2B_front.png", new Vector3(0f, 1.0f, 5.0f), new Vector3(0f, 0.9f, 0f));
        Render(OutDir + "/S2B_side.png", new Vector3(5.0f, 1.0f, 0f), new Vector3(0f, 0.9f, 0f));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[S2B] готово");
    }

    static void Measure(StringBuilder sb, GameObject go, string label)
    {
        sb.AppendLine();
        sb.AppendLine($"--- {label} ---");
        var all = go.GetComponentsInChildren<Transform>();
        Transform F(params string[] names)
        {
            foreach (var n in names)
            {
                var t = all.FirstOrDefault(c => c.name.Equals(n, System.StringComparison.OrdinalIgnoreCase));
                if (t != null) return t;
            }
            return null;
        }

        void Ang(string lbl, Transform a, Transform b, bool horiz)
        {
            if (a == null || b == null) { sb.AppendLine($"  {lbl,-24}: нет костей"); return; }
            Vector3 d = b.position - a.position;
            float deg = horiz
                ? Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg
                : Mathf.Atan2(new Vector2(d.x, d.z).magnitude, -d.y) * Mathf.Rad2Deg;
            sb.AppendLine($"  {lbl,-24} {deg,7:F1}°  " +
                          $"{(Mathf.Abs(deg) < 15f ? "OK" : "*** НЕ T ***")}");
        }

        Ang("плечо L -> кисть L", F("L_Shoulder_jnt_035_59", "Left Arm"), F("L_Wrist_jnt_037_61", "Left Hand"), true);
        Ang("плечо R -> кисть R", F("R_Shoulder_jnt_051_84", "Right Arm"), F("R_Wrist_jnt_053_86", "Right Hand"), true);
        Ang("бедро L -> ступня L", F("L_UpperLeg_jnt_066_107", "Left leg"), F("L_Ankle_jnt_068_109", "Left Foot"), false);
        Ang("бедро R -> ступня R", F("R_UpperLeg_jnt_072_116", "Right leg"), F("R_Ankle_jnt_074_118", "Right Foot"), false);

        // хвост и волосы — направления сегментов
        var pairs = new (string l, string a, string b)[]
        {
            ("хвост база", "TailBase_jnt_079_127", "TailB_jnt_080_128"),
            ("хвост конец", "TailF_jnt_084_132", "TailEND_jnt_085_133"),
            ("волосы 1", "HairB_jnt_028_50", "HairC_jnt_029_51"),
            ("волосы конец", "HairE_jnt_031_53", "HairEND_jnt_032_54"),
        };
        foreach (var (l, a, b) in pairs)
        {
            var ta = F(a); var tb = F(b);
            if (ta == null || tb == null) continue;
            Vector3 d = (tb.position - ta.position).normalized;
            sb.AppendLine($"  {l,-24} dir=({d.x:F2}, {d.y:F2}, {d.z:F2})");
        }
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
        Debug.Log($"[S2B] {path}");

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
    }
}
