using UnityEngine;

/// <summary>
/// ПРАВИЛЬНАЯ СТОЙКА НА ОБУЧЕННОМ МОЗГЕ — не статуя.
///
/// Заказчик: «что насчёт подключения стоящей? правильной стоящей,
/// не статуи». Разница принципиальная:
///
///   • СТАТУЯ — тело заморожено (rig.frozen или kinematic), физика не
///     трогает кости. Стоит идеально, но это не работа сети.
///   • ПРАВИЛЬНАЯ СТОЙКА — тело живое (frozen=false, динамическое),
///     гравитация его тянет вниз, а RoxySpinalCord с мозгом
///     roxy_final_pose.json подаёт моменты в мышцы и УДЕРЖИВАЕТ.
///
/// Доказательство, что держит именно сеть: выключи сеть (клавиша N) —
/// она упадёт. Мастер это проверял: «без сети падает — значит держит
/// именно сеть, а не скрипт».
///
/// Поэтому здесь:
///   • физикой управляет RoxyDriver (порядок Think -> Simulate -> Step
///     строго как при обучении; иначе стойка рушится, замер мастера);
///   • мозг грузится с диска явно, а не «как найдётся»;
///   • стойка готовится тем же PrepareStance, что в Stage 16;
///   • клавиша N выключает сеть — и это видно.
/// </summary>
[DefaultExecutionOrder(-50)]
public class RoxyStanceView : MonoBehaviour
{
    public RagdollRig rig;
    public RoxyMuscles muscles;
    public RoxyBalance balance;
    public RoxySpinalCord cord;
    public RoxySkin skin;

    [Tooltip("Мозг стойки. Хеш D2E54488 — тот самый, что держал 100%")]
    public string brainPath = "C:/SAIRON/Roxy/Brain/roxy_final_pose.json";

    [Tooltip("Сколько секунд ждать перед включением сети")]
    public float settleTime = 1.0f;

    [Header("Состояние (только чтение)")]
    public bool brainOn;
    public float pelvisHeight;
    public float comErrorCm;
    public float tiltDeg;
    public float startHeight;

    float _t;
    bool _accReset;
    bool _ready;

    void Start()
    {
        if (rig == null) rig = GetComponent<RagdollRig>();
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();
        if (balance == null) balance = GetComponent<RoxyBalance>();
        if (cord == null) cord = GetComponent<RoxySpinalCord>();
        if (skin == null) skin = GetComponent<RoxySkin>();

        if (rig == null) { Debug.LogError("[STANCE] нет RagdollRig"); enabled = false; return; }

        rig.EnsureInit();
        if (muscles != null) muscles.EnsureInit();
        if (balance != null) balance.EnsureInit();

        if (skin == null) skin = GetComponent<RoxySkin>();
        if (skin != null) { skin.rig = rig; skin.EnsureInit(); }

        // --- спинной мозг ---
        if (cord == null) cord = GetComponent<RoxySpinalCord>();
        if (cord != null)
        {
            cord.rig = rig;
            cord.muscles = muscles;
            cord.body = balance;
            cord.skin = skin;
            cord.motorJoints = new[]
            {
                "Left leg", "Right leg", "Left Knee", "Right Knee",
                "Left Foot", "Right Foot", "Spine", "Chest",
                "Left Shoulder", "Right Shoulder", "Neck", "Head",
            };
            cord.brainPath = brainPath;
            cord.EnsureInit();
            cord.LoadBrain();
        }

        // --- ФИЗИКА: драйвер ДОЛЖЕН быть, иначе тела висят -------
        var drv = GetComponent<RoxyDriver>();
        if (drv == null) drv = gameObject.AddComponent<RoxyDriver>();
        drv.cord = cord;
        drv.balance = balance;
        drv.enabled = true;

        if (cord != null) { cord.active = true; }

        // ПОСЛЕДОВАТЕЛЬНОСТЬ СТРОГО КАК В RoxyStandTest (там стойка 99%).
        //
        // ЗАМЕР (плеер просмотра): кукла падала за 2 с, «выбрасывала ногу
        // вперёд, будто пытается шагать». Причина — Я ПРОПУСТИЛ вызов
        // ResetPose() МЕЖДУ PrepareForStance и снятием фиксатора.
        // Именно там применяется ШИРИНА СТОЙКИ (StanceAbduction 12°,
        // стопы 44.7 см вместо 17.1). Без него стойка узкая, сенсоры врут,
        // и мозг, обученный на широкой стойке, выдаёт команды шага —
        // отсюда «пытается идти» и падение.
        //
        // Замер мастера: без этого вызова тот же мозг падал до 17%,
        // с ним — держал 99%. Разница только в порядке вызовов.
        rig.SetFrozen(true);
        if (muscles != null) muscles.PrepareForStance();
        rig.ResetPose();                 // <-- ШИРИНА СТОЙКИ, критично
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        if (muscles != null) muscles.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int w = 0; w < 5; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        if (balance != null) balance.ResetState();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        startHeight = PelvisHeight();
        _ready = true;
        brainOn = true;

        Debug.Log($"[STANCE] старт: высота {startHeight:F3}, frozen={rig.frozen}, " +
                  $"мозг {(cord != null && cord.brain != null ? cord.brain.nIn + "->" + cord.brain.nOut : "НЕТ")}, " +
                  $"драйвер={drv.enabled}");
    }

