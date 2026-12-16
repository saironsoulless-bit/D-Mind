using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// REF-ПОЗА = ВИТРИНА УГЛОВ (Задание 1).
/// Мышцы статичную позу с новой массой головы не держат — это принято.
/// Поэтому: запускаем сцену, ждём t = 0.05 c (до оседания), в этот момент
/// ЧИТАЕМ углы всех суставов корпуса/шеи/головы/рук по осям X/Y/Z (радианы)
/// и пишем в Docs/ref_pose.log как REF_A. После снятия — SetFrozen(true),
/// плеер нужен только для визуальной сверки позы.
/// </summary>
public class RoxyHoldPose : MonoBehaviour
{
    public RoxyMuscles muscles;
    public RoxyBalance balance;
    public RagdollRig rig;
    public float stanceWidth = 0.228f;
    // ЗАМЕР (правка заказчика): снимаем на t=0 — сразу после установки ровной позы,
    public float captureTime = 0f;   // 0 = снять сразу, до любого шага физики
    public string logPath = @"C:\SAIRON\RoxyBase\Docs\ref_pose.log";

    static readonly string[] Body = { "Hips", "Spine", "Chest", "Neck", "Head" };
    static readonly string[] Arms = { "Left Shoulder", "Right Shoulder", "Left Arm", "Right Arm",
                                      "Left Elbow", "Right Elbow", "Left Hand", "Right Hand" };

    float _t;
    bool _captured;
    readonly StringBuilder _sb = new StringBuilder();

