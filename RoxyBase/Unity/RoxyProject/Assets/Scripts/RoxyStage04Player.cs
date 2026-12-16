using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ЭТАП 4 — Людской FBX как мастер-скелет + волчьи анимации на нём.
///
/// Почему так: людской скелет — эталон для будущего обучения
/// (стоять, ходить, баланс). Волчьи анимации больше не появятся,
/// поэтому их переносим НА эталон, а не наоборот.
///
/// Что делает:
///   1. Берёт FBX как мастер-скелет
///   2. Портирует на него ВСЕ кости GLB, которых нет в FBX
///      (jiggle-цепочки, кончики ушей, наплечники, кончик хвоста и т.д.)
///   3. Проигрывает волчью анимацию на скрытом GLB и ретаргетит её на FBX
///   4. Покадрово ЗАМЕРЯЕТ расхождение в мировых координатах и показывает его
///
/// Клавиши:
///   Tab    WOLF (ретаргет с GLB) / HUMAN (родная FBX-анимация)
///   1..9   клип
///   Q/E    предыдущий/следующий, PgUp/PgDn ±10
///   I      idle
///   Space  пауза
///   M      вкл/выкл показ замера
///   F1     рядом FBX-тело в T-позе
///   F2     отчёт
///   F3     скелет
///   Z/X    зум
///   R      T-поза
/// </summary>
public class RoxyStage04Player : MonoBehaviour
{
    public enum Src { Wolf, Human }

    [Header("Мастер-скелет (FBX)")]
    public GameObject masterRig;
    public Animator masterAnimator;

    [Header("Источник волчьих анимаций (GLB)")]
    public GameObject glbSourceRig;
    public Animator glbAnimator;

    [Header("Ретаргет и порт костей")]
    public WorldRetarget retarget;
    public BonePorter porter;
    public TexturePorter texturePorter;
    public MeshRebinder meshRebinder;

    [Header("Сравнение")]
    public GameObject compareBody;

    [Header("Клипы")]
    public List<AnimationClip> wolfClips = new List<AnimationClip>();
    public List<AnimationClip> humanClips = new List<AnimationClip>();

    [Header("Состояние")]
    public Src source = Src.Wolf;
    public int wolfIndex;
    public int humanIndex;
    public bool paused;
    public bool showMeasure = true;
    public bool compareMode;
    public bool showSkeleton;
    public float zoom = 1.30f;

    // замеры
    float errDeg, rmsPct, motionDeg;
    float errDegAvg, rmsPctAvg;
    int measureFrames;
    float maxErrDeg;
    float measureTimer;

    string report = "";
    int fbxBones, glbBones, portedBones;

    readonly List<string> wolfNames = new List<string>();
    readonly List<string> humanNames = new List<string>();

    void Start()
    {
        Screen.SetResolution(1280, 720, FullScreenMode.Windowed);

        if (masterRig == null) { Debug.LogError("[Stage04] нет masterRig"); return; }

        if (masterAnimator == null) masterAnimator = masterRig.GetComponentInChildren<Animator>();
        if (glbAnimator == null && glbSourceRig != null)
            glbAnimator = glbSourceRig.GetComponentInChildren<Animator>();

        fbxBones = masterRig.GetComponentsInChildren<Transform>().Length;
        glbBones = glbSourceRig != null ? glbSourceRig.GetComponentsInChildren<Transform>().Length : 0;

        foreach (var c in wolfClips) wolfNames.Add(c != null ? c.name : "—");
        foreach (var c in humanClips) humanNames.Add(c != null ? c.name : "—");

        PortBones();
        ApplyTextures();
        CaptureRest();
        BuildReport();
        JumpToIdle();      // стартуем с IDLE, а не со случайного клипа
        FrameCamera();
    }

    void PortBones()
    {
        if (porter == null) return;
        porter.masterRig = masterRig;
        porter.sourceRig = glbSourceRig;

        // оба в rest перед портом
        KillAnimators();
        porter.Port();
        portedBones = porter.portedCount;
        fbxBones = masterRig.GetComponentsInChildren<Transform>().Length;
    }

