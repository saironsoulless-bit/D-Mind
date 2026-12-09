using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using UnityEngine;

/// <summary>
/// ДРАЙВЕР ДЕМОНСТРАЦИИ — записывает стойку с ОБУЧЕННОГО МОЗГА.
///
/// Заказчик: «у нас есть готовая идеальная стойка (roxy_final_pose.json).
/// Не начинаем PPO с нуля. Используем Behavioral Cloning».
///
/// Как это делается правильно:
///   • агент переводится в BehaviorType.HeuristicOnly;
///   • этот компонент в Heuristic() подставляет в действия агента
///     выходы СТАРОГО ГА-МОЗГА (36 команд: угол, бок, сила);
///   • DemonstrationRecorder записывает пары «наблюдение -> действие»,
///     и это ВАЛИДНЫЕ пары: действия исполняемы, ведь агент имеет
///     ровно те же 36 каналов, что и мозг;
///   • мозг при этом продолжает реально управлять мышцами через
///     RoxySpinalCord, поэтому кукла ДЕЙСТВИТЕЛЬНО стоит, а не падает
///     во время записи.
///
/// Почему нельзя было писать демо с Клона: у Клона нет мышц и нет
/// 36 каналов, его «действия» неисполнимы для агента.
/// </summary>
public class RoxyDemoDriver : MonoBehaviour
{
    public RoxySpinalCord cord;

    [Tooltip("Направление/крен для позы: мозг сам держит стойку")]
    public bool enable = true;

    [Header("Состояние (только чтение)")]
    public int recordedSteps;
    public float lastHeight;

    void Awake()
    {
        if (cord == null) cord = GetComponent<RoxySpinalCord>();
    }

    /// <summary>
    /// ML-Agents вызывает это вместо сети. Мы отдаём команды старого мозга.
    /// </summary>
    public void FillActions(ActionBuffers actionsOut)
    {
        var a = actionsOut.ContinuousActions;
        if (cord == null || cord.lastMotor == null) { for (int i = 0; i < a.Length; i++) a[i] = 0f; return; }

        // brain уже считал выходы в cord.Think(); берём их как действия
        int n = Mathf.Min(a.Length, cord.lastMotor.Length);
        for (int i = 0; i < n; i++)
            a[i] = Mathf.Clamp(cord.lastMotor[i], -1f, 1f);

        recordedSteps++;
        if (cord.rig != null && cord.rig.pelvis != null)
            lastHeight = cord.rig.pelvis.position.y;

        // ОТЧЁТ В ФАЙЛ: у этого плеера Player.log не пишется,
        // поэтому проверять запись можно только своим логом.
        _t += Time.deltaTime;
        if (_t >= 1f)
        {
            _t = 0f;
            _sb.AppendLine($"{Time.timeSinceLevelLoad:F1},{a.Length},{n}," +
                           $"{lastHeight:F3},{recordedSteps},{cord.active}");
            try
            {
                System.IO.Directory.CreateDirectory(@"C:\SAIRON\Roxy\Docs");
                System.IO.File.WriteAllText(@"C:\SAIRON\Roxy\Docs\demo_driver.csv",
                    "t,actionLen,fromBrain,pelvisY,steps,brainActive\n" + _sb.ToString());
            }
            catch { }
        }
    }

    float _t;
    readonly System.Text.StringBuilder _sb = new System.Text.StringBuilder();
}
