using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ИГРОВОЕ УПРАВЛЕНИЕ ROXY.
///
/// Бездействие — анимированный IDLE.
/// Ходьба — WALK, с Shift — RUN.
/// Прыжок на месте — склейка Vent_Jump + Vent_Land.
/// Прыжок на бегу — серия Pounce. Фаза полёта: статичный кадр
///   PounceJump_Loop (клип длиной 0.00 с) + ПРОЦЕДУРНОЕ движение:
///   дуга подъёма, наклон корпуса, инерция вперёд.
/// Повороты — верх от волчьего Idle, ноги от людских поворотов (слой с маской).
///
/// Переходы: любой клип -> любой через CrossFade, поэтому Roxy
/// не телепортируется, а переносит конечности к 1-му кадру.
///
/// Управление:
///   W/S или ↑/↓   вперёд/назад
///   A/D или ←/→   поворот влево/вправо
///   Shift         бег
///   Space         прыжок
///   Tab           волчий / человеческий набор
///   правая кнопка мыши + движение — вращать камеру
///   колесо мыши   — зум
///   C             вернуть камеру за спину
/// </summary>
public class RoxyPlayerController : MonoBehaviour
{
    public enum Mode { Wolf, Human }

    [Header("Модель")]
    public GameObject model;
    public Animator animator;

    [Header("Скорости")]
    public float walkSpeed = 1.15f;
    public float runSpeed = 3.2f;
    public float turnSpeed = 130f;
    public float backSpeedFactor = 0.55f;
    [Tooltip("Множитель скорости при стрейфе")]
    public float strafeSpeedFactor = 0.9f;

    [Header("Прыжок на бегу")]
    [Tooltip("Начальная горизонтальная скорость, м/с")]
    public float jumpImpulse = 3.0f;
    [Tooltip("Затухание горизонтальной скорости, 1/с")]
    public float jumpDrag = 0.8f;
    [Tooltip("Длительность полёта, с")]
    public float jumpAirTime = 0.32f;
    [Tooltip("Высота дуги полёта, м")]
    public float jumpArcHeight = 0.42f;
    [Tooltip("Наклон корпуса в полёте, градусы")]
    public float jumpLean = 14f;

    [Header("Рывок (отдельно от прыжка)")]
    [Tooltip("Клавиша Q. Быстрый бросок вперёд по земле")]
    public float dashDistance = 4.2f;
    public float dashTime = 0.55f;
    [Tooltip("Клип рывка (волчий бег в замедлении даёт мелкую амплитуду)")]
    public string wolfDashClip = "Roxy_Run_LOOP";
    [Range(0.1f, 1f)] public float dashClipSpeed = 0.4f;

    [Header("Прыжок на месте")]
    public float ventJumpTime = 0.9f;
    public float ventLandTime = 0.8f;

    [Header("Переходы")]
    [Range(0.05f, 0.6f)] public float crossFade = 0.22f;
    [Range(0.05f, 0.5f)] public float turnCrossFade = 0.16f;

    [Header("Клипы — волчьи")]
    public string wolfIdle = "Roxy_Idle_LOOP";
    public string wolfWalk = "Roxy_Walk_LOOP";
    public string wolfRun = "Roxy_Run_LOOP";
    public string wolfVentJump = "Roxy_Vent_Jump";
    public string wolfVentLand = "Roxy_Vent_Land";
    public string wolfPounceAntic = "Glamrock_Roxy_PounceAntic";
    public string wolfPounceIn = "Glamrock_Roxy_PounceJump_In";
    [Tooltip("Клип полёта. PounceJump_Loop — статичный кадр 0.00 с")]
    public string wolfPounceLoop = "Glamrock_Roxy_PounceJump_Loop";
    public string wolfPounceLand = "Glamrock_Roxy_PounceLand";

    [Header("Тайминги замаха (чтобы видеть бросок)")]
    [Tooltip("Сколько держится замах/присед перед броском")]
    public float anticTime = 0.30f;
    [Tooltip("Сколько длится сам бросок (переход в горизонталь)")]
    public float leapTime = 0.26f;
    public string wolfTurnL = "Roxy_Walk_Look_L";
    public string wolfTurnR = "Roxy_Walk_Look_R";

    [Header("Клипы — людские (запечённые)")]
    public string humanIdle = "H_Dwarf_Idle";
    public string humanWalk = "H_Walking";
    public string humanRun = "H_Fast_Run";
    public string humanJump = "H_jump";
    public string humanJumpRun = "H_runJump";
    public string humanTurnL = "H_Left_Turn";
    public string humanTurnR = "H_Right_Turn";

    [Header("Стрейфы — людские")]
    public string humanStrafeWalkL = "H_left_strafe_walk";
    public string humanStrafeWalkR = "H_right_strafe_walk";
    public string humanStrafeL = "H_left_strafe";
    public string humanStrafeR = "H_right_strafe";

