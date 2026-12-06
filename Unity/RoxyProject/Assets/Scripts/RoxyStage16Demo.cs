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

        Debug.Log("[S16] стойка подготовлена");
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
        }

        Debug.Log($"[S16] старт: сенсоров {(cord != null ? cord.SensorCount : 0)}, " +
                  $"выходов {(cord != null ? cord.MotorCount : 0)}, " +
                  $"мозг {(cord != null && cord.brain != null ? "загружен" : "НЕТ")}");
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
                PrepareStance();                 // ОБЯЗАТЕЛЬНО до включения сети
                if (rig != null) rig.SetFrozen(false);
                if (cord != null) cord.active = true;
                BeginMeasure();
                Debug.Log("[S16] автозапуск: поза выставлена, сеть включена");
            }
        }

        if (measuring && rig != null && rig.pelvis != null)
        {
            elapsed += Time.deltaTime;
            float h = rig.pelvis.position.y;
            minHeight = Mathf.Min(minHeight, h);
            if (balance != null) maxComError = Mathf.Max(maxComError, balance.comError);
        }
    }

    void BeginMeasure()
    {
        measuring = true;
        elapsed = 0f;
        startHeight = rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f;
        minHeight = startHeight;
        maxComError = 0f;
    }

    void OnGUI()
    {
        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true };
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

        _sb.AppendLine("");
        _sb.AppendLine("<color=gray>Space фиксатор | N сеть | R сброс</color>");

        var rect = new Rect(12, 12, 460, 300);
        GUI.Box(new Rect(rect.x - 6, rect.y - 6, rect.width + 12, rect.height + 12), "");
        GUI.Label(rect, _sb.ToString(), _style);
    }
}