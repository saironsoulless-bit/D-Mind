using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// ЭТАП 3 — Единый мастер-скелет со всеми игровыми костями,
/// на котором проигрываются И людские (FBX), И игровые (GLB) анимации.
///
/// Мастер-скелет = GLB (137 костей): глаза, веки, челюсть, уши, пальцы,
/// хвост, волосы, jiggle-цепочки — всё сохранено.
///
/// Два источника анимации:
///   Game  — Animator на мастер-скелете, родные клипы
///   Human — Animator на скрытом FBX-риге + ретаргет вращений на мастер
///
/// Клавиши:
///   Tab      переключить Human / Game
///   1..9     выбрать клип
///   Q / E    предыдущий / следующий
///   Space    пауза
///   F1       показать рядом FBX-тело в T-позе
///   F2       отчёт
///   F3       скелет
///   R        T-поза
///   Z / X    приблизить / отдалить
/// </summary>
public class RoxyAnimPlayer : MonoBehaviour
{
    public enum AnimSource { Human, Game }

    [Header("Мастер-скелет (GLB, 137 костей)")]
    public GameObject masterRig;
    public Animator masterAnimator;
    public RuntimeAnimatorController gameController;

    [Header("Скрытый FBX-риг для людских анимаций")]
    public GameObject humanSourceRig;
    public Animator humanAnimator;
    public RuntimeAnimatorController humanController;
    public RetargetAnimator retarget;

    [Header("Сравнение")]
    public GameObject compareFbxBody;

    [Header("Клипы (для списка и переключения)")]
    public List<AnimationClip> humanClips = new List<AnimationClip>();
    public List<AnimationClip> gameClips = new List<AnimationClip>();

    [Header("Состояние")]
    public AnimSource source = AnimSource.Human;
    public int humanIndex = 0;
    public int gameIndex = 0;
    public bool paused = false;
    public bool compareMode = false;
    public bool showSkeleton = false;
    public float zoom = 1.25f;

    private readonly List<string> humanNames = new List<string>();
    private readonly List<string> gameNames = new List<string>();
    private string report = "";

    private int masterBoneCount, humanBoneCount, mappedPairs;
    private List<string> missingGameBones = new List<string>();
    private float diagTimer;

    void Start()
    {
        // гарантируем оконный режим (иначе окно открывается на весь экран)
        Screen.SetResolution(1280, 720, FullScreenMode.Windowed);

        if (masterRig == null) { Debug.LogError("[Player] нет masterRig"); return; }

        if (masterAnimator == null) masterAnimator = masterRig.GetComponentInChildren<Animator>();
        if (humanAnimator == null && humanSourceRig != null)
            humanAnimator = humanSourceRig.GetComponentInChildren<Animator>();

        masterBoneCount = masterRig.GetComponentsInChildren<Transform>().Length;
        if (humanSourceRig != null)
            humanBoneCount = humanSourceRig.GetComponentsInChildren<Transform>().Length;

        humanNames.Clear();
        foreach (var c in humanClips) humanNames.Add(c != null ? c.name : "—");
        gameNames.Clear();
        foreach (var c in gameClips) gameNames.Add(c != null ? c.name : "—");

        SetupAnimators();
        BuildRetarget();
        VerifyBones();

        // стартуем с IDLE — это базовая анимация в обоих режимах
        JumpToIdle();
        FrameCamera();
    }

