using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Плеер сконвертированной модели Roxy.
/// 137 костей (глаза, челюсть, пальцы, хвост, уши) + 122 родные анимации
/// + родные текстуры из GLB.
/// </summary>
public class ConvertedPlayer : MonoBehaviour
{
    [Header("Модель")]
    public GameObject model;
    public Animator animator;

    [Header("Клипы")]
    public List<AnimationClip> clips = new List<AnimationClip>();

    [Header("Состояние")]
    public int index;
    public bool paused;
    public bool showSkeleton;
    public float zoom = 1.15f;

    readonly List<string> names = new List<string>();
    int boneCount;
    int meshCount;

    void Start()
    {
        Screen.SetResolution(1280, 720, FullScreenMode.Windowed);

        if (model == null) { Debug.LogError("[Converted] нет модели"); return; }

        boneCount = model.GetComponentsInChildren<Transform>().Length;
        meshCount = model.GetComponentsInChildren<Renderer>().Length;

        foreach (var c in clips) names.Add(c != null ? c.name : "—");

        Debug.Log($"[Converted] костей={boneCount} мешей={meshCount} клипов={clips.Count}");

        // проверка текстур
        int withTex = 0, without = 0;
        foreach (var r in model.GetComponentsInChildren<Renderer>())
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                var t = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : m.mainTexture;
                if (t != null) withTex++; else without++;
            }
        Debug.Log($"[Converted] материалов с текстурой={withTex}, без={without}");

