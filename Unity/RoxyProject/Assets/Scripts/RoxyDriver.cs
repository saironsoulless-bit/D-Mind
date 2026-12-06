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
        if (Physics.simulationMode != SimulationMode.Script) return;

        _acc += Time.deltaTime;

        // ограничитель: не больше 4 шагов за кадр, чтобы не «взрываться»
        // при просадке FPS
        int guard = 0;
        while (_acc >= step && guard < 4)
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
        }
        if (guard >= 4) _acc = 0f;
    }
}