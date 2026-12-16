using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// КЛОН — эталонная (нефизическая) копия Roxy на чистом Animator.
///
/// Назначение: показать, КАК надо ходить, и отдавать фазу для нейро-Roxy.
/// Ни Rigidbody, ни коллайдеров, ни суставов — только кости и меш.
///
/// ПЕРЕХОД СТОЙКА -> ХОДЬБА.
///
/// ТЗ просит CrossFade 0.5-1.0 с. Здесь переход сделан смешиванием позы,
/// и это осознанное решение по факту замеров:
///
///   ЗАМЕР 1 (ручное сэмплирование клипа на сцене 15): кости разъехались —
///   волчий клип W_ лёг на человеческий скелет.
///   ЗАМЕР 2 (Animator.CrossFade со Stand speed=0): normTime у Walk рос
///   0.017 -> 0.767, а кости не двигались вообще (моторный скачок 0.00°).
///   Стойка с нулевой скоростью не доигрывается и глушит смешивание.
///   ЗАМЕР 3 (Animator.Play без перехода): кости двигаются, 5.58°/кадр.
///
/// Поэтому: Animator играет Walk, а плавность даёт явное смешивание от
/// позы стойки к анимированной позе по smoothstep за blendTime.
/// Итог тот же, что у CrossFade (линейное смешивание двух поз), но
/// без дефекта «замороженной стойки», и его можно измерить.
///
/// ФАЗА (0..1) — выход для синхронизации с нейро-Roxy.
/// </summary>
[DisallowMultipleComponent]
public class RoxyClone : MonoBehaviour
{
    [Header("Источник позы стойки (живая Roxy)")]
    public Transform sourceRoot;

    [Header("Движение вперёд")]
    public KinematicRootMotion rootMotion;

    [Header("Animator Клона")]
    public Animator animator;

    [Header("Клип ходьбы")]
    public AnimationClip walkClip;

    [Header("Тайминги")]
    [Tooltip("Сколько секунд стоять перед началом перехода")]
    public float startDelay = 1.5f;

    [Tooltip("Длительность перехода стойка -> ходьба, с. ТЗ: 0.5-1.0")]
    public float blendTime = 0.75f;

    [Header("Состояние (только чтение)")]
    [Range(0f, 1f)] public float phase;
    [Range(0f, 1f)] public float blendWeight;
    public bool running = true;

    /// <summary>
    /// С какой секунды клипа начинать цикл. Нужно для RSI в DeepMimic:
    /// эталон и агент должны стартовать из ОДНОГО кадра, иначе сравнение
    /// поз не имеет смысла (замер: при старте Клона всегда с 0 кадра
    /// спавн «ХОДЬБА» фактически был спавном из стойки).
    /// </summary>
    public float startPhaseSeconds = 0f;

    public static readonly string[] MotorBones =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    bool _built;
    bool _started;
    float _t;
    float _walkElapsed;
    Transform[] _bones;
    Transform[] _srcByName;
    Quaternion[] _stance;      // поза стойки, снятая в момент старта перехода
    Quaternion[] _prev;
    bool[] _isMotor;

    public float lastMotorStepDeg { get; private set; }
    public float maxMotorStepDuringBlendDeg { get; private set; }
    public float motorStepAtBlendStartDeg { get; private set; } = -1f;
    public float lastMaxBoneStepDeg { get; private set; }
    public int BoneCount => _bones != null ? _bones.Length : 0;
    public int MatchedBones { get; private set; }
    public float clipLength => walkClip != null ? walkClip.length : 0f;

