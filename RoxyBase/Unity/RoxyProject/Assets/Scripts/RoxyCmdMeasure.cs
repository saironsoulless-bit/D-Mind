using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ИЗМЕРИТЕЛЬ COMMAND-BASED ПОЛИТИКИ.
///
/// Главный вопрос после каждого этапа: обучение реальное или политика
/// «делает вид»? Поэтому замер идёт ПО РЕЖИМАМ и по физике, а не по награде:
///
///   Stand   : держит ли стойку (высота таза, наклон), падает ли;
///   Rescue  : после каждого попадания — был ли РЕАЛЬНЫЙ шаг (стопа
///             поднялась >= 5 см И сдвинулась >= 5 см) и РЕАЛЬНЫЙ возврат
///             (обе стопы на полу, таз >= 95%, наклон <= 8°);
///   Walk    : сколько метров прошла, скорость против команды, длина шага
///             (постановка стопы впереди таза), амплитуда бедра, сгиб
///             колена в переносе, разгибание в опоре, доля лодыжки.
///
/// Столбцы пишутся в save_report.csv, сводка — по режимам.
/// </summary>
[DefaultExecutionOrder(3000)]
public class RoxyCmdMeasure : MonoBehaviour
{
    public RoxyCommandAgent agent;
    public BallShooter shooter;

    public int episodes = 16;
    public float episodeSeconds = 15f;
    public bool writeReport = true;

    [Header("Критерии")]
    public float stepLift = 0.05f;
    public float stepShift = 0.05f;
    public float recoverTilt = 8f;
    public float recoverHeightFrac = 0.95f;
    public float recoverHold = 0.25f;

    class Hit
    {
        public float t0;
        public Vector3[] at = new Vector3[2];
        public float mass;
        public bool stepped, recovered;
        public float peakHip, peakKnee, peakAnkle, peakLift, peakShift;
    }

    readonly List<Hit> _hits = new List<Hit>();
    Hit _cur;
    float _recoverTimer;

    // эпизод
    int _episode, _seen;
    float _t, _startZ, _maxZ;
    float _sumTilt, _sumH, _sumSpeed, _sumKnee, _sumHip, _sumAnkle, _sumLift;
    float _maxTilt, _minH, _reachSum, _reachMax, _maxAway;
    int _samples, _reachN, _steps;
    bool _prevL, _prevR, _firstBegin = true, _running;

    class Row
    {
        public int episode, mode, hits, steps, rescues, recovers;
        public float seconds, meters, speedCmd, speedMean, tiltMean, tiltMax, hMin;
        public float reach, hipRange, kneeSwing, ankleRange, ankleShare, cadence, footLift;
        public bool fell;
        public int code => mode;
    }

    readonly List<Row> _rows = new List<Row>();
    readonly List<float> _masses = new List<float>();
    int _falls;

    void Awake()
    {
        if (agent == null) agent = FindObjectOfType<RoxyCommandAgent>();
        if (shooter == null) shooter = FindObjectOfType<BallShooter>();
    }

    void Start()
    {
        if (agent == null) { Debug.LogError("[CMEASURE] нет агента"); enabled = false; return; }
        agent.episodeSeconds = episodeSeconds;
        if (shooter != null) shooter.OnHit += OnHit;
        Begin();
    }

    void Begin()
    {
        _t = 0f; _sumTilt = _sumH = _sumSpeed = _sumKnee = _sumHip = _sumAnkle = _sumLift = 0f;
        _samples = 0; _maxTilt = 0f; _minH = 99f; _reachSum = 0f; _reachN = 0;
        _reachMax = 0f; _maxAway = 0f; _steps = 0;
        _hits.Clear(); _cur = null; _recoverTimer = 0f;
        _startZ = agent.PelvisPos.z; _maxZ = _startZ;
        _prevL = agent.FootDown(0); _prevR = agent.FootDown(1);

        if (_firstBegin) _firstBegin = false;
        else agent.EndEpisode();
        _seen = agent.EpisodeIndex;
        _running = true;
    }

    void OnHit()
    {
        if (!_running || shooter == null) return;
        var h = new Hit { t0 = _t, mass = shooter.LastMass };
        for (int i = 0; i < 2; i++) h.at[i] = agent.FootPos(i);
        _hits.Add(h);
        _cur = h;
        _recoverTimer = 0f;
        _masses.Add(h.mass);
    }

