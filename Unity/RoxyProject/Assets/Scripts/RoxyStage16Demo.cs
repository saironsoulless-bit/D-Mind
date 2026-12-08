using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// ДЕМО СТАДИИ 16 — НЕЙРОСЕТЬ ДЕРЖИТ СТОЙКУ.
///
/// В отличие от стадии 15 (чистый рэгдолл, падает), здесь сразу включается
/// спинной мозг: сеть читает сенсоры и подаёт силу мышцам.
///
/// Показывает замер в реальном времени:
///   • высоту таза относительно старта
///   • ошибку ЦМ
///   • наклон
///   • состояние сети
///
/// Клавиши:
///   Space — снять/поставить фиксатор
///   N     — включить/выключить сеть (доказательство, что держит именно она)
///   R     — сброс позы
/// </summary>
public class RoxyStage16Demo : MonoBehaviour
{
    public RagdollRig rig;
    public RoxySpinalCord cord;
    public RoxyMuscles muscles;
    public RoxyBalance balance;

    [Header("Замер")]
    public float startHeight;
    public float minHeight;
    public float maxComError;
    public float elapsed;
    public bool measuring;

    [Header("Демо")]
    public bool autoRun = true;
    public float autoRunDelay = 1.5f;

    float _t;
    float _logT;
    float _acc;
    int _steps;
    float _gaitPhase;
    float _startLfZ, _startLfY, _startRfZ, _startRfY;

    /// <summary>
    /// Крутить фазу походки. ПО УМОЛЧАНИЮ ВЫКЛЮЧЕНО — мозг СТОЙКИ обучен
    /// с фазой 0 (тренер при обучении стойке её не трогал). Включение
    /// заставляет сеть думать, что она идёт, и она падает.
    /// </summary>
    public bool feedGaitPhase = false;
    bool _started;
    GUIStyle _style, _title;
    StringBuilder _sb = new StringBuilder(1024);

    /// <summary>
    /// ПОЛНАЯ ПОДГОТОВКА СТОЙКИ — ровно та же последовательность, что в тесте.
    ///
    /// БЕЗ ЭТОГО ПАДАЕТ. Проверено логом плеера: мозг загружен (1936 весов),
    /// сенсоров 43, сеть включена — но кукла падала, потому что демо просто
    /// снимало фиксатор, не выставив позу и не погасив скорости.
    ///
    /// Последовательность (замер stand_test даёт 99%):
    ///   1. поставить в позу под фиксатором
    ///   2. снять фиксатор
    ///   3. обнулить все приводы (силу даёт только сеть)
    ///   4. ResetPose — выровнять кости
    ///   5. несколько шагов покоя, чтобы контакты устоялись
    ///   6. обнулить скорости — иначе остаточное движение роняет
    ///   7. сбросить память сенсоров
    /// </summary>
    void PrepareStance()
    {
        if (rig == null || muscles == null) return;

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        muscles.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        muscles.RelaxAll();
        Physics.SyncTransforms();

        rig.ResetPose();
        Physics.SyncTransforms();

        const float dt = 1f / 60f;
        for (int i = 0; i < 5; i++)
        {
            Physics.Simulate(dt);
            Physics.SyncTransforms();
        }

        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        Physics.SyncTransforms();

        if (balance != null) balance.ResetState();

        Debug.Log($"[S16] стойка подготовлена: таз={(rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f):F3} " +
                  $"ЦМ={(balance != null ? balance.comError * 100f : 0f):F1}см " +
                  $"фиксатор={(rig != null && rig.frozen)}");
    }

