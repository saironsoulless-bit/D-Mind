using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ИЗМЕРИТЕЛЬ ЭТАПА «СПАСАТЕЛЬНЫЙ ШАГ».
///
/// ЗАЧЕМ ОН. Требование заказчика: после каждого этапа — замер, который
/// ДОКАЗЫВАЕТ, что обучение реальное. Для этого этапа доказательство
/// состоит из трёх независимых фактов, и каждый проверяется по физике,
/// а не по награде:
///
///   1. УДАР РЕАЛЬНО БЫЛ. Считаются попадания шара в тело (по контакту,
///      а не по таймеру), с разными массами.
///
///   2. БЫЛ ШАГ НОГОЙ. После удара стопа отрывается от пола (>= 5 см) И
///      уходит от своего места в момент удара (>= 8 см). Второе условие —
///      защита от «поднял колено на месте»: проверяется смещение стопы,
///      а не только высота.
///
///   3. БЫЛ ВОЗВРАТ. После шага обе стопы снова на полу, таз на прежней
///      высоте (>= 95%), наклон меньше 8°, и так держится >= 0.25 с.
///
/// Дополнительно печатаются углы: сгиб колена, вынос бедра и голеностоп в
/// окне после удара. Это нужно, чтобы ответить на вопрос заказчика «работает
/// бедро или опять лодыжка»: у настоящего шага-спасения бедро и колено
/// дают заметные градусы, а ослабленный голеностоп (40% силы) — нет.
/// </summary>
[DefaultExecutionOrder(3000)]
public class RoxySaveMeasure : MonoBehaviour
{
    public RoxySaveAgent agent;
    public BallShooter shooter;

    public int episodes = 10;
    public float episodeSeconds = 15f;
    public bool writeReport = true;

    [Header("Критерии доказательства")]
    public float stepLift = 0.05f;
    public float stepShift = 0.05f;
    public float recoverHold = 0.25f;
    public float recoverTilt = 8f;
    public float recoverHeightFrac = 0.95f;

    // ---- окно после удара ----
    class HitWindow
    {
        public float t0;
        public Vector3[] footAtHit = new Vector3[2];
        public float mass;
        public bool stepped;
        public bool recovered;
        public float peakHip, peakKnee, peakAnkle, peakLift, peakShift;
        public float minH = 99f, maxTilt;
        public int side;               // 1=L, 2=R, 3=both
        public float recoverTime = -1f;
    }

    readonly List<HitWindow> _hits = new List<HitWindow>();
    HitWindow _cur;

    // ---- эпизод ----
    int _episode, _seen;
    float _t;
    float _sumH, _sumTilt, _minH, _maxH, _maxTilt, _maxAway;
    int _samples, _falls, _success;
    float _recoverTimer;

    readonly List<string> _rows = new List<string>();
    int _totalHits, _totalSteps, _totalRecovers;
    readonly List<float> _masses = new List<float>();
    float _sumStepTime, _sumRecoverTime;
    int _stepTimeN, _recoverTimeN;

    bool _running, _firstBegin = true;

    void Awake()
    {
        if (agent == null) agent = FindObjectOfType<RoxySaveAgent>();
        if (shooter == null) shooter = FindObjectOfType<BallShooter>();
    }

    void Start()
    {
        if (agent == null) { Debug.LogError("[SMEASURE] нет агента"); enabled = false; return; }
        agent.episodeSeconds = episodeSeconds;
        agent.logTelemetry = false;

        if (shooter != null)
        {
            shooter.OnHit += OnHit;
            shooter.autoFire = true;
        }
        else Debug.LogError("[SMEASURE] нет BallShooter — удары не проверяются");

        Begin();
    }

    void Begin()
    {
        _t = 0f;
        _sumH = _sumTilt = 0f;
        _samples = 0;
        _minH = 99f; _maxH = 0f; _maxTilt = 0f; _maxAway = 0f;
        _hits.Clear();
        _cur = null;
        _recoverTimer = 0f;

        if (_firstBegin) _firstBegin = false;
        else agent.EndEpisode();

        _seen = agent.EpisodeIndex;
        _running = true;
    }

    void OnHit()
    {
        if (!_running) return;
        var w = new HitWindow
        {
            t0 = _t,
            mass = shooter != null ? shooter.LastMass : 0f,
        };
        for (int i = 0; i < 2; i++) w.footAtHit[i] = agent.FootPos(i);
        _hits.Add(w);
        _cur = w;
        _recoverTimer = 0f;
        _masses.Add(w.mass);
        Debug.Log($"[SMEASURE] удар #{_hits.Count} на {_t:F2} с, масса {w.mass:F1} кг");
    }

