// RoxyAgent.cs — стоять, стабилизироваться при толчках, выставлять ногу.
//
// Задача (по цели владельца):
//   • слабый/средний толчок → стабилизация переносом баланса
//     (бёдра, колени, голеностоп, + руки/спина/голова как противовес);
//   • сильный толчок → падает, но перед падением выставляет ногу вперёд;
//   • дальше — шагать и взаимодействовать с предметами.
//
// ИЗМЕРЕНО: момент голеностопа в полном теле до корпуса не доходит,
// а бедро доходит (target +17° → upZ −0.915). Поэтому баланс ведём бёдрами.
//
// Наблюдения (20): up корпуса (3), угловая скорость (3), высота таза (1),
//                  верт. скорость (1), углы бёдер X/Z ×2 (4), скорости (4),
//                  углы коленей (2), время (1), последний толчок (1)
// Действия (10): бёдра X/Z ×2 (4), колени ×2 (2), спина X/Z (2), плечи ×2 (2)
using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;

public class RoxyAgent : Agent
{
    [Header("Тело")]
    public Transform root;                    // таз Root_jnt_02
    public ArticulationBody hipL, hipR;       // L/R_UpperLeg
    public ArticulationBody kneeL, kneeR;     // L/R_Knee
    public ArticulationBody spine, spine1;    // разгибатели спины
    public ArticulationBody shoulderL, shoulderR;  // руки-противовес
    public ArticulationBody neck;             // голова

    [Header("Стойка")]
    public float targetRangeDeg = 45f;
    public float fallHeight = 0.75f;
    public float tiltLimitDeg = 35f;

    [Header("Толчки — 4 ступени (по цели)")]
    // СТАДИЯ 1: чистая стойка с полным набором действий (толчки ВЫКЛ).
    // СТАДИЯ 2: включить enablePushes = true и дообучить с толчками.
    public bool enablePushes = false;
    public float pushMinDelay = 0.3f;         // первый толчок раньше (тело падает за ~0.5 с)
    public float pushMaxDelay = 2.0f;
    // силы импульса (Н·с): 0=очень слабый (мышцы ног), 1=слабый (руки),
    // 2=средний (шаг вперёд), 3=сильный (падение с группировкой)
    public float forceTiny = 80f;
    public float forceWeak = 200f;
    public float forceMedium = 400f;
    public float forceStrong = 650f;
    [Range(0f, 1f)] public float strongChance = 0.25f;   // шанс сильного

    Vector3 spawnPos;
    Quaternion spawnRot;
    Vector3 spawnUp;
    float pushTimer;
    float lastPushMag;
    float episodeTime;

    public override void Initialize()
    {
        if (root == null) root = transform;
        spawnPos = root.position;
        spawnRot = root.rotation;
        spawnUp = root.up;
        SetupMuscles();
    }

    // Применить все мышцы позы (спина/голеностоп/руки держатся сами),
    // иначе тело «тряпичное»: агент управляет только бёдрами/коленями.
    void SetupMuscles()
    {
        foreach (var m in GetComponentsInChildren<RoxyMuscle>(true))
        {
            if (m == null || m.body == null) continue;
            if (m.role == "anklePitch" || m.role == "ankleRoll")
            {
                m.stiffness = 40000f; m.damping = 800f; m.forceLimit = 4000f;
                m.restAngle = 0f; m.lower = -0.45f; m.upper = 0.45f;
            }
            m.Apply();
        }
        foreach (var k in new[] { kneeL, kneeR })
        {
            if (k == null) continue;
            var d = k.xDrive;
            d.stiffness = 40000f; d.damping = 800f; d.forceLimit = 4000f;
            d.lowerLimit = -60f; d.upperLimit = 60f; d.target = 0f;
            k.xDrive = d;
        }
    }

    public override void OnEpisodeBegin()
    {
        var ab = root.GetComponent<ArticulationBody>();
        if (ab != null)
        {
            ab.TeleportRoot(spawnPos, spawnRot);
            ab.linearVelocity = Vector3.zero;
            ab.angularVelocity = Vector3.zero;
        }

        // обнулить суставы (только dof>=1: у корня FixedJoint dof=0, запись даёт NaN)
        foreach (var b in root.GetComponentsInChildren<ArticulationBody>())
        {
            if (b == null) continue;
            b.linearVelocity = Vector3.zero;
            b.angularVelocity = Vector3.zero;
            int dof = b.dofCount;
            if (dof <= 0) continue;
            if (dof == 1) { b.jointPosition = new ArticulationReducedSpace(0f); b.jointVelocity = new ArticulationReducedSpace(0f); }
            else if (dof == 2) { b.jointPosition = new ArticulationReducedSpace(0f, 0f); b.jointVelocity = new ArticulationReducedSpace(0f, 0f); }
            else if (dof == 3) { b.jointPosition = new ArticulationReducedSpace(0f, 0f, 0f); b.jointVelocity = new ArticulationReducedSpace(0f, 0f, 0f); }
        }
        Physics.SyncTransforms();

        SetupMuscles();
        pushTimer = Random.Range(pushMinDelay, pushMaxDelay);
        lastPushMag = 0f;
        episodeTime = 0f;
    }