    [Header("Стрейфы — волчьи (взгляд в сторону)")]
    public string wolfStrafeWalkL = "Roxy_Walk_Look_L";
    public string wolfStrafeWalkR = "Roxy_Walk_Look_R";
    public string wolfStrafeL = "Roxy_Walk_Look_L";
    public string wolfStrafeR = "Roxy_Walk_Look_R";

    [Header("Скорость переключения режима")]
    [Range(0.03f, 0.4f)] public float modeSwitchFade = 0.10f;

    [Header("Лицо (слой talk, только кости лица)")]
    [Tooltip("Имя слоя в контроллере")]
    public string faceLayerName = "Face";
    [Tooltip("Клип, который играет только на лице в HUMAN-режиме")]
    public string faceClipName = "Roxy_PepTalk_Idle";
    [Tooltip("Включить анимацию лица в HUMAN-режиме")]
    public bool useFaceLayer = true;

    [Header("Альтернативный пак (fnaf_help_wanted_2)")]
    public GameObject altModel;
    public Animator altAnimator;
    public List<string> altClipNames = new List<string>();
    int altIndex = -1;

    [Header("Состояние")]
    public Mode mode = Mode.Wolf;

    [Tooltip("Разрешить переключение на людскую форму (Tab). " +
             "Выключено: в контроллере только волчьи клипы.")]
    public bool allowHumanForm = false;

    public bool showSkeleton;

    [Header("Проверка проблемных клипов")]
    [Tooltip("Ключевое слово для кнопки / (листать по одному)")]
    public string auditFilter = "raceway";

    // ----- внутреннее -----
    enum St { Idle, Walk, Run, JumpIdle, JumpRun, TurnL, TurnR }

    St state = St.Idle;
    bool busy;
    float hVel;
    Vector3 velDir;

    float yaw, pitch, roll;
    float baseY;
    int layerTurn;
    int layerFace;

    readonly List<string> available = new List<string>();

