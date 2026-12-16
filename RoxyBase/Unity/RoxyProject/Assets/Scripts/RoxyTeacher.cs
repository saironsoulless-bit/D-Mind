using UnityEngine;

/// <summary>
/// УЧИТЕЛЬ СТОЙКИ (временный «костыль» для имитации).
///
/// ЗАЧЕМ. Штатный RoxyBalance управляет только сагитталью и не держит стойку
/// (замер pd_teacher: 2.87 с). У человека в стойке работают обе стратегии:
///   • ankle strategy — лодыжка ловит мелкие отклонения ЦМ вперёд/назад и вбок;
///   • hip strategy — бедро/таз ловит крупные (перенос веса).
/// Здесь обе, поэтому учитель может удерживать стойку. Его команды можно
/// показывать сети (имитация), а потом учителя выключить.
///
/// ВНИМАНИЕ: это ТОЛЬКО учитель для обучения. В плеере и замере он выключен
/// (и не добавляется в сцену), политика в них — только сеть.
/// </summary>
public class RoxyTeacher : MonoBehaviour
{
    public RagdollRig rig;
    public RoxyMuscles muscles;
    public RoxyBalance balance;

    [Header("Усиления учителя")]
    public float kpFwd = 8f;      // ошибка ЦМ, м -> угол
    public float kdFwd = 1.2f;    // скорость ЦМ, м/с -> угол
    public float kpTilt = 1.6f;   // наклон, град -> угол
    public float kdTilt = 0.25f;  // угловая скорость, град/с -> угол
    public float kpSide = 10f;
    public float kdSide = 1.5f;

    [Header("Пределы команд")]
    public float maxAnkleFwd = 12f, maxAnkleSide = 8f;
    public float maxHipFwd = 14f, maxHipSide = 10f;

    [Header("Желаемая точка ЦМ над опорой (м)")]
    public float comTargetFwd = 0.02f;   // чуть вперёд, как у человека
    public float comTargetSide = 0f;

    float _pitchPrev = 0f, _rollPrev = 0f, _rollTiltPrev = 0f;

    public void Init()
    {
        if (rig == null) rig = GetComponent<RagdollRig>();
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();
        if (balance == null) balance = GetComponent<RoxyBalance>();
        rig.EnsureInit(); muscles.EnsureInit(); balance.EnsureInit();
    }

    void FixedUpdate()
    {
        if (!enabled) return;
        // на будущее — ручное управление только при вызове из агента
    }

    /// <summary>Один шаг учителя: ставит цели мышцам и возвращает команды (для имитации).</summary>
    public void Step(float dt, out float[] cmd)
    {
        Init();

        balance.Step(dt);                     // обновляет com, comVelocity, supportCenter, наклон
        Vector3 com = balance.com;
        Vector3 sup = balance.supportCenter;
        Vector3 vcom = balance.comVelocity;

        Vector3 up = (balance.chest.position - balance.pelvis.position).normalized;
        float tiltFwd = Mathf.Atan2(up.z, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
        float tiltSide = Mathf.Atan2(up.x, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;

        float wFwd = (tiltFwd - _pitchPrev) / Mathf.Max(1e-4f, dt); _pitchPrev = tiltFwd;
        float wSide = (tiltSide - _rollTiltPrev) / Mathf.Max(1e-4f, dt); _rollTiltPrev = tiltSide;

        // ошибка ЦМ относительно желаемой точки над опорой
        float ex = (com.z - sup.z) - comTargetFwd;
        float exSide = (com.x - sup.x) - comTargetSide;

        // Стратегия: если ЦМ ушёл вперёд — надо толкнуть носками (согнуть стопу),
        // и наклонить корпус/таз обратно. Знаки проверены в опыте.
        float ankleFwd = Mathf.Clamp(-kpFwd * ex - kdFwd * vcom.z + kpTilt * tiltFwd * 0.02f,
                                     -maxAnkleFwd, maxAnkleFwd);
        float ankleSide = Mathf.Clamp(-kpSide * exSide * 0.1f - kdSide * vcom.x * 2f - tiltSide * 0.05f,
                                      -maxAnkleSide, maxAnkleSide);

        float hipFwd = Mathf.Clamp(kpFwd * ex * 1.4f + kdFwd * vcom.z * 1.5f - kpTilt * tiltFwd * 0.06f,
                                   -maxHipFwd, maxHipFwd);
        float hipSide = Mathf.Clamp(-kpSide * exSide * 1.5f - kdSide * vcom.x * 3f - tiltSide * 0.15f,
                                    -maxHipSide, maxHipSide);

        // целевые углы (в градусах команд; агент дальше переводит их в действия)
        cmd = new float[12];
        cmd[0] = hipFwd;    cmd[1] = hipSide;     // левое бедро
        cmd[2] = hipFwd;    cmd[3] = -hipSide;    // правое бедро
        cmd[4] = 0f;        cmd[5] = 0f;          // колено L
        cmd[6] = 0f;        cmd[7] = 0f;          // колено R
        cmd[8] = ankleFwd;  cmd[9] = ankleSide;   // стопа L
        cmd[10] = ankleFwd; cmd[11] = -ankleSide; // стопа R

        // применяем (как это делает агент с командами сети)
        for (int i = 0; i < 6; i++)
            muscles.SetTarget2D(RoxyStanceAgent.LegJoints[i], cmd[i * 2], cmd[i * 2 + 1]);
        for (int i = 6; i < RoxyStanceAgent.LegJoints.Length; i++)
            muscles.SetTarget2D(RoxyStanceAgent.LegJoints[i], 0f, 0f);
    }
}