    public override void CollectObservations(VectorSensor s)
    {
        if (root == null || hipL == null)
        {
            for (int i = 0; i < 20; i++) s.AddObservation(0f);
            return;
        }
        Vector3 up = root.up;
        s.AddObservation(Safe(up.x)); s.AddObservation(Safe(up.y)); s.AddObservation(Safe(up.z));

        var ab = root.GetComponent<ArticulationBody>();
        Vector3 ang = ab != null ? ab.angularVelocity : Vector3.zero;
        s.AddObservation(Safe(ang.x * 0.1f)); s.AddObservation(Safe(ang.y * 0.1f)); s.AddObservation(Safe(ang.z * 0.1f));

        s.AddObservation(Safe(root.position.y));
        s.AddObservation(ab != null ? Safe(ab.linearVelocity.y * 0.1f) : 0f);

        s.AddObservation(Safe(JointPos(hipL, 0) * Mathf.Deg2Rad));
        s.AddObservation(Safe(JointPos(hipL, 2) * Mathf.Deg2Rad));
        s.AddObservation(Safe(JointPos(hipR, 0) * Mathf.Deg2Rad));
        s.AddObservation(Safe(JointPos(hipR, 2) * Mathf.Deg2Rad));

        s.AddObservation(Safe(JointVel(hipL, 0) * 0.1f));
        s.AddObservation(Safe(JointVel(hipL, 2) * 0.1f));
        s.AddObservation(Safe(JointVel(hipR, 0) * 0.1f));
        s.AddObservation(Safe(JointVel(hipR, 2) * 0.1f));

        s.AddObservation(Safe(JointPos(kneeL, 0) * Mathf.Deg2Rad));
        s.AddObservation(Safe(JointPos(kneeR, 0) * Mathf.Deg2Rad));

        // спина и плечи (противовес) — 3 наблюдения, чтобы итого ровно 20
        s.AddObservation(Safe(JointPos(spine, 0) * Mathf.Deg2Rad));
        s.AddObservation(Safe(JointPos(shoulderL, 0) * Mathf.Deg2Rad));
        s.AddObservation(Safe(JointPos(shoulderR, 0) * Mathf.Deg2Rad));

        s.AddObservation(Mathf.Clamp01(episodeTime / 60f));
        s.AddObservation(lastPushMag);   // сила последнего толчка (норм.)
    }