    void Start()
    {
        if (model == null || animator == null) { Debug.LogError("[Ctrl] нет модели/аниматора"); return; }

        foreach (var c in animator.runtimeAnimatorController.animationClips)
            if (!available.Contains(c.name)) available.Add(c.name);

        layerTurn = animator.GetLayerIndex("Turns");
        layerFace = animator.GetLayerIndex(faceLayerName);

        // Слой лица: стейт проигрывается сам (defaultState в контроллере),
        // вес выставляем каждый кадр в UpdateFaceLayer.
        if (layerFace >= 0 && useFaceLayer)
        {
            animator.SetLayerWeight(layerFace, 0f);
            Debug.Log($"[Ctrl] слой лица: индекс={layerFace}, " +
                      $"стейт={animator.GetCurrentAnimatorStateInfo(layerFace).shortNameHash != 0}");
        }
        else
        {
            Debug.Log($"[Ctrl] слой лица недоступен (индекс={layerFace})");
        }

        yaw = model.transform.eulerAngles.y;
        baseY = model.transform.position.y;

        // кость таза — по ней берём высоту прыжка из анимации.
        // Имена различаются: GLB-риг → Root_jnt_03_8, FBX-риг → Hips
        hipsBone = FindBone(model.transform, "Root_jnt_03_8")
                ?? FindBone(model.transform, "Hips")
                ?? FindBoneContains(model.transform, "Root_jnt")
                ?? FindBoneContains(model.transform, "hips");
        if (hipsBone != null)
        {
            hipsRestLocalY = model.transform.InverseTransformPoint(hipsBone.position).y;
            Debug.Log($"[Ctrl] таз: {hipsBone.name}, restY={hipsRestLocalY:F3}");
        }
        else Debug.LogWarning("[Ctrl] кость таза не найдена — прыжок будет без подъёма");

        // кости ступней — по ним держим пол.
        // ВАЖНО: IK-трекинги и jiggle не берём — у них длина ~116 и они
        // уводят модель в «стратосферу».
        foreach (var t in model.GetComponentsInChildren<Transform>())
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("ik") || n.Contains("tracking") || n.Contains("pv")
                || n.Contains("jiggle") || n.Contains("prop") || n.Contains("jumpscare"))
                continue;
            if (n.Contains("toe") || n.Contains("ankle") || n.Contains("foot"))
                footBones.Add(t);
        }

        // калибровка подошвы: разница между костью и реальным низом меша
        float restMeshMin = float.MaxValue;
        foreach (var r in model.GetComponentsInChildren<Renderer>())
            if (r.enabled && r.bounds.size.y > 0.01f)
                restMeshMin = Mathf.Min(restMeshMin, r.bounds.min.y);

        float restFootMin = float.MaxValue;
        foreach (var b in footBones)
            if (b != null) restFootMin = Mathf.Min(restFootMin, b.position.y);
        restFootMinY = restFootMin;

        if (restMeshMin != float.MaxValue && restFootMin != float.MaxValue)
            soleOffset = Mathf.Clamp(restFootMin - restMeshMin, 0f, 0.25f);

        Debug.Log($"[Ctrl] ступни: костей={footBones.Count}, " +
                  $"soleOffset={soleOffset:F3}");

        Debug.Log($"[Ctrl] клипов: {available.Count}, слой Turns={layerTurn}, " +
                  $"baseY={baseY:F3}");
        Play(wolfIdle, 0f);

        StartCoroutine(AutoShots());
    }

    // ---------- ввод ----------

    void Update()
    {
        if (animator == null) return;

        // вес слоя лица держим актуальным каждый кадр
        UpdateFaceLayer();

        // защита от «залипания» скорости: если сцена прервалась,
        // animator.speed мог остаться замедленным — возвращаем 1
        if (!busy && Mathf.Abs(animator.speed - 1f) > 0.001f)
            animator.speed = 1f;

        if (Input.GetKeyDown(KeyCode.Tab) && allowHumanForm)
        {
            mode = mode == Mode.Wolf ? Mode.Human : Mode.Wolf;
            // быстрый переход, чтобы трансформация не тянулась
            _fadeOverride = modeSwitchFade;
            if (!busy) { state = St.Idle; ApplyState(); }
            Debug.Log($"[Ctrl] режим: {mode}");
        }

        if (Input.GetKeyDown(KeyCode.F1)) showSkeleton = !showSkeleton;

        for (int i = 0; i < 9; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i)) ManualPick(i);

        // «/» — листать проблемные клипы по одному (по умолчанию Raceway)
        if (Input.GetKeyDown(KeyCode.Slash)) AuditStep(1);
        if (Input.GetKeyDown(KeyCode.Backslash)) AuditStep(-1);

        // M / N — листать пак fnaf_help_wanted_2, B — вернуться к основной модели
        if (Input.GetKeyDown(KeyCode.M)) AltStep(1);
        if (Input.GetKeyDown(KeyCode.N)) AltStep(-1);
        if (Input.GetKeyDown(KeyCode.B)) ExitAlt();

        if (busy) { ApplyTransform(); return; }

        HandleLocomotion();
    }

    void ApplyTransform()
    {
        if (model == null) return;
        model.transform.rotation = Quaternion.Euler(pitch, yaw, roll);
    }

    /// <summary>
    /// Не даёт ногам уйти под пол: если самая низкая точка меша оказалась
    /// ниже уровня земли, аккуратно поднимаем модель.
    /// </summary>
    void LateUpdate()
    {
        if (model == null || busy) return;

        float lowest = LowestFootY();
        if (float.IsNaN(lowest)) return;

        float lift = baseY + floorEpsilon - lowest;
        if (lift > 0.0005f)
        {
            var p = model.transform.position;
            model.transform.position = new Vector3(p.x, p.y + Mathf.Min(lift, 0.25f), p.z);
        }
    }

    /// <summary>
    /// Низ ступней по КОСТЯМ, а не по bounds скайнед-меша
    /// (bounds у скиннинга не пересчитываются и дают провал).
    /// </summary>
    float LowestFootY()
    {
        if (footBones == null || footBones.Count == 0) return float.NaN;

        float min = float.MaxValue;
        foreach (var b in footBones)
        {
            if (b == null) continue;
            if (b.position.y < min) min = b.position.y;
        }
        if (min == float.MaxValue) return float.NaN;

        return min - soleOffset;
    }

    readonly List<Transform> footBones = new List<Transform>();
    float soleOffset = 0.05f;

    Renderer[] _renderers;
    [Tooltip("Зазор над полом, чтобы ступни не резались")]
    public float floorEpsilon = 0.015f;

    void HandleLocomotion()
    {
        float fwd = 0f, turn = 0f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) fwd += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) fwd -= 1f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) turn -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) turn += 1f;

        bool running = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        if (Mathf.Abs(turn) > 0.01f)
            yaw += turn * turnSpeed * Time.deltaTime;

        // плавно возвращаем наклон в ноль
        pitch = Mathf.Lerp(pitch, 0f, Time.deltaTime * 6f);
        roll = Mathf.Lerp(roll, 0f, Time.deltaTime * 6f);
        model.transform.rotation = Quaternion.Euler(pitch, yaw, roll);
        model.transform.position = new Vector3(
            model.transform.position.x, baseY, model.transform.position.z);

        if (Input.GetKeyDown(KeyCode.Space))
        {
            if (Mathf.Abs(fwd) > 0.01f || running) StartCoroutine(JumpRunRoutine(fwd, running));
            else StartCoroutine(JumpIdleRoutine());
            return;
        }

        St want;
        if (Mathf.Abs(fwd) > 0.01f) want = running ? St.Run : St.Walk;
        else if (Mathf.Abs(turn) > 0.01f) want = turn > 0 ? St.TurnR : St.TurnL;
        else want = St.Idle;

        if (want != state) { state = want; ApplyState(); }

        if (Mathf.Abs(fwd) > 0.01f)
        {
            float speed = running ? runSpeed : walkSpeed;
            if (fwd < 0) speed *= backSpeedFactor;
            model.transform.position += model.transform.forward * (fwd * speed * Time.deltaTime);
        }
    }

    void ApplyState()
    {
        UpdateFaceLayer();

        // слой поворотов держим нулевым всегда, кроме людского поворота
        if (mode == Mode.Wolf) ClearTurnLayer();

        switch (state)
        {
            case St.Idle:
                Play(mode == Mode.Wolf ? wolfIdle : humanIdle, crossFade);
                SetTurnLayer(0f);
                break;
            case St.Walk:
                Play(mode == Mode.Wolf ? wolfWalk : humanWalk, crossFade);
                SetTurnLayer(0f);
                break;
            case St.Run:
                Play(mode == Mode.Wolf ? wolfRun : humanRun, crossFade);
                SetTurnLayer(0f);
                break;
            case St.TurnL: Turn(true); break;
            case St.TurnR: Turn(false); break;
        }
    }

    /// <summary>
    /// Поворот на месте.
    ///
    /// ВОЛЧЬЯ: играет свой клип прямо на базовом слое. Слой Turns не нужен —
    /// теперь в нём нет ни одного стейта, и включение веса ломало позу.
    ///
    /// ЛЮДСКАЯ: ноги из turn-клипа через слой, корпус из idle.
    /// </summary>
    void Turn(bool left)
    {
        if (mode == Mode.Wolf)
        {
            SetTurnLayer(0f);                       // слой не трогаем
            Play(left ? wolfTurnL : wolfTurnR, 0f); // мгновенно, без наложения
            return;
        }

        Play(humanIdle, crossFade);

        string clip = left ? humanTurnL : humanTurnR;
        if (layerTurn >= 0 && available.Contains(clip))
        {
            animator.CrossFade(clip, turnCrossFade, layerTurn);
            SetTurnLayer(1f);
        }
        else
        {
            SetTurnLayer(0f);
            Play(clip, turnCrossFade);
        }
    }

    /// <summary>Гасит слой поворотов (в нём сейчас нет стейтов).</summary>
    void ClearTurnLayer()
    {
        if (layerTurn >= 0 && animator.GetLayerWeight(layerTurn) > 0.01f)
            animator.SetLayerWeight(layerTurn, 0f);
    }

    void SetTurnLayer(float w)
    {
        if (layerTurn >= 0) animator.SetLayerWeight(layerTurn, w);
    }

    /// <summary>
    /// Лицо: только кости лица (маска FaceMask). Слой получает вес 1
    /// в HUMAN и 0 в WOLF. Вес ставим каждый кадр — надёжнее, чем один раз.
    /// </summary>
    void UpdateFaceLayer()
    {
        if (layerFace < 0 || !useFaceLayer) return;
        animator.SetLayerWeight(layerFace, mode == Mode.Human ? 1f : 0f);
    }

    // ---------- прыжки ----------

    IEnumerator JumpIdleRoutine()
    {
        busy = true;
        state = St.JumpIdle;

        // ОТКАТ: простой последовательный прыжок без процедурного подъёма.
        if (mode == Mode.Wolf)
        {
            Play(wolfVentJump, 0.12f);
            yield return new WaitForSeconds(ventJumpTime);
            Play(wolfVentLand, 0.16f);
            yield return new WaitForSeconds(ventLandTime);
        }
        else
        {
            Play(jumpIdleClip, 0.12f);
            yield return new WaitForSeconds(Mathf.Clamp(ClipLength(jumpIdleClip, 1.2f), 0.4f, 3f));
        }

        busy = false;
        state = St.Idle;
        ApplyState();
    }

    /// <summary>
    /// Проигрывает клип прыжка и поднимает модель ровно на столько,
    /// на сколько анимация оторвала стопы от земли.
    /// Пока стопы на полу — модель стоит; оторвались — взлетает.
    /// Так прыжок синхронизирован с моментом отрыва.
    /// </summary>
    IEnumerator PlayJumpClip(string clip, float fade, float maxLen)
    {
        Play(clip, fade);

        float len = Mathf.Clamp(ClipLength(clip, 1.2f), 0.3f, maxLen);
        Vector3 pos = model.transform.position;
        pos.y = baseY;
        model.transform.position = pos;

        float t = 0f;
        float maxLift = 0f;

        while (t < len)
        {
            t += Time.deltaTime;
            float lift = FootLift();
            if (lift > maxLift) maxLift = lift;

            pos.y = baseY + lift;
            model.transform.position = pos;
            yield return null;
        }

        model.transform.position = new Vector3(pos.x, baseY, pos.z);
        Debug.Log($"[Ctrl] {clip}: отрыв стоп {maxLift:F3} м, {len:F2} с");
    }

    /// <summary>На сколько стопы поднялись относительно rest (0 = на полу).</summary>
    float FootLift()
    {
        if (footBones == null || footBones.Count == 0 || restFootMinY == float.MaxValue)
            return 0f;

        float min = float.MaxValue;
        foreach (var b in footBones)
            if (b != null && b.position.y < min) min = b.position.y;

        if (min == float.MaxValue) return 0f;
        return Mathf.Max(0f, min - restFootMinY);
    }

    float restFootMinY = float.MaxValue;

    [Header("Прыжок на месте")]
    [Tooltip("Запечённый людской прыжок (старый, рабочий)")]
    public string jumpIdleClip = "H_Jumping";

    /// <summary>
    /// Насколько таз поднялся относительно rest-положения (в пространстве модели).
    /// Отрицательное значение = присед, положительное = отрыв от земли.
    /// </summary>
    float HipsLift()
    {
        if (hipsBone == null || model == null) return 0f;
        Vector3 local = model.transform.InverseTransformPoint(hipsBone.position);
        float raw = (local.y - hipsRestLocalY) * jumpLiftScale;

        // ОГРАНИЧЕНИЕ: Humanoid-ретаргет может задрать таз очень высоко,
        // и персонаж улетает за кадр. Держим подъём в разумных пределах.
        return Mathf.Clamp(raw, 0f, maxJumpHeight);
    }

    Transform hipsBone;
    float hipsRestLocalY;

    [Tooltip("Множитель подъёма по анимации")]
    public float jumpLiftScale = 1.0f;

    [Tooltip("Максимальная высота подъёма в прыжке, м")]
    public float maxJumpHeight = 0.85f;

    /// <summary>Длительность клипа по имени (с запасным значением).</summary>
    float ClipLength(string clipName, float fallback)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return fallback;
        string want = Norm(clipName);
        foreach (var c in animator.runtimeAnimatorController.animationClips)
            if (Norm(c.name) == want && c.length > 0.01f) return c.length;
        return fallback;
    }

    bool _landingStarted;
    [Tooltip("Высота прыжка на месте, м")]
    public float idleJumpHeight = 0.55f;

    IEnumerator JumpRunRoutine(float fwd, bool running)
    {
        busy = true;
        state = St.JumpRun;

        float dir = fwd >= 0 ? 1f : -1f;
        hVel = jumpImpulse * (running ? 1f : 0.7f);

        Vector3 startPos = model.transform.position;
        float startYaw = yaw;

        // ---- ФАЗА 1: замах (видно, как она приседает и собирается) ----
        Play(mode == Mode.Wolf ? wolfPounceAntic : humanJumpRun, 0.12f);
        float at = 0f;
        while (at < anticTime)
        {
            at += Time.deltaTime;
            float k = Mathf.Clamp01(at / anticTime);
            // лёгкое проседание корпуса на замахе
            pitch = -Mathf.Sin(k * Mathf.PI) * 6f;
            model.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            yield return null;
        }

        // ---- ФАЗА 2: бросок (переход из вертикали в горизонталь) ----
        Play(mode == Mode.Wolf ? wolfPounceIn : humanJumpRun, 0.08f);
        float lt = 0f;
        while (lt < leapTime)
        {
            lt += Time.deltaTime;
            float k = Mathf.Clamp01(lt / leapTime);
            pitch = Mathf.Lerp(0f, jumpLean, k);
            // модель приподнимается, отталкиваясь
            model.transform.position = new Vector3(
                model.transform.position.x,
                baseY + Mathf.Sin(k * Mathf.PI * 0.5f) * (jumpArcHeight * 0.55f),
                model.transform.position.z);
            model.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

            // начинаем движение вперёд уже на отталкивании
            model.transform.position += model.transform.forward *
                                        (dir * hVel * Time.deltaTime);
            hVel -= hVel * jumpDrag * Time.deltaTime;
            yield return null;
        }

        // ---- ПОЛЁТ: статичный кадр, но максимально коротко ----
        Play(mode == Mode.Wolf ? wolfPounceLoop : humanJumpRun, 0.08f);
        if (animator != null) animator.speed = 1f;

        float t = 0f;
        Vector3 pos = model.transform.position;

        while (t < jumpAirTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / jumpAirTime);      // 0..1

            // горизонталь с затуханием
            pos += model.transform.forward * (dir * hVel * Time.deltaTime);
            hVel -= hVel * jumpDrag * Time.deltaTime;

            // вертикальная дуга: подъём -> вершина -> спуск
            float arc = Mathf.Sin(k * Mathf.PI) * jumpArcHeight;
            pos.y = baseY + arc;

            // наклон: вперёд на подъёме, выравнивание к приземлению
            pitch = Mathf.Sin(k * Mathf.PI) * jumpLean;
            roll = Mathf.Sin(k * Mathf.PI * 2f) * 4f;      // лёгкий крен

            model.transform.position = pos;
            model.transform.rotation = Quaternion.Euler(pitch, yaw, roll);

            yield return null;
        }

        // ---- приземление ----
        if (animator != null) animator.speed = 1f;
        model.transform.position = new Vector3(pos.x, baseY, pos.z);
        pitch = 0f; roll = 0f;
        model.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        Play(mode == Mode.Wolf ? wolfPounceLand : humanIdle, 0.20f);
        yield return new WaitForSeconds(0.5f);

        busy = false;
        state = St.Idle;
        ApplyState();

        Debug.Log($"[Ctrl] прыжок: пролетел {Vector3.Distance(startPos, model.transform.position):F2} м");
    }

    /// <summary>Рывок: быстрый бросок по земле с мелкой анимацией бега.</summary>
    IEnumerator DashRoutine(float dir)
    {
        busy = true;

        Vector3 start = model.transform.position;
        float travelled = 0f;

        Play(mode == Mode.Wolf ? wolfDashClip : humanRun, 0.10f);
        if (animator != null) animator.speed = dashClipSpeed;

        float t = 0f;
        while (t < dashTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dashTime);

            // скорость по кривой: резкий старт, плавное торможение
            float speed = (dashDistance / dashTime) * Mathf.Pow(1f - k, 0.6f) * 1.6f;
            Vector3 step = model.transform.forward * (dir * speed * Time.deltaTime);
            model.transform.position += step;
            travelled += step.magnitude;

            // лёгкий наклон вперёд во время броска
            pitch = Mathf.Sin(k * Mathf.PI) * (jumpLean * 0.8f);
            model.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

            yield return null;
        }

        if (animator != null) animator.speed = 1f;
        pitch = 0f;
        model.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        model.transform.position = new Vector3(
            model.transform.position.x, baseY, model.transform.position.z);

        busy = false;
        state = St.Idle;
        ApplyState();

        Debug.Log($"[Ctrl] рывок: {travelled:F2} м");
    }

    // ---------- альтернативный пак fnaf_help_wanted_2 ----------

    /// <summary>Листает клипы второго пака на отдельной модели.</summary>
    void AltStep(int dir)
    {
        if (altModel == null || altAnimator == null || altClipNames.Count == 0)
        {
            Debug.Log("[Ctrl] альтернативный пак не подключён");
            return;
        }

        busy = false;
        StopAllCoroutines();

        model?.SetActive(false);
        altModel.SetActive(true);

        altIndex = (altIndex + dir + altClipNames.Count) % altClipNames.Count;
        string clip = altClipNames[altIndex];

        altAnimator.enabled = true;
        altAnimator.speed = 1f;
        altAnimator.Play(clip, 0, 0f);

        Debug.Log($"[Ctrl] ALT {altIndex + 1}/{altClipNames.Count}: {clip}");
    }

    void ExitAlt()
    {
        if (altModel != null) altModel.SetActive(false);
        if (model != null) model.SetActive(true);
        altIndex = -1;
        state = St.Idle;
        ApplyState();
        Debug.Log("[Ctrl] вернулись к основной модели");
    }

    // ---------- утилиты ----------
    string Resolve(string clip)
    {
        if (string.IsNullOrEmpty(clip)) return null;
        if (available.Contains(clip)) return clip;

        // сравнение без учёта регистра, пробелов, подчёркиваний и дефисов
        string want = Norm(clip);
        foreach (var c in available)
            if (Norm(c) == want) return c;

        foreach (var c in available)
            if (Norm(c).Contains(want)) return c;

        Debug.LogWarning($"[Ctrl] клип не найден: '{clip}'");
        return null;
    }

    static string Norm(string s) =>
        s == null ? "" : s.ToLowerInvariant().Replace("_", "").Replace(" ", "").Replace("-", "");

    static Transform FindBone(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (t.name == name) return t;
        return null;
    }

    static Transform FindBoneContains(Transform root, string part)
    {
        string p = part.ToLowerInvariant();
        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (t.name.ToLowerInvariant().Contains(p)) return t;
        return null;
    }

    void Play(string clip, float fade)
    {
        if (animator == null) return;
        string c = Resolve(clip);
        if (string.IsNullOrEmpty(c)) return;
        if (animator.speed != 1f) animator.speed = 1f;

        if (_fadeOverride > 0f) { fade = _fadeOverride; _fadeOverride = -1f; }

        if (fade <= 0f) animator.Play(c, 0, 0f);
        else animator.CrossFade(c, fade, 0);
    }

    float _fadeOverride = -1f;
    string _currentClip;

    void ManualPick(int i)
    {
        if (available.Count == 0) return;
        var clip = available[Mathf.Min(i, available.Count - 1)];
        Play(clip, crossFade);
        Debug.Log($"[Ctrl] вручную: {clip}");
    }

    // ---------- проверка проблемных клипов ----------

    readonly List<string> auditList = new List<string>();
    int auditIndex = -1;

    void BuildAuditList()
    {
        auditList.Clear();
        string key = (auditFilter ?? "").ToLowerInvariant();
        foreach (var c in available)
            if (c.ToLowerInvariant().Contains(key)) auditList.Add(c);
        auditList.Sort();
        Debug.Log($"[Ctrl] найдено по '{auditFilter}': {auditList.Count}");
        foreach (var c in auditList) Debug.Log($"    {c}");
    }

    /// <summary>Листает клипы из фильтра (по умолчанию Raceway) по одному.</summary>
    void AuditStep(int dir)
    {
        if (auditList.Count == 0) BuildAuditList();
        if (auditList.Count == 0) { Debug.Log($"[Ctrl] нет клипов по '{auditFilter}'"); return; }

        auditIndex = (auditIndex + dir + auditList.Count) % auditList.Count;
        string clip = auditList[auditIndex];

        busy = false;
        StopAllCoroutines();
        StartCoroutine(AuditPlayback(clip));
    }

    IEnumerator AuditPlayback(string clip)
    {
        animator.enabled = true;
        animator.speed = 1f;
        animator.Play(clip, 0, 0f);

        float len = 0f;
        foreach (var c in animator.runtimeAnimatorController.animationClips)
            if (c.name == clip) { len = c.length; break; }

        Debug.Log($"[Ctrl] ПРОВЕРКА {auditIndex + 1}/{auditList.Count}: {clip} ({len:F2}s)");

        // Клипы Raceway содержат перемещение по локации — персонаж «уезжает»
        // к горизонту. Держим его у камеры, компенсируя горизонталь таза.
        Vector3 origin = model != null ? model.transform.position : Vector3.zero;
        float t = 0f;
        float playLen = Mathf.Clamp(len, 0.4f, 6f);

        while (t < playLen)
        {
            t += Time.deltaTime;
            CenterOnHips(origin);
            yield return null;
        }

        if (model != null) model.transform.position = origin;

        state = St.Idle;
        ApplyState();
    }

    /// <summary>Держит таз над исходной точкой, чтобы клип не уезжал.</summary>
    void CenterOnHips(Vector3 origin)
    {
        if (model == null || hipsBone == null) return;

        Vector3 local = model.transform.InverseTransformPoint(hipsBone.position);
        model.transform.position = new Vector3(
            origin.x - local.x,
            model.transform.position.y,
            origin.z - local.z);
    }

    // ---------- автоснимки ----------

    IEnumerator AutoShots()
    {
        yield return new WaitForSeconds(2.0f);
        Shot("01_idle");

        Play(mode == Mode.Wolf ? wolfWalk : humanWalk, crossFade);
        yield return new WaitForSeconds(1.2f);
        Shot("02_walk");

        Play(mode == Mode.Wolf ? wolfRun : humanRun, crossFade);
        yield return new WaitForSeconds(1.2f);
        Shot("03_run");

        Play(mode == Mode.Wolf ? wolfIdle : humanIdle, crossFade);
        yield return new WaitForSeconds(0.7f);

        var ji = StartCoroutine(JumpIdleRoutine());
        yield return new WaitForSeconds(0.55f);     // середина дуги
        Shot("04_jump_idle");
        yield return ji;
        yield return new WaitForSeconds(0.3f);

        // прыжок на бегу: ловим момент броска (переход в горизонталь)
        var jr = StartCoroutine(JumpRunRoutine(1f, true));
        yield return new WaitForSeconds(anticTime + leapTime * 0.8f);
        Shot("05_jump_run_air");
        yield return jr;
        yield return new WaitForSeconds(0.3f);

        // ---- ПОВОРОТЫ A/D (волчьи) ----
        state = St.TurnL; ApplyState();
        yield return new WaitForSeconds(0.5f);
        Shot("05b_turn_left");

        state = St.TurnR; ApplyState();
        yield return new WaitForSeconds(0.5f);
        Shot("05c_turn_right");

        state = St.Idle; ApplyState();
        yield return new WaitForSeconds(0.3f);

        // ---- HUMAN ----
        mode = Mode.Human;
        state = St.Idle;
        ApplyState();
        yield return new WaitForSeconds(1.3f);
        Shot("06_human_idle");

        Play(humanWalk, crossFade);
        yield return new WaitForSeconds(1.2f);
        Shot("07_human_walk");

        Play(humanRun, crossFade);
        yield return new WaitForSeconds(1.1f);
        Shot("08_human_run");

        Play(humanJump, crossFade);
        yield return new WaitForSeconds(0.9f);
        Shot("09_human_jump");

        Play(humanIdle, crossFade);
        yield return new WaitForSeconds(0.6f);
        if (layerTurn >= 0 && available.Contains(humanTurnR))
        {
            animator.CrossFade(humanTurnR, turnCrossFade, layerTurn);
            SetTurnLayer(1f);
        }
        yield return new WaitForSeconds(1.0f);
        Shot("10_human_turn");

        // ---- проверка вращения камеры ----
        var follow = Object.FindFirstObjectByType<FollowCamera>();
        if (follow != null)
        {
            follow.RotateBy(95f, 10f);
            yield return new WaitForSeconds(1.2f);
            Shot("11_camera_rotated");

            follow.RotateBy(-95f, -10f);
            yield return new WaitForSeconds(1.0f);
            Shot("12_camera_back");

            Debug.Log($"[Ctrl] камера: вращение проверено (rotatedByMouse={follow.rotatedByMouse})");
        }
        else Debug.LogWarning("[Ctrl] FollowCamera не найдена");

        Debug.Log("[Ctrl] автоснимки готовы (wolf + human + camera)");

        // ---- проверка второго пака ----
        if (altClipNames.Count > 0)
        {
            yield return new WaitForSeconds(0.4f);
            AltStep(1);
            yield return new WaitForSeconds(1.2f);
            Shot("13_alt_pack");
            AltStep(1);
            yield return new WaitForSeconds(1.0f);
            Shot("14_alt_pack2");
            ExitAlt();
            yield return new WaitForSeconds(0.6f);
            Shot("15_back_to_main");
            Debug.Log("[Ctrl] пак fnaf2 проверен");
        }
    }

    void Shot(string name)
    {
        string path = $"C:/SAIRON/Roxy/Docs/screens/game_{name}.png";
        UnityEngine.ScreenCapture.CaptureScreenshot(path);
        Debug.Log($"[Ctrl] снимок: {path}");
    }

    // ---------- HUD ----------

    void OnGUI()
    {
        var st = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14, richText = true,
            normal = { textColor = new Color(0.86f, 0.91f, 1f) }
        };

        string head =
            "<b>ROXY — управление игроком</b>\n" +
            $"Режим: <b>{(mode == Mode.Wolf ? "WOLF" : "HUMAN")}</b> (Tab)   " +
            $"Состояние: <b>{state}</b>{(busy ? "  <color=#ffcc55>сцена</color>" : "")}\n" +
            $"Клипов: {available.Count}\n" +
            "<b>W/S</b> ходьба · <b>Shift</b> бег · <b>Space</b> прыжок · <b>A/D</b> поворот\n" +
            "<b>ПКМ+мышь</b> камера · <b>, . ; '</b> камера с клавиатуры · <b>колесо</b> зум · " +
            "<b>C</b> за спину · <b>Tab</b> режим\n" +
            $"<b>/</b> проверка «{auditFilter}»: " +
            (auditIndex >= 0 && auditIndex < auditList.Count
                ? $"<b>{auditIndex + 1}/{auditList.Count}</b> {ShortName(auditList[auditIndex])}"
                : $"нажмите / (найдено {auditList.Count})") + "\n" +
            (altClipNames.Count > 0
                ? (altIndex >= 0
                    ? $"<b>M/N</b> пак fnaf2: <b>{altIndex + 1}/{altClipNames.Count}</b> {ShortName(altClipNames[altIndex])}  (<b>B</b> назад)"
                    : $"<b>M</b> — пак fnaf_help_wanted_2 (клипов {altClipNames.Count})")
                : "<b>M</b> — пак fnaf2 не подключён");

        float h = 138f;
        GUI.Box(new Rect(12, 12, 640, h), GUIContent.none);
        GUI.Label(new Rect(24, 18, 620, h - 10f), head, st);
    }

    static string ShortName(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.Replace("RIG_Glamrock_Roxy|", "").Replace("_RIG_Glamrock_Roxy", "");
        if (s.Length > 46) s = s.Substring(0, 46) + "…";
        return s;
    }
}