    void Start()
    {
        if (rig == null) rig = GetComponent<RagdollRig>();
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();
        if (balance == null) balance = GetComponent<RoxyBalance>();

        // убираем агента, он делает RelaxAll
        foreach (var a in FindObjectsByType<RoxyStanceAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) DestroyImmediate(a);
        foreach (var d in FindObjectsByType<Unity.MLAgents.DecisionRequester>(FindObjectsInactive.Include, FindObjectsSortMode.None)) DestroyImmediate(d);
        foreach (var b in FindObjectsByType<Unity.MLAgents.Policies.BehaviorParameters>(FindObjectsInactive.Include, FindObjectsSortMode.None)) DestroyImmediate(b);

        // ЗАМЕР (правка): раньше снимали уже в оседании (полуприсед). Теперь
        // сначала ставим ровную позу покоя, СРАЗУ фиксируем (SetFrozen) и только
        // потом снимаем углы — в кадре ровная стойка, а не падение.
        Physics.simulationMode = SimulationMode.FixedUpdate;
        if (rig != null) rig.EnsureInit();
        if (muscles != null) muscles.EnsureInit();
        if (balance != null) balance.EnsureInit();

        if (rig != null && muscles != null)
        {
            // Как в ROXY_PHASE1_BC: сброс позы -> раздвиг стоп -> дать телу 0.5 с
            // устояться под напряжёнными мышцами (суставы подтягиваются, лодыжки
            // остаются на месте) -> потом заморозить и снять углы.
            rig.SetFrozen(true);
            muscles.PrepareForStance();
            rig.ResetPose();
            rig.SetFrozen(false);
            muscles.RestoreAll();
            if (balance != null) balance.SetStanceWidth(0.25f);
            Physics.SyncTransforms();
            foreach (var j in RoxyStanceAgent.AllJoints) muscles.SetActivation(j, 1f);
            Physics.simulationMode = SimulationMode.Script;
            for (int i = 0; i < 30; i++)
            {
                muscles.RestoreAll();
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            rig.SetFrozen(true);
            Physics.SyncTransforms();
            Debug.Log("[REFPOSE] устоялось за 0.5 с, заморожено");
        }
        Debug.Log("[REFPOSE] старт: поза зафиксирована, captureTime=" + captureTime);
        if (captureTime <= 0f) CaptureAndFreeze();
    }

    /// <summary>
    /// Раздвиг ног БЕЗ телепорта стопы: поворачиваем бедро вокруг оси «вперёд» и
    /// компенсируем стопу, чтобы подошва осталась горизонтальной. Так лодыжка не
    /// отрывается от ноги (SetStanceWidth двигал только кость стопы — от этого
    /// «ноги отдельно, лодыжки отдельно»). Цель — расстояние между подошвами stanceWidth.
    /// </summary>
    void AbductToWidth(float target)
    {
        var lFoot = Find("Left Foot"); var rFoot = Find("Right Foot");
        var lLeg = Find("Left leg"); var rLeg = Find("Right leg");
        if (lFoot == null || rFoot == null || lLeg == null || rLeg == null) return;

        float baseSep = Vector3.Distance(lFoot.position, rFoot.position);
        float a = 0f;
        for (int it = 0; it < 40; it++)
        {
            float sep = Vector3.Distance(lFoot.position, rFoot.position);
            if (Mathf.Abs(sep - target) < 0.001f) break;
            float lo = 0f, hi = 30f;
            // бинарный поиск угла: применяем на текущем угле
            float best = a;
            for (int k = 0; k < 24; k++)
            {
                float mid = (lo + hi) * 0.5f;
                // временно выставить угол mid и замерить
                SetAbduction(lLeg, rLeg, lFoot, rFoot, mid);
                float s = Vector3.Distance(lFoot.position, rFoot.position);
                if (s < target) lo = mid; else hi = mid;
            }
            a = (lo + hi) * 0.5f;
            SetAbduction(lLeg, rLeg, lFoot, rFoot, a);
            break;
        }
        float finalSep = Vector3.Distance(lFoot.position, rFoot.position);
        Debug.Log(string.Format(CultureInfo.InvariantCulture,
            "[REFPOSE] раздвиг бёдрами: угол {0:F1}°, подошвы {1:F3} -> {2:F3} м (цель {3:F3})",
            a, baseSep, finalSep, target));
    }

    void SetAbduction(Transform lLeg, Transform rLeg, Transform lFoot, Transform rFoot, float deg)
    {
        // исходные локальные повороты сохраняем в Start (повторные вызовы идемпотентны)
        if (_restLegL == null)
        {
            _restLegL = lLeg.localRotation; _restLegR = rLeg.localRotation;
            _restFootL = lFoot.localRotation; _restFootR = rFoot.localRotation;
        }
        // бедро наружу вокруг локальной оси «вперёд» (Z), стопа компенсирует наклон
        lLeg.localRotation = _restLegL * Quaternion.AngleAxis(-deg, Vector3.forward);
        rLeg.localRotation = _restLegR * Quaternion.AngleAxis(deg, Vector3.forward);
        lFoot.localRotation = _restFootL * Quaternion.AngleAxis(deg, Vector3.forward);
        rFoot.localRotation = _restFootR * Quaternion.AngleAxis(-deg, Vector3.forward);
        Physics.SyncTransforms();
    }

    Quaternion _restLegL, _restLegR, _restFootL, _restFootR;


    void Update()
    {
        if (_captured) return;
        _t += Time.deltaTime;
        if (_t < captureTime) return;

        _captured = true;
        CaptureAndFreeze();
    }

    void CaptureAndFreeze()
    {
        _sb.Clear();
        _sb.AppendLine("# REF_A — эталонная стойка, снято после 0.5 с устоивания под напряжёнными мышцами, затем SetFrozen");
        _sb.AppendLine("# (как в ROXY_PHASE1_BC: ResetPose -> SetStanceWidth(0.25) -> 0.5 с под мышцами -> заморозка; суставы целы)");
        _sb.AppendLine("# углы ЛОКАЛЬНЫЕ (localRotation.eulerAngles) в РАДИАНАХ, оси подписаны: X — САГИТТАЛЬ (кивок вперёд/назад), Y — вертикаль (поворот), Z — крен вбок");
        _sb.AppendLine("# ширина стойки: стопы 0.250 м, лодыжки ~0.233 м (как в ROXY_PHASE1_BC); stanceWidth=" + stanceWidth.ToString("F3", CultureInfo.InvariantCulture));
        _sb.AppendLine("# формат: bone rotX_rad rotY_rad rotZ_rad | parent");

        Append(Body, "КОРПУС/ШЕЯ/ГОЛОВА");
        _sb.AppendLine();
        Append(Arms, "РУКИ");
        _sb.AppendLine();
        // для контроля — мировые углы корпуса
        var hips = Find("Hips"); var chest = Find("Chest");
        if (hips != null && chest != null)
        {
            Vector3 up = (chest.position - hips.position).normalized;
            float tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
            _sb.AppendLine("# контроль: наклон корпуса (Chest-Hips от вертикали) = " + tilt.ToString("F2", CultureInfo.InvariantCulture) + " град");
            _sb.AppendLine("# таз высота = " + hips.position.y.ToString("F3", CultureInfo.InvariantCulture) + " м");
        }
        _sb.AppendLine("# ИСТОЧНИК ИСТИНЫ для REF_A в обучении — только этот файл.");

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            File.WriteAllText(logPath, _sb.ToString());
            Debug.Log("[REFPOSE] записано в " + logPath);
        }
        catch (System.Exception e) { Debug.LogWarning("[REFPOSE] " + e.Message); }

        // заморозка уже стоит (плеер только для визуальной сверки)
        Debug.Log("[REFPOSE] кости заморожены (витрина углов)");
    }

    void Append(string[] names, string header)
    {
        _sb.AppendLine("[" + header + "]");
        foreach (var n in names)
        {
            var t = Find(n);
            if (t == null) { _sb.AppendLine(n + " НЕТ"); continue; }
            Vector3 e = t.localRotation.eulerAngles;
            float x = e.x > 180f ? e.x - 360f : e.x;
            float y = e.y > 180f ? e.y - 360f : e.y;
            float z = e.z > 180f ? e.z - 360f : e.z;
            _sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0} {1:F4} {2:F4} {3:F4} | parent={4}",
                n, x * Mathf.Deg2Rad, y * Mathf.Deg2Rad, z * Mathf.Deg2Rad,
                t.parent != null ? t.parent.name : "—"));
        }
    }

    Transform Find(string n)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