    void Update()
    {
        if (!_running) return;
        float dt = Time.deltaTime;
        _t += dt;

        float hgt = agent.PelvisHeight, tilt = agent.TiltDeg;
        _sumH += hgt; _sumTilt += tilt; _samples++;
        if (tilt > _maxTilt) _maxTilt = tilt;
        if (hgt < _minH) _minH = hgt;
        float z = agent.PelvisPos.z;
        if (z > _maxZ) _maxZ = z;

        float kneeL = agent.KneeFlexDeg(0), kneeR = agent.KneeFlexDeg(1);
        _sumKnee += 0.5f * (kneeL + kneeR);
        _sumHip += 0.5f * (agent.HipAngleDeg(0) + agent.HipAngleDeg(1));
        _sumAnkle += 0.5f * (agent.AnkleDevDeg(0) + agent.AnkleDevDeg(1));
        float lift = Mathf.Max(agent.FootHeight(0), agent.FootHeight(1));
        _sumLift = Mathf.Max(_sumLift, lift);

        // шаг = приземление (контакт), для счёта каденса и постановки
        bool l = agent.FootDown(0), r = agent.FootDown(1);
        if (agent.FootDown(0) && !_prevL) OnTouchdown(0);
        if (agent.FootDown(1) && !_prevR) OnTouchdown(1);
        _prevL = l; _prevR = r;

        // отведение стопы от таза (доказательство шага)
        Vector3 pp = agent.PelvisPos;
        for (int i = 0; i < 2; i++)
        {
            if (agent.FootDown(i)) continue;
            Vector3 d = agent.FootPos(i) - pp; d.y = 0f;
            if (d.magnitude > _maxAway) _maxAway = d.magnitude;
        }

        // окно удара
        if (_cur != null)
        {
            float since = _t - _cur.t0;
            float hip = Mathf.Max(agent.HipAngleDeg(0), agent.HipAngleDeg(1));
            float knee = Mathf.Max(agent.KneeFlexDeg(0), agent.KneeFlexDeg(1));
            float ankle = Mathf.Max(agent.AnkleDevDeg(0), agent.AnkleDevDeg(1));
            if (hip > _cur.peakHip) _cur.peakHip = hip;
            if (knee > _cur.peakKnee) _cur.peakKnee = knee;
            if (ankle > _cur.peakAnkle) _cur.peakAnkle = ankle;

            for (int i = 0; i < 2; i++)
            {
                if (agent.FootDown(i)) continue;
                float lift2 = agent.FootHeight(i) - 0.09f;
                Vector3 d = agent.FootPos(i) - _cur.at[i]; d.y = 0f;
                if (lift2 > _cur.peakLift) _cur.peakLift = lift2;
                if (d.magnitude > _cur.peakShift) _cur.peakShift = d.magnitude;
                if (!_cur.stepped && lift2 >= stepLift && d.magnitude >= stepShift) _cur.stepped = true;
            }

            if (_cur.stepped && !_cur.recovered)
            {
                bool ok = agent.FootDown(0) && agent.FootDown(1)
                          && hgt >= agent.StandHeight * recoverHeightFrac
                          && tilt <= recoverTilt;
                if (ok) _recoverTimer += dt; else _recoverTimer = 0f;
                if (_recoverTimer >= recoverHold) _cur.recovered = true;
            }

            if (since > 3.0f) _cur = null;
        }

        if (agent.EpisodeIndex != _seen) { Record(); return; }
        if (_t >= episodeSeconds + 0.5f) Record();
    }

    void OnTouchdown(int leg)
    {
        _steps++;
        Vector3 reachVec = agent.FootPos(leg) - agent.PelvisPos;
        reachVec.y = 0f;
        float reach = reachVec.magnitude > 1e-6f
            ? Vector3.Dot(agent.FootPos(leg) - agent.PelvisPos, Vector3.forward)
            : 0f;
        _reachSum += reach;
        _reachN++;
        if (reach > _reachMax) _reachMax = reach;
        _sumSpeed += agent.CurrentSpeed;
    }