    void Update()
    {
        // Стойка уже подготовлена в Start, мозг включён там же.
        // Здесь только разрешаем драйверу первый шаг.
        if (!_ready) return;
        if (!_accReset)
        {
            _accReset = true;
            var drv0 = GetComponent<RoxyDriver>();
            if (drv0 != null) drv0.ResetAccumulator();
            if (cord != null) cord.StandUp();
        }

        // --- клавиша N: включить/выключить сеть (доказательство) ---
        if (Input.GetKeyDown(KeyCode.N) && cord != null)
        {
            brainOn = !brainOn;
            cord.active = brainOn;
            Debug.Log($"[STANCE] сеть {(brainOn ? "ВКЛ" : "ВЫКЛ")}");
        }

        if (Input.GetKeyDown(KeyCode.R))
        {
            rig.ResetPose();
            if (muscles != null) muscles.PrepareForStance();
            Physics.SyncTransforms();
            Debug.Log("[STANCE] поза сброшена");
        }

        // --- телеметрия ---
        pelvisHeight = PelvisHeight();
        comErrorCm = balance != null ? balance.comError * 100f : 0f;

        var chest = Find("Chest");
        tiltDeg = chest != null
            ? Vector3.Angle(chest.up, Vector3.up)
            : 0f;

        // ПЕРИОДИЧЕСКИЙ ЗАМЕР В ЛОГ — чтобы стойку было видно цифрами,
        // а не «на глаз». Первая версия падала молча: компонент агента
        // перебивал режим физики, и в логе не было ни одной строки.
        _logT += Time.deltaTime;
        if (_logT >= 1f)
        {
            _logT = 0f;
            // ФОРМАТ CSV — INVARIANT CULTURE.
            // ЗАМЕР: при русской локали F1 даёт "61,7", и строка
            // "61,7,100,0,863,..." не разбирается: запятая служит и
            // десятичным разделителем, и разделителем колонок.
            // Из-за этого мой же парсер выдал «мин 0%» — ложное падение.
            string line = string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0:F1},{1:F0},{2:F3},{3:F1},{4:F1},{5},{6}",
                Time.timeSinceLevelLoad, HeightPercent, pelvisHeight,
                comErrorCm, tiltDeg, brainOn ? 1 : 0, Physics.simulationMode);
            _sb.AppendLine(line);

            // ПИШЕМ В ФАЙЛ САМИ: у этого плеера Player.log не создаётся
            // (проверено — файла нет вообще), поэтому полагаться на него нельзя.
            try
            {
                System.IO.Directory.CreateDirectory(@"C:\SAIRON\Roxy\Docs");
                System.IO.File.WriteAllText(@"C:\SAIRON\Roxy\Docs\stance_telemetry.csv",
                    "t,heightPct,pelvisY,comCm,tiltDeg,brainOn,physics\n" + _sb.ToString());
            }
            catch { }
        }
    }

    float _logT;
    readonly System.Text.StringBuilder _sb = new System.Text.StringBuilder();

    float PelvisHeight() => rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f;

    Transform Find(string n)
    {
        if (rig == null || rig.bones == null) return null;
        foreach (var b in rig.bones) if (b != null && b.name == n) return b;
        return null;
    }

    /// <summary>Доля высоты от стартовой — 100% значит не просела.</summary>
    public float HeightPercent => startHeight > 0.01f ? 100f * pelvisHeight / startHeight : 0f;
}

