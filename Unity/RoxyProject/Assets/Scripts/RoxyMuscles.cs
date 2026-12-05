using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// МЫШЦЫ ROXY — приводы суставов.
///
/// Пассивный рэгдолл не может стоять: у него нет сил. Здесь каждой нужной
/// степени свободы задаётся приводимый шарнир (аналог мышцы):
///   spring  — жёсткость (сила мышцы)
///   damper  — вязкость (как быстро гасит движение)
///   maxForce— предел (сильнее мышца не может)
///
/// Управление идёт через TARGET — целевой угол. Это соответствует тому,
/// как ЦНС человека задаёт суставу «куда двигайся», а не считает момент.
///
/// Группы по анатомии стояния:
///   ГОЛЕНОСТОП  — камбаловидная / икроножная (m. soleus, m. gastrocnemius)
///                 главная мышца тихого стояния, «ankle strategy»
///   КОЛЕНО      — четырёхглавая (m. quadriceps)
///   БЕДРО       — ягодичные (m. gluteus maximus/medius), удержание таза
///   КОРПУС      — разгибатели спины, поддержание вертикали
/// </summary>
[DisallowMultipleComponent]
public class RoxyMuscles : MonoBehaviour
{
    public struct Muscle
    {
        public ConfigurableJoint joint;
        public string bone;
        public string group;
        public float restAngle;      // угол покоя (поза стоя)
        public Vector3 axisLocal;    // ось привода в системе кости
        public float maxForce;
        public float spring;
        public float damper;
    }

    [Header("Тела")]
    public Rigidbody[] bodies;

    readonly Dictionary<string, Muscle> _map = new Dictionary<string, Muscle>();
    bool _ready;

    /// <summary>Все настроенные мышцы (для отчётов и замеров).</summary>
    public IEnumerable<Muscle> All { get { EnsureInit(); return _map.Values; } }
    public int Count { get { EnsureInit(); return _map.Count; } }

    void Awake() { EnsureInit(); }

    public void EnsureInit()
    {
        if (_ready) return;
        _ready = true;
        if (bodies == null || bodies.Length == 0) bodies = GetComponentsInChildren<Rigidbody>(true);

        foreach (var rb in bodies)
        {
            if (rb == null) continue;
            var j = rb.GetComponent<ConfigurableJoint>();
            if (j == null) continue;

            string n = rb.name;
            string group = GroupOf(n);
            if (group == null) continue;   // не мышца — декор, хвост, глаза

            var m = new Muscle
            {
                joint = j,
                bone = n,
                group = group,
                axisLocal = j.axis.normalized,
                restAngle = 0f,
                spring = SpringFor(group),
                damper = DamperFor(group),
                maxForce = ForceFor(group),
            };
            _map[n] = m;

            // привод включаем на всех осях сустава
            j.rotationDriveMode = RotationDriveMode.Slerp;
            var d = j.slerpDrive;
            d.positionSpring = m.spring;
            d.positionDamper = m.damper;
            d.maximumForce = m.maxForce;
            j.slerpDrive = d;

            // цель — текущая поза (никакого движения в покое)
            j.targetRotation = Quaternion.identity;
        }
        Debug.Log($"[MUSCLES] приводов включено: {_map.Count}");
    }

    // ==================================================================
    //  АНАТОМИЧЕСКИЕ ГРУППЫ
    // ==================================================================

    static readonly string[] Ankle = { "Left Foot", "Right Foot" };
    static readonly string[] Knee = { "Left Knee", "Right Knee" };
    static readonly string[] Hip = { "Left leg", "Right leg" };
    static readonly string[] Torso = { "Spine", "Chest", "Neck", "Head", "Hips" };
    static readonly string[] Shoulder = { "Left Shoulder", "Right Shoulder", "Left Arm", "Right Arm" };
    static readonly string[] Elbow = { "Left Elbow", "Right Elbow" };

    static bool In(string n, string[] set)
    {
        for (int i = 0; i < set.Length; i++) if (set[i] == n) return true;
        return false;
    }

