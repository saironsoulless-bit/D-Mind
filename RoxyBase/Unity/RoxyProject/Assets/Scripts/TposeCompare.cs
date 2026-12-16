using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// ЭТАП 2 — Сравнение двух тел Roxy в T-позе.
///
/// Автоматически:
///   - измеряет реальные габариты каждой модели по рендерерам
///   - приводит обе к одному росту
///   - ставит рядом, лицом к камере
///   - кадрирует камеру так, чтобы обе целиком попали в кадр
///
/// Клавиши:
///   Tab  — режим (SideBySide / Overlay / OnlyFBX / OnlyGLB)
///   F1   — скелеты
///   F2   — отчёт по костям в консоль и на экран
///   F3   — пересчитать расстановку
///   Space— сброс камеры
/// </summary>
public class TposeCompare : MonoBehaviour
{
    public enum ViewMode { SideBySide, Overlay, OnlyFBX, OnlyGLB }

    [Header("Модели")]
    public GameObject fbxBody;
    public GameObject glbBody;

    [Header("Нормализация")]
    [Tooltip("Целевой рост обеих моделей, метры")]
    public float targetHeight = 1.75f;
    [Tooltip("Зазор между моделями, метры")]
    public float gap = 0.45f;

    [Header("Камера")]
    public Camera cam;

    private ViewMode mode = ViewMode.SideBySide;
    private bool showSkeleton = false;

    private readonly List<Transform> fbxBones = new List<Transform>();
    private readonly List<Transform> glbBones = new List<Transform>();
    private readonly List<(string name, Transform fb, Transform gb)> matched =
        new List<(string, Transform, Transform)>();

    private float fbxHeight, glbHeight, fbxWidth, glbWidth;
    private string report = "";
    private float avgDelta;

    static readonly Dictionary<string, string> BoneMap = new Dictionary<string, string>
    {
        {"Hips","Root_jnt_03_8"}, {"Spine","Spine_jnt_04_9"}, {"Chest","Spine1_jnt_05_10"},
        {"Neck","Neck_jnt_06_11"}, {"Head","Head_jnt_07_12"}, {"Jaw","Jaw_jnt_08_13"},
        {"Left Shoulder","L_Shoulder_jnt_035_54"},
        {"Left Arm","L_Elbow_jnt_036_55"},
        {"Left Elbow","L_Wrist_jnt_037_56"},
        {"Left Hand","L_Prop_jnt_038_57"},
        {"Right Shoulder","R_Shoulder_jnt_051_79"},
        {"Right Arm","R_Elbow_jnt_052_80"},
        {"Right Elbow","R_Wrist_jnt_053_81"},
        {"Right Hand","R_Prop_jnt_054_82"},
        {"Left leg","L_UpperLeg_jnt_066_102"},
        {"Left Knee","L_Knee_jnt_067_103"},
        {"Left Foot","L_Ankle_jnt_068_104"},
        {"Left Toe","L_Toe_jnt_069_105"},
        {"Right leg","R_UpperLeg_jnt_072_111"},
        {"Right Knee","R_Knee_jnt_073_112"},
        {"Right Foot","R_Ankle_jnt_074_113"},
        {"Right Toe","R_Toe_jnt_075_114"},
        {"Tail 1","TailBase_jnt_079_122"},
        {"Tail 2","TailB_jnt_080_123"},
        {"Tail 3","TailC_jnt_081_124"},
        {"Tail 4","TailD_jnt_082_125"},
        {"Tail 5","TailE_jnt_083_126"},
        {"Left Ear","L_Ear_jnt_018_30"},
        {"Right Ear","R_Ear_jnt_021_35"},
        {"Left EyeBall","L_Eye_jnt_011_17"},
        {"Right EyeBall","R_Eye_jnt_015_24"},
    };

    void Start()
    {
        if (cam == null) cam = Camera.main;
        Rebuild();
    }

    // ---------- измерение ----------

    static Bounds MeasureBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    /// <summary>Подгоняет модель под целевой рост, ставит ступни на пол.</summary>
    static void NormalizeHeight(GameObject go, float targetH, out float height, out float width)
    {
        height = 0f; width = 0f;
        if (go == null) return;

        // 1. сбрасываем масштаб, чтобы измерить натуральный размер
        go.transform.localScale = Vector3.one;
        go.transform.position = Vector3.zero;
        go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        Physics.SyncTransforms();

        Bounds b = MeasureBounds(go);
        float h = b.size.y;
        if (h < 1e-4f) { height = 0f; return; }

        // 2. масштаб под нужный рост
        float s = targetH / h;
        go.transform.localScale = Vector3.one * s;
        Physics.SyncTransforms();

        // 3. ставим на пол (min.y -> 0)
        b = MeasureBounds(go);
        float dy = -b.min.y;
        go.transform.position += new Vector3(0f, dy, 0f);
        Physics.SyncTransforms();

        b = MeasureBounds(go);
        height = b.size.y;
        width = b.size.x;
    }