    /// <summary>
    /// Оформление материалов FBX-тела.
    ///
    /// У FBX-меша НЕТ своих текстур (файлы TEX_Roxy_*_BaseColor.png отсутствуют),
    /// а UV не совпадают с игровыми — наложение игровых текстур даёт мусор.
    /// Поэтому задаём чистые цвета по слотам, чтобы тело выглядело опрятно,
    /// а не белой болванкой.
    /// </summary>
    void ApplyTextures()
    {
        if (texturePorter == null || masterRig == null) return;
        texturePorter.ApplyPalette(masterRig);
    }

    void CaptureRest()
    {
        if (retarget == null) return;
        KillAnimators();

        float hMaster = HeightOf(masterRig);
        float hGlb = glbSourceRig != null ? HeightOf(glbSourceRig) : hMaster;

        retarget.masterRig = masterRig;
        retarget.sourceRig = glbSourceRig;
        retarget.transferRootTranslation = true;
        retarget.Build(hGlb, hMaster);
    }

    void KillAnimators()
    {
        if (masterAnimator != null)
        {
            masterAnimator.enabled = false;
            masterAnimator.Rebind();
        }
        if (glbAnimator != null)
        {
            glbAnimator.enabled = false;
            glbAnimator.Rebind();
        }
    }

    void BuildReport()
    {
        int gameOnly = RoxyBoneMap.GlbExtraBones.Count;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== ЭТАП 4: FBX-мастер + волчьи анимации ===");
        sb.AppendLine($"FBX-мастер: {fbxBones} трансформов (после порта)");
        sb.AppendLine($"GLB-источник: {glbBones} трансформов");
        sb.AppendLine($"Портировано костей с GLB: {portedBones} из {gameOnly} заявленных");
        sb.AppendLine($"Пар ретаргета: {(retarget != null ? retarget.pairCount : 0)}");
        sb.AppendLine($"Волчьих клипов: {wolfClips.Count}, людских: {humanClips.Count}");
        if (porter != null && porter.missingParents.Count > 0)
            sb.AppendLine("Не удалось: " + string.Join(", ", porter.missingParents));
        report = sb.ToString();
        Debug.Log(report);
    }

    // ---------- воспроизведение ----------

    public void PlayWolf()
    {
        if (wolfClips.Count == 0) return;
        wolfIndex = Mathf.Clamp(wolfIndex, 0, wolfClips.Count - 1);

        if (masterAnimator != null) masterAnimator.enabled = false;

        if (glbAnimator != null)
        {
            glbAnimator.enabled = true;
            glbAnimator.speed = paused ? 0f : 1f;
            glbAnimator.Play(wolfClips[wolfIndex].name, 0, 0f);
        }
        if (retarget != null) retarget.active = true;

        ResetMeasure();
        Debug.Log($"[Stage04] WOLF -> {wolfClips[wolfIndex].name}");
    }

    public void PlayHuman()
    {
        if (humanClips.Count == 0) return;
        humanIndex = Mathf.Clamp(humanIndex, 0, humanClips.Count - 1);

        if (retarget != null) retarget.active = false;

        // возвращаем модель в исходную точку, если ретаргет её сдвинул
        if (masterRig != null) masterRig.transform.position = Vector3.zero;

        if (masterAnimator != null)
        {
            masterAnimator.enabled = true;
            masterAnimator.speed = paused ? 0f : 1f;
            masterAnimator.Play(humanClips[humanIndex].name, 0, 0f);
        }
        Debug.Log($"[Stage04] HUMAN -> {humanClips[humanIndex].name}");
    }

    public void PlayCurrent()
    {
        if (source == Src.Wolf) PlayWolf(); else PlayHuman();
        Invoke(nameof(FrameCameraDelayed), 0.12f);
    }

    void ResetMeasure()
    {
        errDegAvg = rmsPctAvg = 0f;
        maxErrDeg = 0f;
        measureFrames = 0;
    }

    void LateUpdate()
    {
        if (retarget == null || !retarget.active || !retarget.IsReady) return;
        if (source != Src.Wolf) return;

        retarget.Apply();
        retarget.Measure(out errDeg, out rmsPct);
        motionDeg = retarget.sourceMotionDeg;

        errDegAvg += errDeg;
        rmsPctAvg += rmsPct;
        measureFrames++;
        maxErrDeg = Mathf.Max(maxErrDeg, errDeg);
    }