    void Start()
    {
        if (rig == null) rig = GetComponent<RagdollRig>();
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();
        if (balance == null) balance = GetComponent<RoxyBalance>();
        if (cord == null) cord = GetComponent<RoxySpinalCord>();

        rig.EnsureInit(); muscles.EnsureInit(); balance.EnsureInit();

        if (cord != null)
        {
            cord.rig = rig;
            cord.muscles = muscles;
            cord.body = balance;
            if (cord.skin == null)
            {
                cord.skin = GetComponent<RoxySkin>();
                if (cord.skin == null) cord.skin = gameObject.AddComponent<RoxySkin>();
            }
            cord.skin.rig = rig;
            cord.skin.EnsureInit();
            cord.EnsureInit();

            // ЯВНО ЗАГРУЗИТЬ МОЗГ С ДИСКА.
            // Замер: в RoxyStandTest вызывается cord.LoadBrain() явно, а
            // в плеере — нет. Если EnsureInit не нашёл подходящий по размеру
            // мозг, он создаёт СЛУЧАЙНЫЙ. Тогда в тесте стойка 99%,
            // а в плеере падение (замер: высота 12%, напряжения 5%/59%).
            cord.LoadBrain();
            Debug.Log("[S16] мозг: nIn=" + (cord.brain != null ? cord.brain.nIn : -1) +
                      " nOut=" + (cord.brain != null ? cord.brain.nOut : -1) +
                      " сенсоров=" + cord.SensorCount);
        }

        Debug.Log($"[S16] старт: сенсоров {(cord != null ? cord.SensorCount : 0)}, " +
                  $"выходов {(cord != null ? cord.MotorCount : 0)}, " +
                  $"мозг {(cord != null && cord.brain != null ? "загружен" : "НЕТ")}");

        // ЗАМОРОЗИТЬ СРАЗУ, ДО ОЖИДАНИЯ.
        // ЗАМЕР (плеер Stage 16): без этого кукла падала в первые 1.5 с
        // ожидания автозапуска, а PrepareStance пытался восстановить уже
        // упавшее тело. Итог — она снова падала (таз 22%), хотя в тесте
        // стоит 99%: там фиксатор ставится ДО любого шага физики.
        if (rig != null && !rig.frozen) rig.SetFrozen(true);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space) && rig != null)
        {
            bool f = !rig.frozen;
            rig.SetFrozen(f);
            if (!f)
            {
                PrepareStance();
                rig.SetFrozen(false);
                if (cord != null) cord.active = true;
                BeginMeasure();
            }
        }

        if (Input.GetKeyDown(KeyCode.N) && cord != null)
        {
            cord.active = !cord.active;
            Debug.Log($"[S16] сеть {(cord.active ? "ВКЛ" : "ВЫКЛ")}");
        }

        if (Input.GetKeyDown(KeyCode.R) && rig != null)
        {
            rig.ResetPose();
            measuring = false;
        }

        // автозапуск: подготовить стойку, снять фиксатор, включить сеть
        if (autoRun && !_started)
        {
            _t += Time.deltaTime;
            if (_t >= autoRunDelay)
            {
                _started = true;

                // 1. ОТКЛЮЧИТЬ ДРАЙВЕР ДО ПОДГОТОВКИ.
                // Иначе он шагнёт физику в этом же кадре и сдвинет позу.
                var drv = GetComponent<RoxyDriver>();
                if (drv != null) drv.enabled = false;

                // 2. ПОДГОТОВИТЬ СТОЙКУ (ровно как в тесте).
                PrepareStance();

                // 3. ВКЛЮЧИТЬ СЕТЬ. Никакого повторного SetFrozen(false):
                // замер показал, что второй вызов перезаписывает позу
                // (RestoreLocalPose) и стойка ломается (ЦМ 5 см на 0.7 с
                // вместо 1 см в тесте).
                if (cord != null) cord.active = true;

                _acc = 0f;
                _steps = 0;
                BeginMeasure();
                Debug.Log("[S16] автозапуск: поза выставлена, сеть включена, шаг фиксированный");
            }
            return;
        }

        // ФИЗИКА С ФИКСИРОВАННЫМ ШАГОМ — ровно как в тесте и обучении.
        if (measuring && !(rig != null && rig.frozen))
        {
            const float DT = 1f / 60f;
            _acc += Mathf.Min(Time.deltaTime, DT * 2f);

            int guard = 0;
            while (_acc >= DT && guard < 2)
            {
                _acc -= DT;
                guard++;

                // ФАЗА ПОХОДКИ — ТОЛЬКО ЕСЛИ МОЗГ ОБУЧЕН ХОДЬБЕ.
                //
                // ЗАМЕР (плеер 16): кукла падала за 3 секунды, ЦМ уходил
                // с 3 см до 72 см, и она «выбрасывала ногу в бок».
                //
                // ПРИЧИНА: демо крутило gaitPhase КАЖДЫЙ кадр, а тренер при
                // обучении СТОЙКЕ фазу НЕ трогал — gaitEnabled = false,
                // и cord.gaitPhase оставался 0. Сеть стояла с фазой 0,
                // а в плеере получала бегущую фазу и честно пыталась ИДТИ.
                //
                // Поэтому по умолчанию фаза ЗАМОРОЖЕНА на 0 — ровно как
                // при обучении стойки. Клавиша включает её для мозга ходьбы.
                if (cord != null)
                {
                    if (feedGaitPhase)
                    {
                        _gaitPhase += DT;
                        cord.gaitPhase = Mathf.Repeat(_gaitPhase / 1.0f, 1f);
                    }
                    else
                    {
                        cord.gaitPhase = 0f;   // как в обучении стойки
                    }
                }

                if (cord != null) cord.Think(DT);
                Physics.Simulate(DT);
                Physics.SyncTransforms();
                if (balance != null) balance.Step(DT);

                // ДИАГНОСТИКА ПО ШАГАМ — чтобы сравнить с тестом пошагово
                _steps++;
                if (_steps <= 180 && _steps % 20 == 0)
                    Debug.Log($"[S16] шаг {_steps}: таз={(rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f):F3} " +
                              $"ЦМ={(balance != null ? balance.comError * 100f : 0f):F2}см " +
                              $"накл={(balance != null ? balance.tiltFwdDeg : 0f):F1}° " +
                              $"dt={DT:F4}");
            }
            if (guard >= 2) _acc = 0f;
        }

        if (measuring && rig != null && rig.pelvis != null)
        {
            elapsed += Time.deltaTime;
            float h = rig.pelvis.position.y;
            minHeight = Mathf.Min(minHeight, h);
            if (balance != null) maxComError = Mathf.Max(maxComError, balance.comError);

            // ЛОГ КАЖДУЮ СЕКУНДУ — чтобы видеть, что реально происходит
            // в плеере, а не догадываться (тест даёт 99%, а плеер падал).
            _logT += Time.deltaTime;
            if (_logT >= 1f)
            {
                _logT = 0f;
                // СТОПЫ И ВЕС — ответ на вопрос заказчика:
                // «она переносит вес с ноги на ногу или пытается ходить?»
                //
                // ВЫНОС = насколько стопа ушла вперёд-назад от старта (см).
                //   <3 см — стоит, вес переносит телом
                //   >8 см — это ШАГ, нога реально выносится
                // ПОДЪЁМ = оторвалась ли стопа от пола.
                // ВЕС = доля нагрузки на левой ноге (50% = ровно).
                var lfT = FindBone("Left Foot");
                var rfT = FindBone("Right Foot");
                float lz = lfT != null ? (lfT.position.z - _startLfZ) * 100f : 0f;
                float rz = rfT != null ? (rfT.position.z - _startRfZ) * 100f : 0f;
                float ly = lfT != null ? (lfT.position.y - _startLfY) * 100f : 0f;
                float ry = rfT != null ? (rfT.position.y - _startRfY) * 100f : 0f;
                float wshare = 0.5f;
                var skT = rig != null ? rig.GetComponent<RoxySkin>() : null;
                if (skT != null)
                {
                    float sum = skT.weightLeft + skT.weightRight;
                    if (sum > 1f) wshare = skT.weightLeft / sum;
                }
                float maxZ = Mathf.Max(Mathf.Abs(lz), Mathf.Abs(rz));

                Debug.Log($"[S16] t={elapsed:F0}с таз={h:F3} ({100f * h / Mathf.Max(1e-4f, startHeight):F0}%) " +
                          $"ЦМ={(balance != null ? balance.comError * 100f : 0f):F1}см " +
                          $"| стопаЛ Z={lz:F1} Y={ly:F1} | стопаП Z={rz:F1} Y={ry:F1} " +
                          $"| весЛ={wshare * 100:F0}% " +
                          $"| {(maxZ > 8f ? "ШАГ" : "СТОИТ")}");
            }
        }
    }

    /// <summary>Найти кость по имени.</summary>
    Transform FindBone(string n)
    {
        if (rig == null || rig.bodies == null) return null;
        foreach (var rb in rig.bodies)
            if (rb != null && rb.name == n) return rb.transform;
        return null;
    }

    void BeginMeasure()
    {
        measuring = true;
        elapsed = 0f;
        startHeight = rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f;
        minHeight = startHeight;
        maxComError = 0f;

        // запомнить стартовое положение стоп — от него меряем вынос
        var lfB = FindBone("Left Foot");
        var rfB = FindBone("Right Foot");
        if (lfB != null) { _startLfZ = lfB.position.z; _startLfY = lfB.position.y; }
        if (rfB != null) { _startRfZ = rfB.position.z; _startRfY = rfB.position.y; }
    }

    void OnGUI()
    {
        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true };
            _style.normal.textColor = Color.white;
            _style.richText = true;
            _style.normal.textColor = Color.white;
            _title = new GUIStyle(_style) { fontStyle = FontStyle.Bold, fontSize = 16 };
            _title.normal.textColor = Color.cyan;
        }

        _sb.Clear();
        _sb.AppendLine("СТАДИЯ 16 — НЕЙРОСЕТЬ");
        _sb.AppendLine($"FPS: {(int)(1f / Mathf.Max(1e-4f, Time.smoothDeltaTime))}   " +
                       $"фиксатор: {(rig != null && rig.frozen ? "ВКЛ" : "выкл")}   " +
                       $"сеть: {(cord != null && cord.active ? "<color=lime>ВКЛ</color>" : "<color=red>ВЫКЛ</color>")}");
        _sb.AppendLine($"сенсоров: {(cord != null ? cord.SensorCount : 0)}  " +
                       $"выходов: {(cord != null ? cord.MotorCount : 0)}  " +
                       $"мышц: {(muscles != null ? muscles.Count : 0)}");
        _sb.AppendLine("");

        if (measuring && startHeight > 0.01f)
        {
            float pct = 100f * minHeight / startHeight;
            string c = pct > 85f ? "lime" : (pct > 50f ? "yellow" : "red");
            _sb.AppendLine($"<b>ЗАМЕР СТОЙКИ</b>  {elapsed:F1} с");
            _sb.AppendLine($"высота: <color={c}>{pct:F0}%</color>  (мин {minHeight:F3} из {startHeight:F3})");
            _sb.AppendLine($"ЦМ ошибка: {maxComError * 100:F1} см");
            _sb.AppendLine("");
        }

        if (balance != null)
        {
            _sb.AppendLine($"ЦМ сейчас: {balance.comError * 100:F1} см");
            _sb.AppendLine($"наклон: вперёд {balance.tiltFwdDeg:F1}°  вбок {balance.tiltSideDeg:F1}°");
        }
        if (rig != null && rig.pelvis != null)
            _sb.AppendLine($"таз Y: {rig.pelvis.position.y:F3}");

        // ЧТО ДЕЛАЮТ СУСТАВЫ — угол от позы покоя и реальное напряжение.
        // Заказчик: «хочу видеть, чему реально она учится». Без этого видно
        // только «стоит или упала», а работает ли голеностоп, гнутся ли
        // колени, двигается ли спина — не видно.
        if (cord != null && cord.lastMotor != null && cord.motorJoints != null)
        {
            int half = cord.motorJoints.Length;
            _sb.AppendLine("");
            _sb.AppendLine("<b>СУСТАВЫ: угол / напряжение</b>");
            for (int i = 0; i < half; i++)
            {
                var t = FindBone(cord.motorJoints[i]);
                if (t == null) continue;

                float ang = Quaternion.Angle(t.localRotation, Quaternion.identity);

                float act = 0f;
                if (muscles != null)
                {
                    foreach (var m in muscles.All)
                    {
                        if (m.bone != cord.motorJoints[i] || m.joint == null) continue;
                        act = m.joint.slerpDrive.maximumForce /
                              Mathf.Max(1f, RoxyMuscles.ForceFor(m.group)) * 100f;
                        break;
                    }
                }

                string col = act > 60f ? "lime" : (act > 30f ? "yellow" : "gray");
                _sb.AppendLine($"{cord.motorJoints[i],-11} {ang,5:F0}°  <color={col}>{act,3:F0}%</color>");
            }
        }

        // ВЕС НА НОГАХ
        var sk = GetComponent<RoxySkin>();
        if (sk != null)
        {
            float wl = sk.weightLeft, wr = sk.weightRight;
            float tot = wl + wr;
            if (tot > 1f)
                _sb.AppendLine($"вес: L {100f * wl / tot:F0}%   R {100f * wr / tot:F0}%");
        }

        _sb.AppendLine("");
        _sb.AppendLine("<color=gray>Space фиксатор | N сеть | R сброс</color>");

        var rect = new Rect(12, 12, 520, 560);
        GUI.Box(new Rect(rect.x - 6, rect.y - 6, rect.width + 12, rect.height + 12), "");
        GUI.Label(rect, _sb.ToString(), _style);
    }
}