        JumpToIdle();
        FrameCamera();
    }

    public void PlayIndex(int i)
    {
        if (clips.Count == 0 || animator == null) return;
        index = Mathf.Clamp(i, 0, clips.Count - 1);
        animator.enabled = true;
        animator.speed = paused ? 0f : 1f;
        animator.Play(clips[index].name, 0, 0f);
        Debug.Log($"[Converted] {clips[index].name}");
    }

    public void JumpToIdle()
    {
        int best = -1, bestScore = int.MinValue;
        for (int i = 0; i < clips.Count; i++)
        {
            string n = clips[i].name.ToLowerInvariant();
            if (!n.Contains("idle")) continue;
            int s = 0;
            if (n.Contains("_add")) s -= 100;
            if (n.Contains("loop")) s += 10;
            if (n.Contains("raceway") || n.Contains("scan") || n.Contains("thrash")) s -= 20;
            if (s > bestScore) { bestScore = s; best = i; }
        }
        PlayIndex(best >= 0 ? best : 0);
    }

    void Update()
    {
        for (int i = 0; i < 9; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i)) PlayIndex(i);

        if (Input.GetKeyDown(KeyCode.Q)) PlayIndex((index - 1 + clips.Count) % clips.Count);
        if (Input.GetKeyDown(KeyCode.E)) PlayIndex((index + 1) % clips.Count);
        if (Input.GetKeyDown(KeyCode.PageDown)) PlayIndex((index + 10) % clips.Count);
        if (Input.GetKeyDown(KeyCode.PageUp)) PlayIndex((index - 10 + clips.Count) % clips.Count);
        if (Input.GetKeyDown(KeyCode.I)) JumpToIdle();

        if (Input.GetKeyDown(KeyCode.Space))
        {
            paused = !paused;
            if (animator != null) animator.speed = paused ? 0f : 1f;
        }

        if (Input.GetKeyDown(KeyCode.F3)) showSkeleton = !showSkeleton;
        if (Input.GetKeyDown(KeyCode.Z)) { zoom = Mathf.Max(0.6f, zoom - 0.12f); FrameCamera(); }
        if (Input.GetKeyDown(KeyCode.X)) { zoom = Mathf.Min(2.5f, zoom + 0.12f); FrameCamera(); }
    }

    public void FrameCamera()
    {
        var cam = Camera.main;
        if (cam == null) return;

        // Реальные габариты модели (один раз, по текущей позе)
        float h = 1.75f, w = 1.0f, baseY = 0f;
        if (model != null)
        {
            var rs = model.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                h = Mathf.Max(b.size.y, 1.0f);
                w = Mathf.Max(b.size.x, 0.6f);
                baseY = b.center.y;
            }
        }

        _camHeight = h;
        _camWidth = w;
        _camBaseY = baseY;

        float needH = h * 1.65f * zoom;    // запас сверху/снизу под любую позу
        float needW = w * 1.30f * zoom;

        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float vFov = cam.fieldOfView * Mathf.Deg2Rad;
        float hFov = 2f * Mathf.Atan(Mathf.Tan(vFov * 0.5f) * aspect);

        float distV = (needH * 0.5f) / Mathf.Tan(vFov * 0.5f);
        float distH = (needW * 0.5f) / Mathf.Tan(hFov * 0.5f);
        float dist = Mathf.Max(distV, distH) + 0.6f;

        cam.transform.position = new Vector3(0.28f, baseY + h * 0.05f, -dist);
        cam.transform.LookAt(new Vector3(0f, baseY, 0f));
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = Mathf.Max(100f, dist * 8f);

        Debug.Log($"[Converted] камера: h={h:F2} w={w:F2} baseY={baseY:F2} dist={dist:F2}");
    }

    float _camHeight = 1.75f, _camWidth = 1.0f, _camBaseY = 0.9f;

    void OnGUI()
    {
        var st = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13, richText = true,
            normal = { textColor = new Color(0.86f, 0.91f, 1f) }
        };

        string clip = (index >= 0 && index < names.Count) ? names[index] : "—";
        if (clip.Length > 52) clip = clip.Substring(0, 52) + "…";

        string head =
            "<b>ЭТАП 5 — Сконвертированный FBX</b>\n" +
            $"Клип [{index + 1}/{names.Count}]: {clip}\n" +
            $"Костей: <b>{boneCount}</b>   мешей: {meshCount}   " +
            $"{(paused ? "<color=#ffcc55>ПАУЗА</color>" : "▶")}\n" +
            "Родные текстуры + 122 анимации, без ретаргета\n" +
            "<b>1-9</b> клип · <b>Q/E</b> ± · <b>PgUp/PgDn</b> ±10 · <b>I</b> idle · " +
            "<b>Space</b> пауза · <b>F3</b> скелет · <b>Z/X</b> зум";

        GUI.Box(new Rect(12, 12, 560, 116), GUIContent.none);
        GUI.Label(new Rect(24, 18, 540, 104), head, st);

        if (names.Count > 0)
        {
            float y = 144f;
            int rows = Mathf.Min(9, names.Count);
            GUI.Box(new Rect(12, y - 8, 560, rows * 18f + 14f), GUIContent.none);
            for (int i = 0; i < rows; i++)
            {
                bool cur = i == index;
                var cs = new GUIStyle(st) { fontSize = 12 };
                cs.normal.textColor = cur ? new Color(1f, 0.95f, 0.4f) : new Color(0.72f, 0.78f, 0.88f);
                string nm = names[i];
                if (nm.Length > 58) nm = nm.Substring(0, 58) + "…";
                GUI.Label(new Rect(24, y + i * 18f, 540, 17f), $"{(cur ? "▶" : " ")} {i + 1}. {nm}", cs);
            }
        }

        if (showSkeleton) DrawSkeleton(model, new Color(0.25f, 1f, 1f, 0.8f), 0.010f);
    }

    void DrawSkeleton(GameObject root, Color c, float w)
    {
        if (root == null) return;
        var skin = root.GetComponentInChildren<SkinnedMeshRenderer>();
        if (skin == null || skin.bones == null) return;
        var mat = _mat ??= new Material(Shader.Find("Sprites/Default"));
        foreach (var b in skin.bones)
        {
            if (b == null || b.parent == null) continue;
            if (System.Array.IndexOf(skin.bones, b.parent) < 0) continue;
            var go = new GameObject("ln");
            var lr = go.AddComponent<LineRenderer>();
            lr.material = mat; lr.useWorldSpace = true;
            lr.startColor = lr.endColor = c;
            lr.startWidth = lr.endWidth = w;
            lr.positionCount = 2;
            lr.SetPosition(0, b.parent.position);
            lr.SetPosition(1, b.position);
            Object.Destroy(go, 0.02f);
        }
    }

    static Material _mat;
}