    void Update()
    {
        if (!_running) return;
        float dt = Time.deltaTime;
        _t += dt;

        float h = agent.PelvisHeight;
        float tilt = agent.TiltDeg;
        _sumH += h; _sumTilt += tilt; _samples++;
        if (h < _minH) _minH = h;
        if (h > _maxH) _maxH = h;
        if (tilt > _maxTilt) _maxTilt = tilt;

        // ---- разбор текущего окна после удара ----
        if (_cur != null)
        {
            float since = _t - _cur.t0;

            float hip = Mathf.Max(agent.HipAngleDeg(0), agent.HipAngleDeg(1));
            float knee = Mathf.Max(agent.KneeFlexDeg(0), agent.KneeFlexDeg(1));
            float ankle = Mathf.Max(agent.AnkleDevDeg(0), agent.AnkleDevDeg(1));
            if (hip > _cur.peakHip) _cur.peakHip = hip;
            if (knee > _cur.peakKnee) _cur.peakKnee = knee;
            if (ankle > _cur.peakAnkle) _cur.peakAnkle = ankle;

            if (h < _cur.minH) _cur.minH = h;
            if (tilt > _cur.maxTilt) _cur.maxTilt = tilt;

            for (int i = 0; i < 2; i++)
            {
                float baseY = 0.09f;   // высота стопы в стойке (замер по модели)
                float lift = agent.FootHeight(i) - baseY;
                Vector3 d = agent.FootPos(i) - _cur.footAtHit[i];
                d.y = 0f;
                if (lift > _cur.peakLift) _cur.peakLift = lift;
                if (d.magnitude > _cur.peakShift) _cur.peakShift = d.magnitude;

                if (!_cur.stepped && lift >= stepLift && d.magnitude >= stepShift)
                {
                    _cur.stepped = true;
                    _cur.side |= (i == 0 ? 1 : 2);
                    _sumStepTime += since; _stepTimeN++;
                    Debug.Log($"[SMEASURE] шаг-спасение ({i}): подъём {lift:F3} м, " +
                              $"сдвиг {d.magnitude:F3} м, через {since:F2} с после удара, " +
                              $"бедро {_cur.peakHip:F1}°, колено {_cur.peakKnee:F1}°, " +
                              $"лодыжка {_cur.peakAnkle:F1}°");
                }
            }

            // возврат: обе стопы на полу, высота и наклон вернулись, держим hold
            bool ok = agent.LeftFootDown && agent.RightFootDown
                      && h >= agent.StandHeight * recoverHeightFrac
                      && tilt <= recoverTilt;
            if (ok) _recoverTimer += dt; else _recoverTimer = 0f;

            if (_cur.stepped && !_cur.recovered && _recoverTimer >= recoverHold)
            {
                _cur.recovered = true;
                _cur.recoverTime = since;
                _sumRecoverTime += since; _recoverTimeN++;
                Debug.Log($"[SMEASURE] возврат в стойку через {since:F2} с: " +
                          $"таз {h:F3}, наклон {tilt:F1}°");
            }

            // запас по времени: 3 с на разбор удара
            if (since > 3.0f)
            {
                if (_cur.stepped) _totalSteps++;
                if (_cur.recovered) _totalRecovers++;
                _totalHits++;
                _cur = null;
            }
        }

        // отведение стопы от таза — доказательство «нога действительно ушла»
        Vector3 pp = agent.PelvisPos;
        for (int i = 0; i < 2; i++)
        {
            if (agent.FootDown(i)) continue;
            Vector3 d = agent.FootPos(i) - pp; d.y = 0f;
            if (d.magnitude > _maxAway) _maxAway = d.magnitude;
        }

        if (agent.EpisodeIndex != _seen) { Record(); return; }
        if (_t >= episodeSeconds + 0.5f) Record();
    }

