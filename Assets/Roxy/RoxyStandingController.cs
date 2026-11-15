// RoxyStandingController.cs
// СТОЙКА УСИЛИЕМ МЫШЦ на ArticulationBody — БАЛАНС ЧЕРЕЗ БЁДРА.
//
// Почему бёдра, а не голеностоп (измерено в полном теле из 63 тел):
//   • голеностоп: target ±0.15 рад → тело падает ОДИНАКОВО (связи нет);
//   • бедро:      target +17°      → upZ −0.125 → −0.895 (связь ЕСТЬ, сильная).
// Бедро связано с тазом напрямую, поэтому момент доходит до корпуса.
//
// Знак: target бедра +17° наклоняет корпус НАЗАД (upZ падает).
// Значит для выпрямления наклона ВПЕРЁД (upZ>0) нужен ПОЛОЖИТЕЛЬНЫЙ таргет.
//
// Группы мышц (по цели владельца):
//   ягодичные (бедро)         — БАЛАНС: наклон + крен
//   квадрицепс (колено)       — держит прямые ноги
//   разгибатели спины         — вертикаль корпуса
//   камбаловидная/икроножная  — тонус стопы (держит нейтраль)
using UnityEngine;

public class RoxyStandingController : MonoBehaviour
{
    [Header("Баланс через бёдра")]
    public float Kp = 400f;
    public float Kd = 100f;
    public float gain = 1.0f;          // рад таргета бедра на рад наклона
    public float maxTarget = 0.5f;     // предел таргета (рад)
    public float pitchSign = +1f;
    public float rollSign = +1f;
    public float feedPitch = 0f;
    public float feedRoll = 0f;

    [Header("Корень")]
    public Transform root;

    ArticulationBody hipL, hipR;
    RoxyMuscle[] anklesPitch;
    RoxyMuscle[] anklesRoll;
    bool setupDone;
    float prevPitch, prevRoll;

    public void Setup()
    {
        if (setupDone) return;
        setupDone = true;

        var pp = new System.Collections.Generic.List<RoxyMuscle>();
        var rr = new System.Collections.Generic.List<RoxyMuscle>();
        foreach (var m in GetComponentsInChildren<RoxyMuscle>(true))
        {
            if (m == null || m.body == null) continue;
            // ЖЁСТКИЙ голеностоп: при stiffness 5000 стопа пружинила и гасила
            // цепочку «бедро → земля», поэтому момент не доходил до корпуса.
            if (m.role == "anklePitch" || m.role == "ankleRoll")
            {
                m.stiffness = 40000f;
                m.damping = 800f;
                m.forceLimit = 4000f;
                m.lower = -0.45f;
                m.upper = 0.45f;
            }
            m.Apply();
            if (m.role == "anklePitch") pp.Add(m);
            else if (m.role == "ankleRoll") rr.Add(m);
        }
        anklesPitch = pp.ToArray();
        anklesRoll = rr.ToArray();

        // БЁДРА — главный балансовый привод
        var gl = GameObject.Find("L_UpperLeg_jnt_054");
        var gr = GameObject.Find("R_UpperLeg_jnt_058");
        hipL = gl != null ? gl.GetComponent<ArticulationBody>() : null;
        hipR = gr != null ? gr.GetComponent<ArticulationBody>() : null;

        // бёдрам — достаточный момент для удержания корпуса
        foreach (var h in new[] { hipL, hipR })
        {
            if (h == null) continue;
            var d = h.xDrive;
            d.stiffness = 40000f;
            d.damping = 800f;
            d.forceLimit = 4000f;
            d.lowerLimit = -60f;
            d.upperLimit = 60f;
            h.xDrive = d;
            var dy = h.yDrive;
            dy.stiffness = 40000f; dy.damping = 800f; dy.forceLimit = 4000f;
            dy.lowerLimit = -45f; dy.upperLimit = 45f;
            h.yDrive = dy;
            var dz = h.zDrive;
            dz.stiffness = 40000f; dz.damping = 800f; dz.forceLimit = 4000f;
            dz.lowerLimit = -45f; dz.upperLimit = 45f;
            h.zDrive = dz;
        }

        if (root == null) root = transform;
        prevPitch = prevRoll = 0f;
    }

    public void Step()
    {
        if (!setupDone) Setup();
        if (root == null) return;

        Vector3 up = root.up;
        float pitch = Mathf.Asin(Mathf.Clamp(up.z, -1f, 1f));   // наклон вперёд/назад
        float roll = Mathf.Asin(Mathf.Clamp(up.x, -1f, 1f));    // крен вбок

        float dt = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.005f;
        float pitchRate = (pitch - prevPitch) / dt;
        float rollRate = (roll - prevRoll) / dt;
        prevPitch = pitch;
        prevRoll = roll;

        // ЗАКОН (перенос из MuJoCo): tau = Kp*lean + Kd*leanRate,
        // выраженный как ЦЕЛЕВОЙ УГОЛ бёдра (серво сам даст момент).
        // D-член ОБЯЗАТЕЛЕН: без него перевёрнутый маятник не стабилизируется
        // (что и наблюдалось: 1.4 с при Kp=4000, хуже при большем усилении).
        float ratio = Kp / 400f;                 // Kp=400 → 1.0 (как в MuJoCo)
        float kd = (Kd / 100f) * 0.08f;          // демпфирование (с наклона в рад)
        float pt = Mathf.Clamp(feedPitch + pitchSign * gain * ratio * (pitch + kd * pitchRate),
                               -maxTarget, maxTarget);
        float rt = Mathf.Clamp(feedRoll + rollSign * gain * ratio * (roll + kd * rollRate),
                               -maxTarget, maxTarget);

        // наклон — ось X бедра, крен — ось Z
        foreach (var h in new[] { hipL, hipR })
        {
            if (h == null) continue;
            var d = h.xDrive; d.target = pt * Mathf.Rad2Deg; h.xDrive = d;
            var dz = h.zDrive; dz.target = rt * Mathf.Rad2Deg; h.zDrive = dz;
        }

        // стопа держит нейтраль (тонус)
        foreach (var m in anklesPitch) m.SetTarget(0f);
        foreach (var m in anklesRoll) m.SetTarget(0f);
    }

    void Start() { Setup(); }
    void FixedUpdate() { Step(); }
}