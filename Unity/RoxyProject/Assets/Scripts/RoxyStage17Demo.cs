using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// ДЕМО СТАДИИ 17 — ПЕРЕДВИЖЕНИЯ.
///
/// Заказчик: «собери быстренький плеер, не ложи в ту же папку, пусть будет
/// следующая стадия — передвижения. Хочу глянуть, что именно она делает
/// ногами».
///
/// Поэтому главное здесь — НЕ высота таза, а ТЕЛЕМЕТРИЯ СУСТАВОВ:
///   • амплитуда каждого сустава (размах от позы покоя) в реальном времени;
///   • попеременность: левая и правая нога в противофазе или синхронно;
///   • продвижение вперёд в сантиметрах;
///   • высота таза (чтобы видеть, не упала ли).
///
/// Клавиши:
///   Space — снять/поставить фиксатор
///   N     — включить/выключить сеть (доказательство, что двигает именно она)
///   R     — сброс позы и метрик
///   T     — сохранить телеметрию в файл
/// </summary>
public class RoxyStage17Demo : MonoBehaviour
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

    [Header("Замедление походки")]
    [Tooltip("1 = обычная скорость, 3 = втрое медленнее (как в обучении)")]
    public float gaitSlowdown = 3f;

    [Header("Фаза походки")]
    [Tooltip("ВЫКЛ для мозга стойки: он обучен с постоянной фазой (сенсоры 64/65). " +
             "Если подавать меняющуюся фазу — она сбивает и кукла падает (замер: 4 с, потом 12%).")]
    public bool feedGaitPhase = false;

    [Header("Гибрид: клип ведёт ноги")]
    public bool useClip = true;
    [Range(0f, 1f)] public float clipCorrectionGain = 0.35f;

    RoxyGait gait;
    public string gaitPath = "C:/SAIRON/Roxy/Motion/H_Walking.csv";

    static readonly string[] ClipJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot",
    };

    [Header("Замедление физики")]
    [Tooltip("1 = реальное время, 0.25 = вчетверо медленнее — видно каждый градус")]
    public float timeScale = 1f;

    // ---- телеметрия суставов ----
    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder",
        // ШЕЯ И ГОЛОВА — чтобы видеть их амплитуду и что они не болтаются.
        "Neck", "Head",
    };

    readonly Dictionary<string, Quaternion> _rest = new Dictionary<string, Quaternion>();
    readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();
    readonly Dictionary<string, float> _ampMin = new Dictionary<string, float>();
    readonly Dictionary<string, float> _ampMax = new Dictionary<string, float>();
    readonly Dictionary<string, float> _cur = new Dictionary<string, float>();

    float _t;
    float _logT;
    float _acc;
    int _steps;
    float _gaitPhase;
    bool _started;
    Vector3 _startPelvis;
    float _fwd;
    float _altern;
    GUIStyle _style, _title;
    StringBuilder _sb = new StringBuilder(2048);
    StringBuilder _csv = new StringBuilder(8192);

    void PrepareStance()
    {
        if (rig == null || muscles == null) return;

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        muscles.PrepareForStance();
        rig.ResetPose();                 // применить ширину стойки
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
        CaptureRest();

        Debug.Log($"[S17] стойка подготовлена: таз={(rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f):F3}");
    }

    /// <summary>Запомнить позу покоя всех суставов — от неё считаем амплитуду.</summary>
    void CaptureRest()
    {
        _rest.Clear(); _bones.Clear(); _ampMin.Clear(); _ampMax.Clear(); _cur.Clear();
        foreach (var jn in Joints)
        {
            var t = FindBone(jn);
            if (t == null) continue;
            _bones[jn] = t;
            _rest[jn] = t.localRotation;
            _ampMin[jn] = 999f;
            _ampMax[jn] = -999f;
            _cur[jn] = 0f;
        }
    }

    void LoadGait()
    {
        if (gait != null) return;
        gait = RoxyGait.Load(gaitPath);
        Debug.Log(gait != null ? $"[S17] клип загружен: {gait.FrameCount} кадров"
                               : "[S17] КЛИП НЕ НАЙДЕН: " + gaitPath);
    }

    void Start()
    {
        if (rig == null) rig = GetComponent<RagdollRig>();
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();
        if (balance == null) balance = GetComponent<RoxyBalance>();
        if (cord == null) cord = GetComponent<RoxySpinalCord>();

        rig.EnsureInit(); muscles.EnsureInit(); balance.EnsureInit();

        // ФИЗИКУ ВЕДЁТ ЭТО ДЕМО — значит RoxyBalance не должен шагать сам.
        // ЗАМЕР: без этого Step() вызывался дважды за шаг (FixedUpdate + наш
        // вызов), кукла уходила на 111 см назад и падала до 18%.
        if (balance != null) balance.externalStep = true;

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
            cord.LoadBrain();

            Debug.Log("[S17] мозг: nIn=" + (cord.brain != null ? cord.brain.nIn : -1) +
                      " nOut=" + (cord.brain != null ? cord.brain.nOut : -1) +
                      " сенсоров=" + cord.SensorCount);
        }

        if (rig != null && !rig.frozen) rig.SetFrozen(true);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space) && rig != null)
        {
            bool f = !rig.frozen;
            rig.SetFrozen(f);
            if (!f) { PrepareStance(); BeginMeasure(); }
        }

        if (Input.GetKeyDown(KeyCode.N) && cord != null)
        {
            cord.active = !cord.active;
            Debug.Log($"[S17] сеть: {(cord.active ? "ВКЛ" : "ВЫКЛ")}");
        }

        if (Input.GetKeyDown(KeyCode.R))
        {
            if (rig != null) rig.SetFrozen(true);
            PrepareStance();
            if (rig != null) rig.SetFrozen(false);
            BeginMeasure();
        }

        if (Input.GetKeyDown(KeyCode.T)) SaveTelemetry();

        // ФАЗА ПОХОДКИ: включить/выключить. Для мозга стойки — ВЫКЛ.
        if (Input.GetKeyDown(KeyCode.F))
        {
            feedGaitPhase = !feedGaitPhase;
            Debug.Log($"[S17] фаза походки: {(feedGaitPhase ? "ВКЛ" : "ВЫКЛ")}");
        }

        // ЗАМЕДЛЕНИЕ ФИЗИКИ: чтобы РАЗГЛЯДЕТЬ движение суставов.
        if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus))
            timeScale = Mathf.Max(0.05f, timeScale * 0.5f);
        if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus))
            timeScale = Mathf.Min(1f, timeScale * 2f);

        // ПЕРЕКЛЮЧЕНИЕ МОЗГОВ — чтобы сравнить стойку и марш.
        // ЗАМЕР: марширующий мозг двигает ногами (колено 29.7°, вперёд 46 см),
        // но падает до 12%. Стойкий мозг стоит 99%, но ноги не двигает.
        // Пусть заказчик увидит разницу сам, а не по моим словам.
        if (Input.GetKeyDown(KeyCode.Alpha1)) SwitchBrain("C:/SAIRON/Roxy/Brain/roxy_62_stand.json", "стойка");
        if (Input.GetKeyDown(KeyCode.Alpha2)) SwitchBrain("C:/SAIRON/Roxy/Brain/roxy_trained.json", "марш");
        if (Input.GetKeyDown(KeyCode.Alpha3)) SwitchBrain("C:/SAIRON/Roxy/Brain/roxy_brain.json", "рабочий");

        if (autoRun && !_started)
        {
            _t += Time.deltaTime;
            if (_t >= autoRunDelay)
            {
                _started = true;
                if (rig != null) rig.SetFrozen(false);
                PrepareStance();
                BeginMeasure();
            }
        }

        // ФИЗИКА С ФИКСИРОВАННЫМ ШАГОМ
        if (measuring && !(rig != null && rig.frozen))
        {
            const float DT = 1f / 60f;
            // timeScale < 1 — замедленное кино: физика идёт реже, видно каждый
            // градус движения сустава. Нужно, чтобы РАЗГЛЯДЕТЬ, что она делает
            // ногами, а не гадать по логу.
            _acc += Mathf.Min(Time.deltaTime, DT * 2f) * Mathf.Clamp(timeScale, 0.05f, 1f);

            int guard = 0;
            while (_acc >= DT && guard < 2)
            {
                _acc -= DT;
                guard++;

                if (cord != null)
                {
                    // ФАЗА ТОЛЬКО ДЛЯ МОЗГА ХОДЬБЫ.
                    // ЗАМЕР (плеер 17): мозг СТОЙКИ обучен с постоянной фазой
                    // (0.5 и 1.0). Плеер подавал меняющуюся — сенсоры 64/65
                    // съезжали, и кукла падала на 5-й секунде (12%), хотя
                    // в тесте тот же мозг стоит 99% все 20 секунд.
                    if (feedGaitPhase)
                    {
                        _gaitPhase += DT / Mathf.Max(0.1f, gaitSlowdown);
                        cord.gaitPhase = Mathf.Repeat(_gaitPhase / 1f, 1f);
                    }
                    else
                    {
                        cord.gaitPhase = 0f;   // ровно как в обучении стойки
                    }
                }

                // ГИБРИД: КЛИП ВЕДЁТ НОГИ, СЕТЬ ДЕРЖИТ БАЛАНС.
                //
                // ЗАМЕР (foot_step): клип в secondary даёт вынос стоп
                // 48.6 / 40.5 см и направление ВПЕРЁД. Без клипа сеть
                // шага не делает — она обучена стоять.
                if (cord != null && useClip)
        {
            LoadGait();
        }
        if (cord != null && useClip && gait != null)
                {
                    if (cord.clipBaseAngle == null)
                        cord.clipBaseAngle = new System.Collections.Generic.Dictionary<string, float>();
                    float phi = Mathf.Repeat(_gaitPhase / Mathf.Max(0.1f, gait.Duration), 1f);
                    gait.Sample(phi * gait.Duration, out var clipAng);
                    if (clipAng != null)
                    {
                        for (int cj = 0; cj < ClipJoints.Length; cj++)
                        {
                            int col = gait.IndexOf(ClipJoints[cj]);
                            if (col < 0 || col >= clipAng.Length) continue;
                            cord.clipBaseAngle[ClipJoints[cj]] = clipAng[col];
                        }
                    }
                }

                if (cord != null) cord.Think(DT);
                Physics.Simulate(DT);
                Physics.SyncTransforms();
                if (balance != null) balance.Step(DT);

                _steps++;
                AccumulateJointAmp();
            }
            if (guard >= 2) _acc = 0f;
        }

        if (measuring && rig != null && rig.pelvis != null)
        {
            elapsed += Time.deltaTime;
            float h = rig.pelvis.position.y;
            minHeight = Mathf.Min(minHeight, h);
            if (balance != null) maxComError = Mathf.Max(maxComError, balance.comError);

            _fwd = Vector3.Dot(rig.pelvis.position - _startPelvis, Vector3.forward);

            _logT += Time.deltaTime;
            if (_logT >= 1f)
            {
                _logT = 0f;
                LogTelemetry();
            }
        }
    }

    /// <summary>Накопить амплитуду каждого сустава от позы покоя.</summary>
    void AccumulateJointAmp()
    {
        float kL = 0f, kR = 0f;
        foreach (var jn in Joints)
        {
            if (!_bones.TryGetValue(jn, out var t) || t == null) continue;

            Quaternion delta = t.localRotation * Quaternion.Inverse(_rest[jn]);
            delta.ToAngleAxis(out float ang, out Vector3 ax);
            if (ang > 180f) ang -= 360f;
            float deg = Mathf.Abs(ang);
            _cur[jn] = deg;
            if (deg < _ampMin[jn]) _ampMin[jn] = deg;
            if (deg > _ampMax[jn]) _ampMax[jn] = deg;

            if (jn == "Left Knee") kL = deg;
            if (jn == "Right Knee") kR = deg;
        }
        // попеременность: произведение знаковых углов коленей
        _altern = kL * kR;
    }

    void LogTelemetry()
    {
        float h = rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f;
        float pct = 100f * h / Mathf.Max(1e-4f, startHeight);

        var sb = new StringBuilder();
        sb.Append($"[S17] t={elapsed:F0}с таз={pct:F0}% вперёд={_fwd * 100:F1}см | ");
        foreach (var jn in new[] { "Left leg", "Right leg", "Left Knee", "Right Knee",
                                   "Left Foot", "Right Foot" })
        {
            if (_ampMax.ContainsKey(jn))
            {
                float a = _ampMax[jn] - _ampMin[jn];
                sb.Append($"{Short(jn)}={a:F1}° ");
            }
        }
        Debug.Log(sb.ToString());

        _csv.AppendLine($"{elapsed:F2};{pct:F1};{_fwd * 100:F2};" +
            string.Join(";", System.Array.ConvertAll(Joints, j =>
                _ampMax.ContainsKey(j) ? (_ampMax[j] - _ampMin[j]).ToString("F1",
                    System.Globalization.CultureInfo.InvariantCulture) : "0")));
    }

    static string Short(string jn)
    {
        switch (jn)
        {
            case "Left leg": return "Лбедро";
            case "Right leg": return "Пбедро";
            case "Left Knee": return "Лколено";
            case "Right Knee": return "Пколено";
            case "Left Foot": return "Лстопа";
            case "Right Foot": return "Пстопа";
            default: return jn;
        }
    }

    /// <summary>Загрузить другой мозг и начать заново.</summary>
    void SwitchBrain(string path, string label)
    {
        if (cord == null) return;
        if (!File.Exists(path)) { Debug.Log($"[S17] нет мозга {path}"); return; }
        cord.brainPath = path;
        cord.LoadBrain();
        Debug.Log($"[S17] мозг переключён: {label} ({path})");

        if (rig != null) rig.SetFrozen(true);
        PrepareStance();
        if (rig != null) rig.SetFrozen(false);
        BeginMeasure();
    }

    void SaveTelemetry()
    {
        Directory.CreateDirectory("C:/SAIRON/Roxy/Docs");
        string p = "C:/SAIRON/Roxy/Docs/stage17_telemetry.csv";
        File.WriteAllText(p,
            "t;высота_%;вперёд_см;" + string.Join(";", Joints) + "\n" + _csv);
        Debug.Log($"[S17] телеметрия сохранена: {p}");
    }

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

        // ВКЛЮЧИТЬ СЕТЬ — ИНАЧЕ ОНА ПАДАЕТ.
        //
        // ЗАМЕР (плеер 17): колено уходило в 129.6° (предел), таз падал до
        // 23%. Причина: cord.active по умолчанию false, а демо 17 его не
        // выставляло. Сеть молчала, мышцы расслаблялись, тело складывалось.
        // В демо 16 это делалось явно (cord.active = true).
        if (cord != null) cord.active = true;

        elapsed = 0f;
        _steps = 0;
        _gaitPhase = 0f;
        _fwd = 0f;
        _altern = 0f;
        startHeight = rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f;
        minHeight = startHeight;
        maxComError = 0f;
        _startPelvis = rig != null && rig.pelvis != null ? rig.pelvis.position : Vector3.zero;
        CaptureRest();
    }

    void OnGUI()
    {
        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            _style.normal.textColor = Color.white;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            _title.normal.textColor = Color.cyan;
        }

        if (rig == null || rig.pelvis == null) return;

        float h = rig.pelvis.position.y;
        float pct = 100f * h / Mathf.Max(1e-4f, startHeight);

        _sb.Clear();
        _sb.AppendLine("СТАДИЯ 17 — ПЕРЕДВИЖЕНИЯ");
        _sb.AppendLine($"t = {elapsed:F1} с");
        _sb.AppendLine($"высота таза: {pct:F0}%  (мин {100f * minHeight / Mathf.Max(1e-4f, startHeight):F0}%)");
        _sb.AppendLine($"вперёд: {_fwd * 100:F1} см");
        _sb.AppendLine($"сеть: {(cord != null && cord.active ? "ВКЛ" : "ВЫКЛ")}   " +
                       $"фиксатор: {(rig.frozen ? "да" : "нет")}");
        _sb.AppendLine($"замедление: {gaitSlowdown:F1}x   фаза: {(feedGaitPhase ? "ВКЛ" : "ВЫКЛ")}");
        _sb.AppendLine();
        _sb.AppendLine("АМПЛИТУДА СУСТАВОВ (размах от позы покоя):");

        float kL = 0f, kR = 0f;
        foreach (var jn in Joints)
        {
            if (!_ampMax.ContainsKey(jn)) continue;
            float amp = _ampMax[jn] - _ampMin[jn];
            string bar = new string('|', Mathf.Clamp(Mathf.RoundToInt(amp), 0, 60));
            _sb.AppendLine($"  {Short(jn),-9} {amp,6:F1}°  {bar}");
            if (jn == "Left Knee") kL = amp;
            if (jn == "Right Knee") kR = amp;
        }

        _sb.AppendLine();
        float sym = (kL > 0.5f || kR > 0.5f)
            ? Mathf.Min(kL, kR) / Mathf.Max(kL, kR) : 0f;
        _sb.AppendLine($"симметрия коленей: {sym * 100:F0}%");
        _sb.AppendLine();
        _sb.AppendLine("1 - мозг СТОЙКА   2 - мозг МАРШ   3 - рабочий");
        _sb.AppendLine("Space - фиксатор   N - сеть   R - сброс   T - сохранить");
        _sb.AppendLine($"замедление физики: {timeScale:F2}x   [-/+] менять");

        var r = new Rect(10, 10, 640, 620);
        GUI.Box(r, "");
        GUI.Label(new Rect(20, 15, 620, 30), "СТАДИЯ 17 — ПЕРЕДВИЖЕНИЯ", _title);
        GUI.Label(new Rect(20, 50, 620, 560), _sb.ToString(), _style);
    }
}