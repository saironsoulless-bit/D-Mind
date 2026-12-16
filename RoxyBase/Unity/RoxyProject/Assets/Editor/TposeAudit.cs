using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА T-ПОЗЫ: маячки на костях + числовые проверки.
///
/// Красит маркеры по группам:
///   белый  — тело (таз, позвоночник, конечности)
///   жёлтый — пальцы рук
///   голубой— глаза и веки
///   розовый— челюсть
///   зелёный— хвост
///   синий  — волосы
///   оранж. — уши и серёжки
///
/// Числовые проверки: горизонтальность рук, вертикальность ног,
/// симметрия, взаимное расположение головы/челюсти/глаз.
/// </summary>
public static class TposeAudit
{
    const string Fbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Аудит T-позы с маячками")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.3f;
        sunGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        foreach (var a in go.GetComponentsInChildren<Animator>(true))
        {
            a.runtimeAnimatorController = null;
            a.enabled = false;
        }

        Fit(go);

        var bones = go.GetComponentsInChildren<Transform>()
            .Where(t => t != go.transform)
            .ToList();

        // ---- маячки ----
        int markers = 0;
        foreach (var b in bones)
        {
            var color = ColorOf(b.name);
            if (color.a < 0.5f) continue;
            MakeMarker(b.position, color, go.transform);
            markers++;
        }
        Debug.Log($"[Audit] маячков: {markers} из {bones.Count} костей");

        // ---- числовые проверки ----
        Debug.Log(NumericReport(go));

        // ---- рендер ----
        Shoot(OutDir + "/AUDIT_front.png", new Vector3(0f, 1.0f, 4.2f), new Vector3(0f, 1.0f, 0f));
        Shoot(OutDir + "/AUDIT_back.png", new Vector3(0f, 1.0f, -4.2f), new Vector3(0f, 1.0f, 0f));
        Shoot(OutDir + "/AUDIT_side.png", new Vector3(4.2f, 1.0f, 0f), new Vector3(0f, 1.0f, 0f));
        Shoot(OutDir + "/AUDIT_head.png", new Vector3(0f, 1.55f, 1.0f), new Vector3(0f, 1.45f, 0f));
        Shoot(OutDir + "/AUDIT_hand.png", new Vector3(1.15f, 1.35f, 0.9f), new Vector3(0.85f, 1.25f, 0f));