    // ---------- расстановка ----------

    public void Rebuild()
    {
        if (fbxBody != null) fbxBody.SetActive(true);
        if (glbBody != null) glbBody.SetActive(true);

        NormalizeHeight(fbxBody, targetHeight, out fbxHeight, out fbxWidth);
        NormalizeHeight(glbBody, targetHeight, out glbHeight, out glbWidth);

        Debug.Log($"[TposeCompare] FBX: H={fbxHeight:F3} W={fbxWidth:F3}");
        Debug.Log($"[TposeCompare] GLB: H={glbHeight:F3} W={glbWidth:F3}");

        CollectBones();
        ComputeDeltas();
        ApplyMode();
        FrameCamera();
    }

    void ApplyMode()
    {
        if (fbxBody != null) fbxBody.SetActive(mode != ViewMode.OnlyGLB);
        if (glbBody != null) glbBody.SetActive(mode != ViewMode.OnlyFBX);

        if (mode == ViewMode.Overlay)
        {
            SetX(fbxBody, 0f);
            SetX(glbBody, 0f);
        }
        else
        {
            float half = (fbxWidth + glbWidth) * 0.5f * 0.5f + gap * 0.5f;
            SetX(fbxBody, -half);
            SetX(glbBody, half);
        }
        Physics.SyncTransforms();
    }

    static void SetX(GameObject go, float x)
    {
        if (go == null) return;
        var p = go.transform.position;
        go.transform.position = new Vector3(x, p.y, 0f);
    }

    void FrameCamera()
    {
        if (cam == null) return;

        // общий bbox активных моделей
        var active = new List<GameObject>();
        if (fbxBody != null && fbxBody.activeSelf) active.Add(fbxBody);
        if (glbBody != null && glbBody.activeSelf) active.Add(glbBody);
        if (active.Count == 0) return;

        Bounds b = MeasureBounds(active[0]);
        for (int i = 1; i < active.Count; i++) b.Encapsulate(MeasureBounds(active[i]));

        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float halfH = b.extents.y;
        float halfW = b.extents.x;
        float vFov = cam.fieldOfView * Mathf.Deg2Rad;
        float hFov = 2f * Mathf.Atan(Mathf.Tan(vFov * 0.5f) * aspect);

        float distV = halfH / Mathf.Tan(vFov * 0.5f);
        float distH = halfW / Mathf.Tan(hFov * 0.5f);
        float dist = Mathf.Max(distV, distH) * 1.35f + 0.6f;

        Vector3 center = b.center;
        cam.transform.position = new Vector3(center.x, center.y + b.extents.y * 0.06f, center.z - dist);
        cam.transform.LookAt(new Vector3(center.x, center.y, center.z));
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = Mathf.Max(100f, dist * 6f);
    }

    // ---------- кости ----------

    void CollectBones()
    {
        fbxBones.Clear(); glbBones.Clear(); matched.Clear();

        if (fbxBody != null) fbxBones.AddRange(fbxBody.GetComponentsInChildren<Transform>());
        if (glbBody != null) glbBones.AddRange(glbBody.GetComponentsInChildren<Transform>());

        foreach (var kv in BoneMap)
        {
            var fb = FindBone(fbxBones, kv.Key);
            var gb = FindBone(glbBones, kv.Value);
            if (fb != null && gb != null) matched.Add((kv.Key, fb, gb));
        }
    }

    static Transform FindBone(List<Transform> list, string name)
    {
        foreach (var t in list) if (t.name == name) return t;
        string n = Norm(name);
        foreach (var t in list) if (Norm(t.name) == n) return t;
        return null;
    }

    static string Norm(string s) => s.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");