    void SetupAnimators()
    {
        // мастер: игровые клипы
        if (masterAnimator != null && gameController != null)
        {
            masterAnimator.runtimeAnimatorController = gameController;
            masterAnimator.applyRootMotion = false;
            masterAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        // источник: людские клипы
        if (humanAnimator != null && humanController != null)
        {
            humanAnimator.runtimeAnimatorController = humanController;
            humanAnimator.applyRootMotion = false;
            humanAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        Debug.Log($"[Player] аниматоры: master={(masterAnimator != null)} human={(humanAnimator != null)}");
    }

    void BuildRetarget()
    {
        if (retarget == null || humanSourceRig == null || masterRig == null) return;

        // оба рига в rest-позе
        if (masterAnimator != null) { masterAnimator.enabled = false; masterAnimator.Rebind(); }
        if (humanAnimator != null) { humanAnimator.enabled = false; humanAnimator.Rebind(); }

        retarget.sourceRig = humanSourceRig;
        retarget.targetRig = masterRig;
        retarget.Build();
        mappedPairs = retarget.PairCount;
    }

    void VerifyBones()
    {
        if (retarget != null) missingGameBones = retarget.VerifyGameOnlyBones();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== СОВМЕСТИМОСТЬ СКЕЛЕТОВ ===");
        sb.AppendLine($"Мастер-скелет (GLB): {masterBoneCount} трансформов");
        sb.AppendLine($"FBX-источник: {humanBoneCount} трансформов");
        sb.AppendLine($"Пар для ретаргета: {mappedPairs}");
        sb.AppendLine($"Игровых костей: {RoxyBoneMap.GameOnlyBones.Length}, " +
                      $"отсутствует: {missingGameBones.Count}");
        if (missingGameBones.Count > 0) sb.AppendLine("  " + string.Join(", ", missingGameBones));
        sb.AppendLine($"Людских клипов: {humanClips.Count}, игровых: {gameClips.Count}");
        report = sb.ToString();
        Debug.Log(report);
    }

    // ---------- воспроизведение ----------

    public void PlayCurrent()
    {
        if (source == AnimSource.Game) PlayGame(); else PlayHuman();
        Invoke(nameof(FrameCameraDelayed), 0.12f);
    }

    void PlayGame()
    {
        if (gameClips.Count == 0) return;
        gameIndex = Mathf.Clamp(gameIndex, 0, gameClips.Count - 1);

        // людской источник выключаем, ретаргет тоже
        if (humanAnimator != null) humanAnimator.enabled = false;
        if (retarget != null) { retarget.enabledRetarget = false; retarget.ResetToRest(); }

        if (masterAnimator != null)
        {
            masterAnimator.enabled = true;
            masterAnimator.speed = paused ? 0f : 1f;
            masterAnimator.Play(gameClips[gameIndex].name, 0, 0f);
        }
        Debug.Log($"[Player] GAME -> {gameClips[gameIndex].name}");
    }

    void PlayHuman()
    {
        if (humanClips.Count == 0) return;
        humanIndex = Mathf.Clamp(humanIndex, 0, humanClips.Count - 1);

        // мастер-аниматор глушим, позу задаёт ретаргет
        if (masterAnimator != null) masterAnimator.enabled = false;

        if (humanAnimator != null)
        {
            humanAnimator.enabled = true;
            humanAnimator.speed = paused ? 0f : 1f;
            humanAnimator.Play(humanClips[humanIndex].name, 0, 0f);
        }
        if (retarget != null) retarget.enabledRetarget = true;

        Debug.Log($"[Player] HUMAN -> {humanClips[humanIndex].name}");
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            source = source == AnimSource.Human ? AnimSource.Game : AnimSource.Human;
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
            if (humanAnimator != null) humanAnimator.speed = paused ? 0f : 1f;
        }

        if (Input.GetKeyDown(KeyCode.F1))
        {
            compareMode = !compareMode;
            if (compareFbxBody != null) compareFbxBody.SetActive(compareMode);
        }
        if (Input.GetKeyDown(KeyCode.F2)) Debug.Log(report);
        if (Input.GetKeyDown(KeyCode.F3)) showSkeleton = !showSkeleton;
        if (Input.GetKeyDown(KeyCode.Z)) { zoom = Mathf.Max(0.6f, zoom - 0.12f); FrameCamera(); }
        if (Input.GetKeyDown(KeyCode.X)) { zoom = Mathf.Min(3f, zoom + 0.12f); FrameCamera(); }
        if (Input.GetKeyDown(KeyCode.R))
        {
            if (masterAnimator != null) { masterAnimator.enabled = false; masterAnimator.Rebind(); }
            if (humanAnimator != null) { humanAnimator.enabled = false; humanAnimator.Rebind(); }
            if (retarget != null) { retarget.ResetToRest(); retarget.enabledRetarget = false; }
        }

        // периодическая диагностика
        diagTimer += Time.deltaTime;
        if (diagTimer > 2f)
        {
            diagTimer = 0f;
            if (source == AnimSource.Human && retarget != null)
            {
                float motion = retarget.SourceMotionAmount();
                Debug.Log($"[Diag] HUMAN srcMotion={motion:F1}° applied={retarget.LastApplied}/{mappedPairs}");
            }
        }
    }

    void SelectIndex(int i)
    {
        if (source == AnimSource.Human) { if (i >= humanClips.Count) return; humanIndex = i; }
        else { if (i >= gameClips.Count) return; gameIndex = i; }
        PlayCurrent();
    }

    void Step(int d)
    {
        if (source == AnimSource.Human)
        {
            if (humanClips.Count == 0) return;
            humanIndex = (humanIndex + d + humanClips.Count) % humanClips.Count;
        }
        else
        {
            if (gameClips.Count == 0) return;
            gameIndex = (gameIndex + d + gameClips.Count) % gameClips.Count;
        }
        PlayCurrent();
    }

    /// <summary>Перейти к IDLE текущего вида.</summary>
    public void JumpToIdle()
    {
        var list = source == AnimSource.Human ? humanClips : gameClips;
        int found = FindBestIdle(list);
        if (found < 0) return;
        if (source == AnimSource.Human) humanIndex = found; else gameIndex = found;
        PlayCurrent();
        Debug.Log($"[Player] IDLE -> {list[found].name}");
    }

    /// <summary>
    /// Ищет базовый IDLE. Отбрасывает аддитивные клипы (_add), где поза
    /// задаётся относительно предыдущей и в одиночку выглядит перевёрнутой.
    /// </summary>
    static int FindBestIdle(List<AnimationClip> list)
    {
        int best = -1, bestScore = int.MinValue;

        for (int i = 0; i < list.Count; i++)
        {
            string n = list[i].name.ToLowerInvariant();
            if (!n.Contains("idle")) continue;

            int score = 0;
            if (n.Contains("_add")) score -= 100;          // аддитивный — хуже всех
            if (n.Contains("loop")) score += 10;
            if (n.Contains("raceway")) score -= 30;
            if (n.Contains("scan") || n.Contains("thrash")) score -= 20;
            if (n.Contains("stun") || n.Contains("pep")) score -= 40;
            if (n.Contains("toidle")) score -= 50;
            if (n.EndsWith("_idle") || n.Contains("_idle_")) score += 5;

            if (score > bestScore) { bestScore = score; best = i; }
        }
        return best;
    }

    /// <summary>Отфильтровать клипы, которые не годятся для одиночного проигрывания.</summary>
    public static List<AnimationClip> FilterPlayable(List<AnimationClip> src)
    {
        var ok = new List<AnimationClip>();
        foreach (var c in src)
        {
            if (c == null) continue;
            string n = c.name.ToLowerInvariant();
            // аддитивные клипы задают только дельту — без базовой позы выглядят сломанными
            if (n.Contains("_add")) continue;
            ok.Add(c);
        }
        return ok;
    }

    // ---------- камера ----------

    public void FrameCamera()
    {
        var cam = Camera.main;
        if (cam == null) return;

        // Фиксированное кадрирование: не зависит от текущей позы,
        // поэтому кадр не «прыгает» при смене анимации.
        const float refHeight = 1.95f;   // рост + запас на поднятые руки
        const float refWidth = 1.30f;
        float targetY = 0.88f;

        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float vFov = cam.fieldOfView * Mathf.Deg2Rad;
        float hFov = 2f * Mathf.Atan(Mathf.Tan(vFov * 0.5f) * aspect);

        // нужный видимый размер с запасом
        float needH = refHeight * zoom;
        float needW = refWidth * zoom;

        float distV = (needH * 0.5f) / Mathf.Tan(vFov * 0.5f);
        float distH = (needW * 0.5f) / Mathf.Tan(hFov * 0.5f);
        float dist = Mathf.Max(distV, distH) * 1.18f + 0.25f;

        Vector3 target = new Vector3(0f, targetY, 0f);
        cam.transform.position = new Vector3(0.22f, targetY + 0.10f, -dist);
        cam.transform.LookAt(target);
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = Mathf.Max(200f, dist * 10f);
    }

    void FrameCameraDelayed() => FrameCamera();

    // ---------- HUD ----------

    void OnGUI()
    {
        var st = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14, richText = true,
            normal = { textColor = new Color(0.86f, 0.91f, 1f) }
        };

        var list = source == AnimSource.Human ? humanNames : gameNames;
        int idx = source == AnimSource.Human ? humanIndex : gameIndex;

        string title = source == AnimSource.Human
            ? "<color=#66ddff><b>HUMAN — людская анимация (FBX → ретаргет)</b></color>"
            : "<color=#ffb066><b>GAME — игровая анимация (родная)</b></color>";

        string clipName = (idx >= 0 && idx < list.Count) ? list[idx] : "—";
        if (clipName.Length > 50) clipName = clipName.Substring(0, 50) + "…";

        string body =
            "<b>ЭТАП 3 — Единый скелет Roxy</b>\n" +
            $"{title}\n" +
            $"Клип [{idx + 1}/{list.Count}]: {clipName}\n" +
            $"Мастер-скелет: <b>{masterBoneCount}</b> трансформов\n" +
            $"Игровых костей сохранено: " +
            $"<b>{RoxyBoneMap.GameOnlyBones.Length - missingGameBones.Count}/{RoxyBoneMap.GameOnlyBones.Length}</b> " +
            $"(глаза, рот, пальцы, хвост)\n" +
            $"Ретаргет-пар: {mappedPairs}   " +
            $"{(paused ? "<color=#ffcc55>ПАУЗА</color>" : "▶")}\n" +
            "<b>Tab</b> вид · <b>1-9</b> клип · <b>Q/E</b> ± · <b>PgUp/PgDn</b> ±10 · " +
            "<b>I</b> idle · <b>Space</b> пауза · <b>F1</b> сравнить · <b>Z/X</b> зум · <b>R</b> T-поза";

        GUI.Box(new Rect(12, 12, 600, 150), GUIContent.none);
        GUI.Label(new Rect(24, 20, 580, 138), body, st);

        if (list.Count > 0)
        {
            float y = 178f;
            int rows = Mathf.Min(9, list.Count);
            GUI.Box(new Rect(12, y - 8, 600, rows * 19f + 16f), GUIContent.none);
            for (int i = 0; i < rows; i++)
            {
                bool cur = i == idx;
                var cs = new GUIStyle(st) { fontSize = 13 };
                cs.normal.textColor = cur ? new Color(1f, 0.95f, 0.4f) : new Color(0.72f, 0.78f, 0.88f);
                string nm = list[i];
                if (nm.Length > 62) nm = nm.Substring(0, 62) + "…";
                GUI.Label(new Rect(24, y + i * 19f, 580, 18f), $"{(cur ? "▶" : " ")} {i + 1}. {nm}", cs);
            }
        }

        if (showSkeleton) DrawSkeleton(masterRig, new Color(0.25f, 1f, 1f, 0.8f), 0.012f);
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