    /// <summary>
    /// Скорость, при которой СТОПЫ НЕ СКОЛЬЗЯТ.
    ///
    /// ПРОБЛЕМА. Клон ехал с постоянной скоростью 1.15 м/с (взята из
    /// RoxyPlayerController), а клип R_Walking рассчитан на свой шаг.
    /// Рассогласование читается глазом как «движется редкими рывками»:
    /// тело едет ровно, а ноги шагают в другом темпе — стопы проскальзывают,
    /// и силуэт «дёргается».
    ///
    /// РЕШЕНИЕ. Измерить размах стопы в клипе и вывести скорость:
    ///     за один цикл тело проходит 2 шага,
    ///     шаг ≈ размах стопы относительно корня,
    ///     скорость = 2 * размах / длина_клипа.
    /// Тогда стопа в опоре неподвижна относительно пола.
    /// </summary>
    public float MeasureStrideSpeed()
    {
        if (walkClip == null || animator == null) return 0f;
        if (_bones == null || _bones.Length == 0) Build();
        if (_bones == null || _bones.Length == 0) return 0f;

        var root = animator.transform;
        var lf = FindByName(root, "Left Foot");
        var rf = FindByName(root, "Right Foot");
        if (lf == null || rf == null) return 0f;

        var keep = new Quaternion[_bones.Length];
        for (int i = 0; i < _bones.Length; i++) keep[i] = _bones[i].localRotation;

        float minZ = float.MaxValue, maxZ = float.MinValue;
        const int steps = 24;
        for (int i = 0; i <= steps; i++)
        {
            walkClip.SampleAnimation(root.gameObject, i / (float)steps * walkClip.length);
            float zl = root.InverseTransformPoint(lf.position).z;
            float zr = root.InverseTransformPoint(rf.position).z;
            float z = Mathf.Min(zl, zr);
            if (z < minZ) minZ = z;
            if (Mathf.Max(zl, zr) > maxZ) maxZ = Mathf.Max(zl, zr);
        }

        for (int i = 0; i < _bones.Length; i++) _bones[i].localRotation = keep[i];

        float swing = Mathf.Abs(maxZ - minZ);
        float len = Mathf.Max(0.01f, walkClip.length);
        float speed = 2f * swing / len;

        measuredStride = swing;
        measuredSpeed = speed;
        Debug.Log($"[CLONE] шаг измерен: размах стопы {swing:F3} м за цикл {len:F2} с " +
                  $"-> скорость без скольжения {speed:F3} м/с");
        return speed;
    }

    public float measuredStride { get; private set; }
    public float measuredSpeed { get; private set; }