        Debug.Log("[Audit] готово");
    }

    // =====================================================================

    static string NumericReport(GameObject go)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ЧИСЛОВАЯ ПРОВЕРКА T-ПОЗЫ ===");

        var map = new Dictionary<string, Transform>();
        foreach (var t in go.GetComponentsInChildren<Transform>())
            if (!map.ContainsKey(t.name)) map[t.name] = t;

        Transform F(string n) => map.TryGetValue(n, out var t) ? t : null;

        void Report(string label, Transform a, Transform b, float expectDeg, string axis)
        {
            if (a == null || b == null) { sb.AppendLine($"  {label}: НЕТ КОСТЕЙ"); return; }
            Vector3 d = b.position - a.position;
            float deg;
            if (axis == "horiz")
                deg = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            else
                deg = Mathf.Atan2(new Vector2(d.x, d.z).magnitude, d.y) * Mathf.Rad2Deg;

            float dev = Mathf.Abs(deg - expectDeg);
            string mark = dev < 8f ? "OK" : (dev < 20f ? "терпимо" : "*** КРИВО ***");
            sb.AppendLine($"  {label,-34} {deg,6:F1}° (ожидалось {expectDeg:F0}°)  {mark}");
        }

        // руки должны быть горизонтальны
        Report("плечо L → кисть L", F("Left Arm"), F("Left Hand"), 0f, "horiz");
        Report("плечо R → кисть R", F("Right Arm"), F("Right Hand"), 0f, "horiz");
        Report("плечо L → локоть L", F("Left Arm"), F("Left Elbow"), 0f, "horiz");
        Report("плечо R → локоть R", F("Right Arm"), F("Right Elbow"), 0f, "horiz");

        // ноги вертикальны
        Report("бедро L → ступня L", F("Left leg"), F("Left Foot"), 0f, "vert");
        Report("бедро R → ступня R", F("Right leg"), F("Right Foot"), 0f, "vert");

        // позвоночник
        Report("таз → голова", F("Hips"), F("Head"), 0f, "vert");

        sb.AppendLine();
        sb.AppendLine("--- СИММЕТРИЯ ---");
        void Sym(string label, Transform l, Transform r)
        {
            if (l == null || r == null) { sb.AppendLine($"  {label}: НЕТ"); return; }
            float dy = Mathf.Abs(l.position.y - r.position.y);
            float dx = Mathf.Abs(l.position.x + r.position.x);
            string mark = (dy < 0.03f && dx < 0.03f) ? "OK" : "*** РАЗЪЕХАЛИСЬ ***";
            sb.AppendLine($"  {label,-20} dY={dy:F3} dX={dx:F3}  {mark}");
        }
        Sym("кисти", F("Left Hand"), F("Right Hand"));
        Sym("локти", F("Left Elbow"), F("Right Elbow"));
        Sym("ступни", F("Left Foot"), F("Right Foot"));
        Sym("колени", F("Left Knee"), F("Right Knee"));
        Sym("плечи", F("Left Arm"), F("Right Arm"));

        sb.AppendLine();
        sb.AppendLine("--- ДОП. КОСТИ ---");
        void Rel(string label, Transform a, Transform b, string expect)
        {
            if (a == null || b == null) { sb.AppendLine($"  {label}: НЕТ"); return; }
            Vector3 d = b.position - a.position;
            sb.AppendLine($"  {label,-28} ({d.x:F3}, {d.y:F3}, {d.z:F3})  ожидалось: {expect}");
        }
        Rel("голова → челюсть", F("Head"), F("Jaw"), "ниже головы (Y<0)");
        Rel("голова → глаз L", F("Head"), F("Left EyeBall"), "впереди (Z>0)");
        Rel("голова → глаз R", F("Head"), F("Right EyeBall"), "впереди (Z>0)");
        Rel("голова → ухо L", F("Head"), F("Left Ear"), "сбоку (X<0)");
        Rel("голова → ухо R", F("Head"), F("Right Ear"), "сбоку (X>0)");
        Rel("таз → хвост 1", F("Hips"), F("Tail 1"), "сзади (Z<0)");
        Rel("кисть L → палец L", F("Left Hand"), F("Left Index 1"), "вдоль руки");
        Rel("кисть R → палец R", F("Right Hand"), F("Right Index 1"), "вдоль руки");

        // пальцы: все ли на месте
        var fingers = map.Keys.Where(n => n.Contains("Index") || n.Contains("Middle")
                       || n.Contains("Pinky") || n.Contains("Ring") || n.Contains("Thumb")).ToList();
        sb.AppendLine($"  пальцевых костей найдено: {fingers.Count}");

        return sb.ToString();
    }

    // =====================================================================

    static Color ColorOf(string name)
    {
        string n = name.ToLowerInvariant();
        if (n.Contains("hair")) return new Color(0.3f, 0.5f, 1f);
        if (n.Contains("tail")) return new Color(0.2f, 1f, 0.3f);
        if (n.Contains("ear")) return new Color(1f, 0.6f, 0.1f);
        if (n.Contains("jaw")) return new Color(1f, 0.2f, 0.8f);
        if (n.Contains("eye")) return new Color(0.2f, 0.9f, 1f);
        if (n.Contains("index") || n.Contains("middle") || n.Contains("pinky")
            || n.Contains("ring") || n.Contains("thumb"))
            return new Color(1f, 0.95f, 0.2f);
        if (n.Contains("toe")) return new Color(0.7f, 0.7f, 0.7f);
        return new Color(1f, 1f, 1f);
    }

    static void MakeMarker(Vector3 pos, Color c, Transform parent)
    {
        var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        s.name = "marker";
        s.transform.position = pos;
        s.transform.localScale = Vector3.one * 0.035f;

        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Standard"));
        mat.color = c;
        mat.SetColor("_BaseColor", c);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", c * 0.6f);

        s.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(s.GetComponent<Collider>());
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

    static void Shoot(string path, Vector3 camPos, Vector3 lookAt)
    {
        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 38f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.08f, 0.09f, 0.11f);
        camGo.transform.position = camPos;
        camGo.transform.LookAt(lookAt);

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
        Debug.Log($"[Audit] {path}");

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
    }
}