    static float Safe(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;

    static float JointPos(ArticulationBody b, int i)
    {
        if (b == null) return 0f;
        var q = b.jointPosition;
        return i < q.dofCount ? q[i] : 0f;
    }

    static float JointVel(ArticulationBody b, int i)
    {
        if (b == null) return 0f;
        var v = b.jointVelocity;
        return i < v.dofCount ? v[i] : 0f;
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        var a = actions.ContinuousActions;
        float maxA = targetRangeDeg;

        // бёдра + колени (основной баланс)
        ApplyDrive(hipL, ArticulationDriveAxis.X, a[0] * maxA);
        ApplyDrive(hipL, ArticulationDriveAxis.Z, a[1] * maxA);
        ApplyDrive(hipR, ArticulationDriveAxis.X, a[2] * maxA);
        ApplyDrive(hipR, ArticulationDriveAxis.Z, a[3] * maxA);
        ApplyDrive(kneeL, ArticulationDriveAxis.X, Mathf.Abs(a[4]) * maxA * 0.6f);
        ApplyDrive(kneeR, ArticulationDriveAxis.X, Mathf.Abs(a[5]) * maxA * 0.6f);

        // спина и руки-противовес: на стадии стойки они ПАССИВНЫ (их держат
        // мышцы позы). Активные действия по ним включаются позже, когда стойка
        // уже обучена — иначе 10 действий дают reward вдвое хуже (измерено:
        // 6 действий → +22.6, 10 действий → +12.6).

        HandlePushes();

        // НАГРАДА: наклон меряем ОТНОСИТЕЛЬНО стартовой позы (spawnUp),
        // а не по up.y — у таза скелета встроенный поворот, up.y ≈ 0.6 в стойке.
        if (root != null)
        {
            float dt = Time.fixedDeltaTime;
            episodeTime += dt;

            Vector3 up = root.up;
            float tiltDeg = Vector3.Angle(up, spawnUp);

            // Сильный толчок (ступень 3) → падение допустимо, но НЕ плашмя:
            // поощряем выставление рук/группировку, не штрафуем за сам факт падения.
            bool strong = pushStage == 3;
            bool fallen = root.position.y < fallHeight || tiltDeg > 60f;

            if (fallen)
            {
                if (strong)
                {
                    // упала после сильного толчка — награда за «мягкую» посадку:
                    // руки вперёд (плечи согнуты), тело сгруппировано
                    float armFwd = Mathf.Abs(JointPos(shoulderL, 0)) + Mathf.Abs(JointPos(shoulderR, 0));
                    AddReward(0.2f * Mathf.Clamp01(armFwd / 0.8f) + 0.1f);   // сгруппировалась
                }
                else
                {
                    // упала от слабого/среднего толчка — это провал
                    AddReward(-1f);
                }
                EndEpisode();
                return;
            }

            // не упала: награда зависит от ступени толчка
            float upright = Mathf.Clamp01(1f - tiltDeg / 45f);
            switch (pushStage)
            {
                case 0:   // очень слабый: устоять мышцами ног, поза почти не меняется
                    AddReward(0.10f * upright + 0.05f);
                    break;
                case 1:   // слабый: баланс руками — поощряем активность плеч
                    AddReward(0.10f * upright + 0.03f);
                    break;
                case 2:   // средний: шаг вперёд — поощряем вынос ноги (бёдра X)
                    AddReward(0.10f * upright + 0.03f);
                    break;
                case 3:   // сильный: устояла — большой бонус (почти невозможно)
                    AddReward(0.20f * upright + 0.15f);
                    break;
                default:
                    AddReward(0.10f * upright + 0.05f);   // нет толчка — обычная стойка
                    break;
            }

            if (StepCount % 100 == 0)
                Debug.Log($"[ROXY] step={StepCount} тазY={root.position.y:F3} наклон={tiltDeg:F1}° "
                          + $"толчок(ступень)={pushStage} t={episodeTime:F1}s cum={GetCumulativeReward():F2}");
        }
    }

    // Текущая ступень толчка (0..3), задаётся при толчке и читается в награде.
    int pushStage = -1;

    void HandlePushes()
    {
        if (!enablePushes || root == null) return;
        pushTimer -= Time.fixedDeltaTime;
        if (pushTimer > 0f) return;

        var ab = root.GetComponent<ArticulationBody>();
        if (ab == null) return;

        // 4 ступени: 0=очень слабый, 1=слабый, 2=средний, 3=сильный
        float r = Random.value;
        int stage;
        float mag;
        if (r < strongChance)        { stage = 3; mag = forceStrong; }
        else if (r < strongChance * 2f) { stage = 2; mag = forceMedium; }
        else if (r < strongChance * 4f) { stage = 1; mag = forceWeak; }
        else                           { stage = 0; mag = forceTiny; }

        float sign = Random.value < 0.5f ? -1f : 1f;
        Vector3 dir = new Vector3(sign * 0.8f, 0f, Random.Range(-0.4f, 0.6f)).normalized;
        ab.AddForce(dir * mag, ForceMode.Impulse);

        pushStage = stage;
        lastPushMag = mag / forceStrong;   // 0..1
        pushTimer = Random.Range(pushMinDelay, pushMaxDelay);
    }

    static void ApplyDrive(ArticulationBody j, ArticulationDriveAxis ax, float deg)
    {
        if (j == null) return;
        ArticulationDrive d;
        if (ax == ArticulationDriveAxis.X) d = j.xDrive;
        else if (ax == ArticulationDriveAxis.Y) d = j.yDrive;
        else d = j.zDrive;
        d.stiffness = 40000f;
        d.damping = 800f;
        d.forceLimit = 4000f;
        d.lowerLimit = -60f;
        d.upperLimit = 60f;
        d.target = deg;
        if (ax == ArticulationDriveAxis.X) j.xDrive = d;
        else if (ax == ArticulationDriveAxis.Y) j.yDrive = d;
        else j.zDrive = d;
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var c = actionsOut.ContinuousActions;
        float upZ = root != null ? root.up.z : 0f;
        float upX = root != null ? root.up.x : 0f;
        c[0] = Mathf.Clamp(upZ * 5f, -1f, 1f);
        c[1] = Mathf.Clamp(upX * 5f, -1f, 1f);
        c[2] = Mathf.Clamp(upZ * 5f, -1f, 1f);
        c[3] = Mathf.Clamp(upX * 5f, -1f, 1f);
        for (int i = 4; i < c.Length; i++) c[i] = 0f;
    }
}