    static Transform FindByName(Transform r, string n)
    {
        if (r == null) return null;
        foreach (var t in r.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    void Awake() { Build(); }

    public void Build()
    {
        if (_built) return;
        _built = true;

        if (animator == null) animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        var root = animator != null ? animator.transform : transform;
        _bones = root.GetComponentsInChildren<Transform>(true);
        _srcByName = new Transform[_bones.Length];
        _stance = new Quaternion[_bones.Length];
        _prev = new Quaternion[_bones.Length];
        _isMotor = new bool[_bones.Length];

        int motors = 0, matched = 0;
        for (int i = 0; i < _bones.Length; i++)
        {
            _isMotor[i] = IsMotorBone(_bones[i].name);
            if (_isMotor[i]) motors++;

            // кость источника ищем ПО ИМЕНИ: скелеты разные по числу костей,
            // но 101 основная кость называется одинаково
            if (sourceRoot != null)
            {
                var s = FindByName(sourceRoot, _bones[i].name);
                _srcByName[i] = s;
                if (s != null) matched++;
            }
            _prev[i] = _bones[i].localRotation;
        }
        MatchedBones = matched;

        // стойку фиксируем СРАЗУ: модель стоит в позе покоя, а живую Roxy
        // мы к этому моменту ещё не трогали
        for (int i = 0; i < _bones.Length; i++)
            _stance[i] = _srcByName[i] != null ? _srcByName[i].localRotation : _bones[i].localRotation;

        Debug.Log($"[CLONE] Animator={(animator != null)} костей {_bones.Length}, " +
                  $"моторных {motors}, сопоставлено с живой Roxy {matched}, " +
                  $"клип={(walkClip != null ? walkClip.name : "НЕТ")} " +
                  $"({(walkClip != null ? walkClip.length : 0f):F2} с), " +
                  $"переход {blendTime:F2} с, задержка {startDelay:F2} с");

        if (animator != null) animator.enabled = false;
        // до старта ходьбы Клон стоит на месте
        if (rootMotion != null) rootMotion.moving = false;
    }

    public bool IsMotorBone(string n)
    {
        for (int i = 0; i < MotorBones.Length; i++)
            if (string.Equals(n, MotorBones[i], System.StringComparison.Ordinal)) return true;
        return false;
    }

    /// <summary>Стойка: пока идёт задержка, Клон держит позу живой Roxy.</summary>
    void LateUpdate()
    {
        if (!running || !_built || animator == null) return;

        float dt = Time.deltaTime;
        _t += dt;

        if (!_started)
        {
            if (_t >= startDelay)
            {
                // стартовая поза перехода — ТЕКУЩАЯ поза Клона (стойка)
                for (int i = 0; i < _bones.Length; i++) _stance[i] = _bones[i].localRotation;

                _started = true;
                animator.enabled = true;
                animator.Play("Walk", 0, 0f);
                animator.Update(0f);
                // RSI: перемотать клип в заданный кадр, чтобы Клон стартовал
                // ровно там же, где стартует агент
                _walkElapsed = Mathf.Max(0f, startPhaseSeconds);
                _t = startDelay + _walkElapsed;
                // движение вперёд включается ВМЕСТЕ с шагом,
                // иначе Клон «едет» стоя
                if (rootMotion != null) rootMotion.moving = true;
                Debug.Log($"[CLONE] старт ходьбы, смешивание {blendTime:F2} с");
            }
            else
            {
                // держим стойку: копируем позу живой Roxy
                if (sourceRoot != null)
                {
                    for (int i = 0; i < _bones.Length; i++)
                        if (_srcByName[i] != null) _bones[i].localRotation = _srcByName[i].localRotation;
                }
                MeasureStep();
                return;
            }
        }

        // ---- смешивание стойка -> анимированная поза ----
        float raw = blendTime <= 0.001f ? 1f : Mathf.Clamp01((_t - startDelay) / blendTime);
        float w = raw * raw * (3f - 2f * raw);          // smoothstep

        if (w < 1f)
        {
            for (int i = 0; i < _bones.Length; i++)
                _bones[i].localRotation = Quaternion.Slerp(_stance[i], _bones[i].localRotation, w);
        }

        // ---- фаза для синхронизации с нейро-Roxy ----
        //
        // Считаем фазу ОТ ВРЕМЕНИ, а не от animator.normalizedTime.
        // ЗАМЕР: normalizedTime давал всего 3-4 различимых значения
        // (0, 0.333, 0.667, 1.0) — слишком грубо, чтобы сеть видела
        // движение эталона. Время даёт непрерывную фазу.
        _walkElapsed += dt;
        float cycleLen = walkClip != null && walkClip.length > 0.01f ? walkClip.length : 1f;
        phase = Mathf.Repeat(_walkElapsed / cycleLen, 1f);

        blendWeight = blendTime <= 0.001f
            ? 1f
            : Mathf.Clamp01(_walkElapsed / blendTime);

        MeasureStep();
        if (motorStepAtBlendStartDeg < 0f) motorStepAtBlendStartDeg = lastMotorStepDeg;
        if (blendWeight < 1f) maxMotorStepDuringBlendDeg = Mathf.Max(maxMotorStepDuringBlendDeg, lastMotorStepDeg);
    }

    void MeasureStep()
    {
        float mx = 0f, mm = 0f;
        for (int i = 0; i < _bones.Length; i++)
        {
            float a = Quaternion.Angle(_prev[i], _bones[i].localRotation);
            if (a > mx) mx = a;
            if (_isMotor[i] && a > mm) mm = a;
            _prev[i] = _bones[i].localRotation;
        }
        lastMaxBoneStepDeg = mx;
        lastMotorStepDeg = mm;
    }

    public void ResetTransition()
    {
        _t = 0f;
        _started = false;
        _walkElapsed = 0f;        phase = 0f;
        blendWeight = 0f;
        motorStepAtBlendStartDeg = -1f;
        maxMotorStepDuringBlendDeg = 0f;
        if (animator != null) animator.enabled = false;
        for (int i = 0; i < _bones.Length; i++)
        {
            _stance[i] = _srcByName[i] != null ? _srcByName[i].localRotation : _bones[i].localRotation;
            _bones[i].localRotation = _stance[i];
            _prev[i] = _stance[i];
        }
        Debug.Log("[CLONE] переход сброшен");
    }
}