    /// <summary>Группа мышц по имени кости. null = не мышца.</summary>
    public static string GroupOf(string n)
    {
        if (In(n, Ankle)) return "ankle";
        if (In(n, Knee)) return "knee";
        if (In(n, Hip)) return "hip";
        if (In(n, Torso)) return "torso";
        if (In(n, Shoulder)) return "shoulder";
        if (In(n, Elbow)) return "elbow";
        return null;
    }

    /// <summary>
    /// Жёсткость привода по группе, Н·м/рад.
    /// Ориентир — человек: момент голеностопа до ~120 Н·м, колена ~150 Н·м,
    /// бедра ~180 Н·м. Spring подобран так, чтобы при отклонении 0.02 рад
    /// получать реалистичный момент.
    /// </summary>
    public static float SpringFor(string group)
    {
        switch (group)
        {
            case "ankle": return 6000f;     // → ~120 Н·м при 0.02 рад
            case "knee": return 7000f;      // → ~140 Н·м
            case "hip": return 9000f;       // → ~180 Н·м
            case "torso": return 3000f;
            case "shoulder": return 800f;
            case "elbow": return 600f;
            default: return 1000f;
        }
    }

    public static float DamperFor(string group)
    {
        switch (group)
        {
            case "ankle": return 250f;
            case "knee": return 300f;
            case "hip": return 400f;
            case "torso": return 200f;
            case "shoulder": return 60f;
            case "elbow": return 50f;
            default: return 100f;
        }
    }

    public static float ForceFor(string group)
    {
        switch (group)
        {
            case "ankle": return 200f;      // предел мышцы, Н·м
            case "knee": return 250f;
            case "hip": return 300f;
            case "torso": return 150f;
            case "shoulder": return 60f;
            case "elbow": return 50f;
            default: return 100f;
        }
    }

    // ==================================================================
    //  УПРАВЛЕНИЕ
    // ==================================================================

    /// <summary>
    /// Задать целевой угол мышце. angleDeg — отклонение от позы стоя
    /// вокруг оси привода. Положительное направление — как у шарнира.
    /// </summary>
    public void SetTarget(string bone, float angleDeg)
    {
        EnsureInit();
        if (!_map.TryGetValue(bone, out var m)) return;

        float a = Mathf.Clamp(angleDeg, -179f, 179f);
        m.joint.targetRotation = Quaternion.AngleAxis(a, m.axisLocal);
    }

    /// <summary>Задать сразу группе (например, обоим голеностопам).</summary>
    public void SetGroupTarget(string group, float angleDeg)
    {
        EnsureInit();
        foreach (var kv in _map)
            if (kv.Value.group == group) SetTarget(kv.Key, angleDeg);
    }

    /// <summary>Снять усилие — мышца расслабляется (для проверки падения).</summary>
    public void RelaxAll()
    {
        EnsureInit();
        foreach (var kv in _map)
        {
            var j = kv.Value.joint;
            var d = j.slerpDrive;
            d.positionSpring = 0f;
            d.positionDamper = 0f;
            d.maximumForce = 0f;
            j.slerpDrive = d;
        }
    }

    /// <summary>Вернуть жёсткость по умолчанию.</summary>
    public void RestoreAll()
    {
        EnsureInit();
        foreach (var kv in _map)
        {
            var m = kv.Value;
            var d = m.joint.slerpDrive;
            d.positionSpring = m.spring;
            d.positionDamper = m.damper;
            d.maximumForce = m.maxForce;
            m.joint.slerpDrive = d;
        }
    }

    /// <summary>Текущий момент, который развивает мышца (для замеров).</summary>
    public float TorqueOf(string bone)
    {
        EnsureInit();
        if (!_map.TryGetValue(bone, out var m)) return 0f;
        // угловое рассогласование → момент
        var cur = m.joint.transform.localRotation;
        var target = m.joint.targetRotation;
        float ang = Quaternion.Angle(cur, cur * target) * Mathf.Deg2Rad;
        return ang * m.spring;
    }
}