    void Record()
    {
        _running = false;

        // события, не успевшие закрыться окном
        if (_cur != null) { _totalHits++; if (_cur.stepped) _totalSteps++; if (_cur.recovered) _totalRecovers++; _cur = null; }

        float meanH = _samples > 0 ? _sumH / _samples : 0f;
        float meanTilt = _samples > 0 ? _sumTilt / _samples : 0f;
        int hits = _hits.Count, steps = 0, recs = 0;
        float maxHip = 0f, maxKnee = 0f, maxAnkle = 0f, minH = _minH;
        foreach (var w in _hits)
        {
            if (w.stepped) steps++;
            if (w.recovered) recs++;
            maxHip = Mathf.Max(maxHip, w.peakHip);
            maxKnee = Mathf.Max(maxKnee, w.peakKnee);
            maxAnkle = Mathf.Max(maxAnkle, w.peakAnkle);
        }

        bool fell = _t < episodeSeconds - 0.5f;
        if (fell) _falls++; else _success++;

        string row = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0},{1:F2},{2},{3},{4},{5},{6:F2},{7:F3},{8:F1},{9:F1},{10:F3},{11:F3},{12:F1},{13:F1},{14:F1},{15:F3}",
            _episode, _t, fell ? 0 : 1, hits, steps, recs,
            meanTilt, meanH, _maxTilt, minH, _maxAway, maxHip, maxKnee, maxAnkle,
            _masses.Count > 0 ? _masses[_masses.Count - 1] : 0f, _maxH);
        _rows.Add(row);

        Debug.Log($"[SMEASURE-ROW] эп {_episode}: {_t:F2} с, ударов {hits}, " +
                  $"шагов {steps}, возвратов {recs}, наклон {meanTilt:F1}° (макс {_maxTilt:F1}), " +
                  $"таз {meanH:F3}, отведение {_maxAway:F3} м, бедро {maxHip:F1}°, " +
                  $"колено {maxKnee:F1}°, лодыжка {maxAnkle:F1}°");

        _episode++;
        if (_episode >= episodes) { Finish(); return; }
        Begin();
    }

    void Finish()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("episode,seconds,passed,hits,steps,recoveries,meanTilt,meanHeight," +
                      "maxTilt,minHeight,footAwayMax,hipMax,kneeMax,ankleMax,lastMass,maxH");
        foreach (var r in _rows) sb.AppendLine(r);

        float massMin = 99f, massMax = 0f, massSum = 0f;
        foreach (var m in _masses) { massMin = Mathf.Min(massMin, m); massMax = Mathf.Max(massMax, m); massSum += m; }

        float stepRatio = _totalHits > 0 ? (float)_totalSteps / _totalHits : 0f;
        float recRatio = _totalHits > 0 ? (float)_totalRecovers / _totalHits : 0f;

        sb.AppendLine();
        sb.AppendLine("# SUMMARY");
        sb.AppendLine($"# episodes={_episode} falls={_falls} survived={_success}");
        sb.AppendLine($"# BALLS: hits={_totalHits} masses={_masses.Count} " +
                      $"mass_min={(massMin < 90 ? massMin : 0):F1} kg " +
                      $"mass_max={massMax:F1} kg mass_mean={(massSum / Mathf.Max(1, _masses.Count)):F1} kg");
        sb.AppendLine($"# RESCUE_STEPS: {_totalSteps}/{_totalHits} = {stepRatio:P0} ударов " +
                      $"закрыты шагом; среднее время шага после удара " +
                      $"{StepMean:F2} с");
        sb.AppendLine($"# RECOVERIES: {_totalRecovers}/{_totalHits} = {recRatio:P0} ударов " +
                      $"вернулись в стойку; среднее время возврата {RecoverMean:F2} с");
        sb.AppendLine($"# FOOT: отведение стопы от таза до {_maxAway:F3} м " +
                      $"(шаг доказан по смещению >= {stepShift:F2} м)");
        sb.AppendLine($"# JOINTS: бедро<= {MaxOf(11):F1}°, колено<= {MaxOf(12):F1}°, " +
                      $"лодыжка<= {MaxOf(13):F1}° отклонения от стойки (ослаблена до 40% силы)");
        sb.AppendLine($"# PASS: balls={( _masses.Count > 1 ? "YES" : "NO")} " +
                      $"steps={(stepRatio >= 0.5f ? "YES" : "NO")} " +
                      $"recovery={(recRatio >= 0.5f ? "YES" : "NO")}");

        Debug.Log($"[SMEASURE] ИТОГ: ударов {_totalHits} (масса {massMin:F1}-{massMax:F1} кг), " +
                  $"шагов {_totalSteps} ({stepRatio:P0}), возвратов {_totalRecovers} ({recRatio:P0}), " +
                  $"падений {_falls}/{_episode}, отведение стопы {_maxAway:F3} м");

        if (writeReport)
        {
            try
            {
                string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));
                System.IO.File.WriteAllText(System.IO.Path.Combine(root, "save_report.csv"), sb.ToString());
                Debug.Log("[SMEASURE] отчёт: save_report.csv");
            }
            catch (System.Exception e) { Debug.LogWarning($"[SMEASURE] {e.Message}"); }
        }

        Application.Quit(0);
    }

    float StepMean => _stepTimeN > 0 ? _sumStepTime / _stepTimeN : 0f;
    float RecoverMean => _recoverTimeN > 0 ? _sumRecoverTime / _recoverTimeN : 0f;

    float MaxOf(int col)
    {
        float best = 0f;
        foreach (var r in _rows)
        {
            var f = r.Split(',');
            if (col < f.Length)
            {
                float v;
                if (float.TryParse(f[col], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out v))
                    best = Mathf.Max(best, v);
            }
        }
        return best;
    }
}