    // ---------- ввод ----------

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            source = source == Src.Wolf ? Src.Human : Src.Wolf;
            PlayCurrent();
        }

        for (int i = 0; i < 9; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i)) SelectIndex(i);

        if (Input.GetKeyDown(KeyCode.Q)) Step(-1);
        if (Input.GetKeyDown(KeyCode.E)) Step(1);
        if (Input.GetKeyDown(KeyCode.PageDown)) Step(10);
        if (Input.GetKeyDown(KeyCode.PageUp)) Step(-10);
        if (Input.GetKeyDown(KeyCode.I)) JumpToIdle();

        if (Input.GetKeyDown(KeyCode.Space))
        {
            paused = !paused;
            if (masterAnimator != null) masterAnimator.speed = paused ? 0f : 1f;
            if (glbAnimator != null) glbAnimator.speed = paused ? 0f : 1f;
        }

        if (Input.GetKeyDown(KeyCode.M)) showMeasure = !showMeasure;
        if (Input.GetKeyDown(KeyCode.F1))
        {
            compareMode = !compareMode;
            if (compareBody != null) compareBody.SetActive(compareMode);
        }
        if (Input.GetKeyDown(KeyCode.F2)) Debug.Log(report);
        if (Input.GetKeyDown(KeyCode.F3)) showSkeleton = !showSkeleton;
        if (Input.GetKeyDown(KeyCode.Z)) { zoom = Mathf.Max(0.6f, zoom - 0.12f); FrameCamera(); }
        if (Input.GetKeyDown(KeyCode.X)) { zoom = Mathf.Min(2.5f, zoom + 0.12f); FrameCamera(); }
        if (Input.GetKeyDown(KeyCode.R))
        {
            KillAnimators();
            if (retarget != null) retarget.active = false;
        }

        // периодический лог замера
        measureTimer += Time.deltaTime;
        if (measureTimer > 5f)
        {
            measureTimer = 0f;
            if (source == Src.Wolf && measureFrames > 0)
                Debug.Log($"[Measure] avg={errDegAvg / measureFrames:F2}° " +
                          $"max={maxErrDeg:F2}° rms={rmsPctAvg / measureFrames:F2}% " +
                          $"motion={motionDeg:F1}°");
        }
    }

    void SelectIndex(int i)
    {
        if (source == Src.Wolf) { if (i >= wolfClips.Count) return; wolfIndex = i; }
        else { if (i >= humanClips.Count) return; humanIndex = i; }
        PlayCurrent();
    }

    void Step(int d)
    {
        if (source == Src.Wolf)
        {
            if (wolfClips.Count == 0) return;
            wolfIndex = (wolfIndex + d + wolfClips.Count) % wolfClips.Count;
        }
        else
        {
            if (humanClips.Count == 0) return;
            humanIndex = (humanIndex + d + humanClips.Count) % humanClips.Count;
        }
        PlayCurrent();
    }

    void JumpToIdle()
    {
        var list = source == Src.Wolf ? wolfClips : humanClips;
        int found = FindBestIdle(list);
        if (found < 0) { PlayCurrent(); return; }
        if (source == Src.Wolf) wolfIndex = found; else humanIndex = found;
        PlayCurrent();
    }

    static int FindBestIdle(List<AnimationClip> list)
    {
        int best = -1, bestScore = int.MinValue;
        for (int i = 0; i < list.Count; i++)
        {
            string n = list[i].name.ToLowerInvariant();
            if (!n.Contains("idle")) continue;
            int score = 0;
            if (n.Contains("_add")) score -= 100;
            if (n.Contains("loop")) score += 10;
            if (n.Contains("raceway")) score -= 30;
            if (n.Contains("scan") || n.Contains("thrash")) score -= 20;
            if (n.Contains("stun") || n.Contains("pep")) score -= 40;
            if (n.Contains("toidle")) score -= 50;
            if (score > bestScore) { bestScore = score; best = i; }
        }
        return best;
    }

    // ---------- камера ----------

    public void FrameCamera()
    {
        var cam = Camera.main;
        if (cam == null) return;

        float refHeight = 1.95f, refWidth = 1.30f, targetY = 0.88f;
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float vFov = cam.fieldOfView * Mathf.Deg2Rad;
        float hFov = 2f * Mathf.Atan(Mathf.Tan(vFov * 0.5f) * aspect);

        float needH = refHeight * zoom, needW = refWidth * zoom;
        float distV = (needH * 0.5f) / Mathf.Tan(vFov * 0.5f);
        float distH = (needW * 0.5f) / Mathf.Tan(hFov * 0.5f);
        float dist = Mathf.Max(distV, distH) * 1.18f + 0.25f;

        cam.transform.position = new Vector3(0.22f, targetY + 0.10f, -dist);
        cam.transform.LookAt(new Vector3(0f, targetY, 0f));
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = Mathf.Max(200f, dist * 10f);
    }

    void FrameCameraDelayed() => FrameCamera();

    static float HeightOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 1f;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return Mathf.Max(0.01f, b.size.y);
    }

    // ---------- HUD ----------

    void OnGUI()
    {
        var st = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13, richText = true,
            normal = { textColor = new Color(0.86f, 0.91f, 1f) }
        };

        var list = source == Src.Wolf ? wolfNames : humanNames;
        int idx = source == Src.Wolf ? wolfIndex : humanIndex;

        string title = source == Src.Wolf
            ? "<color=#ffb066><b>WOLF — волчья анимация (GLB → ретаргет на FBX)</b></color>"
            : "<color=#66ddff><b>HUMAN — родная анимация FBX</b></color>";

        string clip = (idx >= 0 && idx < list.Count) ? list[idx] : "—";
        if (clip.Length > 46) clip = clip.Substring(0, 46) + "…";

        string measure = "";
        if (showMeasure && source == Src.Wolf)
        {
            float a = measureFrames > 0 ? errDegAvg / measureFrames : 0f;
            float r = measureFrames > 0 ? rmsPctAvg / measureFrames : 0f;
            string color = a < 3f ? "#66dd88" : (a < 10f ? "#ffcc55" : "#ff6666");
            measure =
                $"\n<color={color}><b>ЗАМЕР В МИРОВЫХ КООРДИНАТАХ</b></color>\n" +
                $"Расхождение поворотов: <b>{errDeg:F2}°</b> (сред. {a:F2}°, макс {maxErrDeg:F2}°)\n" +
                $"RMS траекторий конечностей: <b>{r:F2}%</b> роста\n" +
                $"Амплитуда движения источника: {motionDeg:F1}°";
        }

        string head =
            "<b>ЭТАП 4 — FBX-мастер + волчьи анимации</b>\n" +
            $"{title}\n" +
            $"Клип [{idx + 1}/{list.Count}]: {clip}\n" +
            $"FBX-мастер: <b>{fbxBones}</b> костей (портировано с GLB: <b>{portedBones}</b>)\n" +
            $"Пар ретаргета: {(retarget != null ? retarget.pairCount : 0)}   " +
            $"{(paused ? "<color=#ffcc55>ПАУЗА</color>" : "▶")}" +
            measure + "\n" +
            "<b>Tab</b> вид · <b>1-9</b> клип · <b>Q/E</b>± · <b>I</b> idle · <b>Space</b> пауза · " +
            "<b>M</b> замер · <b>F1</b> сравнить · <b>Z/X</b> зум · <b>R</b> T-поза";

        float h = showMeasure && source == Src.Wolf ? 210f : 150f;
        GUI.Box(new Rect(12, 12, 620, h), GUIContent.none);
        GUI.Label(new Rect(24, 18, 600, h - 10f), head, st);

        // список клипов
        if (list.Count > 0)
        {
            float y = h + 26f;
            int rows = Mathf.Min(9, list.Count);
            GUI.Box(new Rect(12, y - 8, 620, rows * 18f + 14f), GUIContent.none);
            for (int i = 0; i < rows; i++)
            {
                bool cur = i == idx;
                var cs = new GUIStyle(st) { fontSize = 12 };
                cs.normal.textColor = cur ? new Color(1f, 0.95f, 0.4f) : new Color(0.72f, 0.78f, 0.88f);
                string nm = list[i];
                if (nm.Length > 62) nm = nm.Substring(0, 62) + "…";
                GUI.Label(new Rect(24, y + i * 18f, 600, 17f), $"{(cur ? "▶" : " ")} {i + 1}. {nm}", cs);
            }
        }

        if (showSkeleton) DrawSkeleton(masterRig, new Color(0.25f, 1f, 1f, 0.8f), 0.010f);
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