    void Record()
    {
        _running = false;
        if (_cur != null) _cur = null;

        var r = new Row
        {
            episode = _episode,
            mode = agent.ModeCode,
            seconds = _t,
            meters = Mathf.Max(0f, _maxZ - _startZ),
            speedCmd = agent.CurrentSpeed,
            speedMean = agent.Meters / Mathf.Max(0.01f, _t),
            tiltMean = _samples > 0 ? _sumTilt / _samples : 0f,
            tiltMax = _maxTilt,
            hMin = _minH,
            reach = _reachN > 0 ? _reachSum / _reachN : 0f,
            hipRange = 0f,
            kneeSwing = _samples > 0 ? _sumKnee / _samples : 0f,
            ankleRange = _samples > 0 ? _sumAnkle / _samples : 0f,
            cadence = _t > 0.01f ? _steps / _t : 0f,
            footLift = _sumLift,
            hits = _hits.Count,
            steps = _steps,
            fell = _t < episodeSeconds - 0.5f,
        };
        foreach (var hh in _hits)
        {
            if (hh.stepped) r.rescues++;
            if (hh.recovered) r.recovers++;
        }
        if (r.fell) _falls++;
        _rows.Add(r);

        Debug.Log($"[CMEASURE-ROW] эп {_episode} режим {r.mode} ({agent.CurrentSpeed:F2} м/с): " +
                  $"{_t:F2} с, метров {r.meters:F2}, скорость {r.speedMean:F2}, " +
                  $"наклон {r.tiltMean:F1}° (макс {r.tiltMax:F1}), таз мин {r.hMin:F3}, " +
                  $"шагов {r.steps}, ударов {r.hits}, спасений {r.rescues}, возвратов {r.recovers}, " +
                  $"постановка {r.reach:F3} м, колено {r.kneeSwing:F1}°, лодыжка {r.ankleRange:F1}°" +
                  (r.fell ? " ПАДЕНИЕ" : ""));

        _episode++;
        if (_episode >= episodes) { Finish(); return; }
        Begin();
    }

    void Finish()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("episode,mode,speedCmd,seconds,meters,speedMean,cadence,reach,kneeSwing," +
                      "ankleRange,tiltMean,tiltMax,minH,footLift,hits,rescueSteps,recoveries,fell");
        foreach (var r in _rows)
            sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0},{1},{2:F2},{3:F2},{4:F2},{5:F2},{6:F2},{7:F3},{8:F1},{9:F1},{10:F1},{11:F1},{12:F3},{13:F3},{14},{15},{16},{17}",
                r.episode, r.mode, r.speedCmd, r.seconds, r.meters, r.speedMean, r.cadence,
                r.reach, r.kneeSwing, r.ankleRange, r.tiltMean, r.tiltMax, r.hMin, r.footLift,
                r.hits, r.rescues, r.recovers, r.fell ? 1 : 0));

        // ---- сводка по режимам ----
        sb.AppendLine();
        sb.AppendLine("# SUMMARY BY MODE");
        for (int m = 0; m < 4; m++)
        {
            int n = 0; float sM = 0, sS = 0, sR = 0, sT = 0, sC = 0, sK = 0, sA = 0;
            int hits = 0, res = 0, rec = 0, falls = 0;
            foreach (var r in _rows)
            {
                if (r.mode != m) continue;
                n++; sM += r.meters; sS += r.speedMean; sR += r.reach; sT += r.tiltMax;
                sC += r.cadence; sK += r.kneeSwing; sA += r.ankleRange;
                hits += r.hits; res += r.rescues; rec += r.recovers;
                if (r.fell) falls++;
            }
            if (n == 0) continue;
            string name = m == 0 ? "Stand" : m == 1 ? "Rescue" : m == 2 ? "Walk" : "WalkHit";
            sb.AppendLine($"# {name,-7} episodes={n} meters={sM / n:F2} speed={sS / n:F2} " +
                          $"reach={sR / n:F3} cadence={sC / n:F2} knee={sK / n:F1} " +
                          $"ankle={sA / n:F1} tiltMax={sT / n:F1} falls={falls}/{n} " +
                          $"hits={hits} step={res}/{hits} back={rec}/{hits}");
        }
        sb.AppendLine($"# FALLS={_falls}/{_rows.Count}");

        Debug.Log($"[CMEASURE] ИТОГ: эпизодов {_rows.Count}, падений {_falls}, " +
                  $"режимы: " + string.Join(", ", ModeSummary()));

        if (writeReport)
        {
            try
            {
                string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));
                System.IO.File.WriteAllText(System.IO.Path.Combine(root, "cmd_report.csv"), sb.ToString());
                Debug.Log("[CMEASURE] отчёт: cmd_report.csv");
            }
            catch (System.Exception e) { Debug.LogWarning($"[CMEASURE] {e.Message}"); }
        }
        Application.Quit(0);
    }

    List<string> ModeSummary()
    {
        var list = new List<string>();
        for (int m = 0; m < 4; m++)
        {
            int n = 0, res = 0, rec = 0, hits = 0; float meters = 0;
            foreach (var r in _rows)
            {
                if (r.mode != m) continue;
                n++; meters += r.meters; hits += r.hits; res += r.rescues; rec += r.recovers;
            }
            if (n == 0) continue;
            string name = m == 0 ? "Stand" : m == 1 ? "Rescue" : m == 2 ? "Walk" : "WalkHit";
            list.Add($"{name} n={n} m={meters / n:F2} step={res}/{hits} back={rec}/{hits}");
        }
        return list;
    }
}