    void ComputeDeltas()
    {
        // позиции костей относительно таза, в долях роста — сравнение пропорций
        Transform fbxHips = FindBone(fbxBones, "Hips");
        Transform glbHips = FindBone(glbBones, BoneMap["Hips"]);

        if (fbxHips == null || glbHips == null || fbxHeight < 1e-4f || glbHeight < 1e-4f)
        {
            report = "не удалось найти таз для сравнения";
            return;
        }

        var sb = new System.Text.StringBuilder();
        float total = 0f;
        int n = 0;

        foreach (var (name, fb, gb) in matched)
        {
            Vector3 pf = (fb.position - fbxHips.position) / fbxHeight;
            Vector3 pg = (gb.position - glbHips.position) / glbHeight;
            float d = Vector3.Distance(pf, pg);
            total += d; n++;

            if (n <= 14)
                sb.AppendLine($"  {name,-15} Δ={d * 100,5:F1}%  FBX({pf.x:F2},{pf.y:F2},{pf.z:F2})  GLB({pg.x:F2},{pg.y:F2},{pg.z:F2})");
        }

        avgDelta = n > 0 ? total / n : 0f;
        report = sb.ToString();

        Debug.Log("=== СРАВНЕНИЕ T-ПОЗ (в долях роста, от таза) ===");
        Debug.Log($"Костей FBX={fbxBones.Count} GLB={glbBones.Count} сопоставлено={matched.Count}");
        Debug.Log($"Среднее расхождение пропорций: {avgDelta * 100:F1}% роста");
        Debug.Log(report);
    }

    // ---------- ввод ----------

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            mode = (ViewMode)(((int)mode + 1) % 4);
            ApplyMode();
            FrameCamera();
            Debug.Log($"[TposeCompare] режим: {mode}");
        }
        if (Input.GetKeyDown(KeyCode.F1)) showSkeleton = !showSkeleton;
        if (Input.GetKeyDown(KeyCode.F2)) Debug.Log(report);
        if (Input.GetKeyDown(KeyCode.F3)) Rebuild();
        if (Input.GetKeyDown(KeyCode.Space)) FrameCamera();
    }

    // ---------- отрисовка ----------

    void OnGUI()
    {
        var st = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            richText = true,
            normal = { textColor = new Color(0.86f, 0.91f, 1f) }
        };

        string head =
            "<b>ЭТАП 2 — Тела Roxy в T-позе</b>\n" +
            $"Режим: <b>{mode}</b>  (Tab)\n" +
            $"FBX: H={fbxHeight:F2}м  {fbxBones.Count} костей\n" +
            $"GLB: H={glbHeight:F2}м  {glbBones.Count} костей\n" +
            $"Сопоставлено: {matched.Count}\n" +
            $"Среднее Δ пропорций: <b>{avgDelta * 100:F1}%</b> роста\n" +
            "F1 скелет · F2 отчёт · F3 пересчёт · Space камера";

        GUI.Box(new Rect(12, 12, 360, 168), GUIContent.none);
        GUI.Label(new Rect(24, 20, 344, 156), head, st);

        // подписи над моделями
        if (fbxBody != null && fbxBody.activeSelf)
            LabelWorld("FBX  (наш скелет)", fbxBody, new Color(0.55f, 0.95f, 1f));
        if (glbBody != null && glbBody.activeSelf)
            LabelWorld("GLB  (игра)", glbBody, new Color(1f, 0.72f, 0.42f));

        if (showSkeleton)
        {
            DrawSkeleton(fbxBody, new Color(0.2f, 1f, 1f, 0.85f), 0.012f);
            DrawSkeleton(glbBody, new Color(1f, 0.55f, 0.15f, 0.85f), 0.012f);
        }
    }

    void LabelWorld(string text, GameObject go, Color c)
    {
        if (cam == null) return;
        Bounds b = MeasureBounds(go);
        Vector3 p = new Vector3(b.center.x, b.max.y + 0.12f, b.center.z);
        Vector3 sp = cam.WorldToScreenPoint(p);
        if (sp.z <= 0f) return;

        var st = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = c }
        };
        GUI.Label(new Rect(sp.x - 140f, Screen.height - sp.y - 12f, 280f, 26f), text, st);
    }

    void DrawSkeleton(GameObject root, Color color, float width)
    {
        if (root == null || !root.activeSelf) return;
        var skin = root.GetComponentInChildren<SkinnedMeshRenderer>();
        if (skin == null || skin.bones == null) return;

        var mat = _lineMat ??= new Material(Shader.Find("Sprites/Default"));

        foreach (var b in skin.bones)
        {
            if (b == null || b.parent == null) continue;
            // рисуем только если родитель тоже кость этого скелета
            if (System.Array.IndexOf(skin.bones, b.parent) < 0) continue;
            DrawLine(b.parent.position, b.position, color, width, mat);
        }
    }

    static Material _lineMat;

    static void DrawLine(Vector3 a, Vector3 b, Color c, float w, Material mat)
    {
        var go = new GameObject("ln");
        var lr = go.AddComponent<LineRenderer>();
        lr.material = mat;
        lr.useWorldSpace = true;
        lr.startColor = lr.endColor = c;
        lr.startWidth = lr.endWidth = w;
        lr.positionCount = 2;
        lr.SetPosition(0, a);
        lr.SetPosition(1, b);
        Object.Destroy(go, 0.02f);
    }
}
