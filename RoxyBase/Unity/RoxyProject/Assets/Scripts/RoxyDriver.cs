using UnityEngine;

/// <summary>
/// ДРАЙВЕР ФИЗИКИ: гарантирует правильный порядок «физика → мозг».
///
/// ПОЧЕМУ ОН НУЖЕН.
/// Замер (step_order): порядок вызовов решает всё.
///   • Simulate -> Step : стойка 100%, наклон 2.2°, ЦМ 5.6 см
///   • Step -> Simulate : стойка  24%, наклон 47.9°, ЦМ 74 см
///
/// В Unity FixedUpdate вызывается ДО шага физики. Значит RoxyBalance.Step()
/// из FixedUpdate работает в неверном порядке (Step -> Simulate) — именно
/// поэтому в собранном плеере кукла падала, хотя тесты в редакторе
/// показывали 101%.
///
/// Здесь физика переводится в ручной режим (SimulationMode.Script) и шагается
/// из Update в правильном порядке: сначала физика, потом мозг. Это ровно тот
/// порядок, который даёт устойчивую стойку в замерах.
/// </summary>
[DefaultExecutionOrder(1000)]
public class RoxyDriver : MonoBehaviour
{
    public RoxyBalance balance;
    /// <summary>Спинной мозг (нейросеть). Он и управляет мышцами.</summary>
    public RoxySpinalCord cord;
    public float step = 1f / 60f;

    float _acc;
    float _diagT;

    /// <summary>Счётчики для диагностики: сколько шагов физики сделано.</summary>
    public int stepsThisSecond;
    public int totalSteps;
    public void ResetCounters() { stepsThisSecond = 0; }

    void Awake()
    {
        if (balance == null) balance = GetComponent<RoxyBalance>();

        // В batchmode редактора тесты сами шагают Physics.Simulate() в нужном
        // порядке. Если драйвер тоже будет шагать из Update, физика пройдёт
        // ДВАЖДЫ за кадр, и все замеры станут неверными (замер: стойка
        // 43% вместо 101% при одинаковых параметрах).
        if (Application.isBatchMode) { enabled = false; return; }

        // физику ведём сами — иначе FixedUpdate ломает порядок
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
    }

    void OnDestroy()
    {
        // вернуть обычный режим, чтобы не влиять на другие сцены
        Physics.simulationMode = SimulationMode.FixedUpdate;
    }

    void Update()
    {
        // ЖЁСТКАЯ ЗАЩИТА ОТ ДВОЙНОЙ СИМУЛЯЦИИ.
        // В batchmode тесты сами шагают Physics.Simulate() в нужном порядке.
        // Если драйвер при этом тоже шагает из Update, физика проходит
        // ДВАЖДЫ за кадр, и замеры становятся случайными (15% .. 101% при
        // одних и тех же параметрах). Проверяем каждый кадр, а не только
        // в Awake: компонент может быть включён уже после инициализации.
        if (Application.isBatchMode) { enabled = false; return; }

        // ОТЧЁТ О ЖИВОСТИ — раз в секунду, чтобы было видно,
        // шагает ли драйвер физику и думает ли мозг ВООБЩЕ.
        // ЗАМЕР (плеер просмотра): кукла падала на 17%, и по логам было
        // невозможно понять, кто виноват — драйвер молчит или мозг молчит.
        _diagT += Time.deltaTime;
        if (_diagT >= 1f)
        {
            _diagT = 0f;

            // РАЗМЕР ВЫХОДОВ МОЗГА: если средний |выход| ~0, мозг молчит,
            // и падение — не его вина, а входных данных (сенсоры).
            float avgOut = 0f;
            if (cord != null && cord.lastMotor != null && cord.lastMotor.Length > 0)
            {
                float s = 0f;
                for (int i = 0; i < cord.lastMotor.Length; i++) s += Mathf.Abs(cord.lastMotor[i]);
                avgOut = s / cord.lastMotor.Length;
            }

            Debug.Log($"[DRV] шагов {totalSteps}, за секунду {stepsThisSecond}, " +
                      $"режим {Physics.simulationMode}, " +
                      $"cord={(cord != null ? (cord.active ? "активен" : "ВЫКЛ") : "нет")}, " +
                      $"моторов={(cord != null && cord.lastMotor != null ? cord.lastMotor.Length : 0)}, " +
                      $"ср|выход|={avgOut:F3}, " +
                      $"высота={HeightNow():F3}");
            stepsThisSecond = 0;
        }
        if (Physics.simulationMode != SimulationMode.Script) return;

        // ОГРАНИЧИТЬ СКАЧОК deltaTime.
        // ЗАМЕР (плеер Stage 16): в первую секунду драйвер делал 139 шагов
        // вместо 60. Причина — накопление _acc за время загрузки и подготовки
        // стойки (долгие первые кадры), а guard разрешал до 4 шагов за кадр.
        // Куклу протаскивало через точку невозврата за 1 секунду, и она
        // падала (таз 34% на 2-й секунде), хотя в тесте при ровных 60 Гц
        // стоит 99%.
        _acc += Mathf.Min(Time.deltaTime, step * 2f);

        // ограничитель: не больше 2 шагов за кадр
        int guard = 0;
        while (_acc >= step && guard < 2)
        {
            _acc -= step;
            guard++;

            // ПОРЯДОК ДОЛЖЕН СОВПАДАТЬ С ОБУЧЕНИЕМ.
            //
            // ЗАМЕР: в RoxyStandTest и RoxyTrainer порядок такой:
            //     cord.Think -> Physics.Simulate -> SyncTransforms -> body.Step
            // и обученный мозг даёт стойку 99%.
            //
            // В плеере было наоборот (Simulate -> Step -> Think): сеть думала
            // ПОСЛЕ физики, с задержкой в кадр, и кукла падала в рэгдолл
            // (замер: высота 12% вместо 99%). Мозг учили в одном порядке,
            // а применяли в другом.
            if (cord != null) cord.Think(step);

            Physics.Simulate(step);
            Physics.SyncTransforms();

            if (balance != null) balance.Step(step);
            stepsThisSecond++;
            totalSteps++;
        }
        if (guard >= 2) _acc = 0f;
    }

    /// <summary>
    /// Сбросить накопленное время. Вызывать после ручной подготовки стойки,
    /// чтобы драйвер не «догонял» пропущенные кадры пачкой шагов.
    /// </summary>
    public void ResetAccumulator() { _acc = 0f; }

    float HeightNow()
    {
        var r = GetComponent<RagdollRig>();
        return r != null && r.pelvis != null ? r.pelvis.position.y : 0f;
    }
}

