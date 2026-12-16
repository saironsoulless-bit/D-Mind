using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ИЗМЕРИТЕЛЬ ШАГА V2: метры, падения и КАЧЕСТВО ОТТАЛКИВАНИЯ.
///
/// ЧТО СЧИТАЕТСЯ И ПОЧЕМУ ИМЕННО ТАК.
///
/// 1) ФАЗА — по ПОДЪЁМУ СТОПЫ ОТНОСИТЕЛЬНО СТОЙКИ (agent.FootLift), а не по
///    лучу 0.25 м. Луч входит в НАБЛЮДЕНИЯ агента и менять его нельзя, но
///    как признак фазы он слеп: считает стопу «на полу» и на высоте 15 см.
///    Прошлый замер дал 0.00 переключений контакта за эпизод при колене
///    47.5° «в переносе» — то есть по лучу фаза не менялась ВООБЩЕ.
///
/// 2) PUSH-OFF — РАЗГИБАНИЕ КОЛЕНА В ОПОРЕ. Именно этого не хватало:
///    политика подгибала колено и не разгибала. Считается сумма градусов
///    разгибания за опору (только когда колено было согнуто и стопа уже
///    позади таза) и число опор с настоящим толчком.
///
/// 3) АМПЛИТУДА БЕДРА за шаг — полный размах (вперёд + назад). Прошлый
///    измеритель считал только вынос ВПЕРЁД, поэтому «бедро почти не
///    участвует» было видно как 27° (норма!) при фактически статичном
///    бедре: 27° — это поза приседа, а не размах.
///
/// 4) АМПЛИТУДА ЛОДЫЖКИ и её ДОЛЯ в движении. Перекат — это когда лодыжка
///    двигается, а колено и бедро стоят. Доля = |Δлодыжка| / (|Δлодыжка| +
///    |Δколено| + |Δбедро|) в опоре. У настоящего шага она < 0.4.
///
/// 5) СТАТИКА: доля кадров двойной опоры и доля кадров, когда стопа не
///    поднималась вовсе. Присед с перекатом даёт двойную опору ~1.0.
/// </summary>
[DefaultExecutionOrder(3000)]
public class RoxyWalkerMeasure : MonoBehaviour
{
    public RoxyWalkerAgent agent;
    public int episodes = 8;
    public float episodeSeconds = 15f;
    public bool writeReport = true;

    int _episode, _seen;
    float _t, _startZ, _maxZ;
    float _sumSpeed, _sumVert, _sumSlip, _sumKnee, _sumHip, _sumAnkle;
    float _sumSwingKnee, _sumGate;
    int _samples, _vertCount, _swingSamples, _physEpisodes;
    float _maxFootLift, _maxKnee, _maxAnkle;

    // фаза и доли
    int _doubleFrames, _singleFrames, _downFrames, _frameCount;
    float _sumAnkleMove, _sumLegMove;

    // агрегаты агента: максимум по ходу эпизода (агент обнуляет их сам)
    int _maxSteps, _maxPushEvents;
    float _maxPushDeg, _pushOffExt, _extRate, _hipRange, _hipRangeMax;
    float _ankleRange, _ankleRangeMax;

    // Постановка стопы впереди таза: усредняется ПО ШАГАМ (событиям
    // приземления), потому что именно за это платит награда.
    float _reachAhead, _maxLateral;
    int _reachN;
    float _reachSum;
    bool _prevDownL, _prevDownR;

    float _prevAnkleL, _prevAnkleR, _prevKneeL, _prevKneeR, _prevHipL, _prevHipR;
    bool _hasPrev;

    /// <summary>Колонки отчёта — в одном месте, чтобы не разъезжались
    /// индексы между записью строки и подсчётом средних.</summary>
    static readonly string[] Cols =
    {
        "episode", "seconds", "meters", "meanSpeed", "targetSpeed", "steps",
        "cadence", "swingKneeFlex", "kneeAll", "pushOffExt", "pushOffEvents",
        "extRate", "hipRange", "hipRangeMax", "ankleRange", "ankleShare",
        "metersPerStep", "footLiftMax", "doubleSupportFrac", "footSlip",
        "pelvisVertSpeed", "reward", "reachAhead", "lateralSplit",
    };

    readonly List<string[]> _rows = new List<string[]>();
    float _bestMeters, _sumMeters, _sumSurvive, _sumReward;
    int _falls;
    float _globalMinH = float.MaxValue, _globalMaxH = -float.MaxValue;

    bool _running, _firstBegin = true, _discardFirst = true;

    void Awake() { if (agent == null) agent = FindObjectOfType<RoxyWalkerAgent>(); }

    void Start()
    {
        if (agent == null) { Debug.LogError("[WMEASURE] no agent"); enabled = false; return; }
        agent.episodeSeconds = episodeSeconds;
        agent.logTelemetry = false;

        var argv = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < argv.Length - 1; i++)
        {
            if (argv[i] != "-speed") continue;
            float v;
            if (float.TryParse(argv[i + 1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out v))
            {
                agent.randomizeSpeedEachEpisode = false;
                agent.targetWalkingSpeed = v;
                Debug.Log($"[WMEASURE] fixed target speed {v:F2} m/s");
            }
        }

        Begin();
    }

    void Begin()
    {
        _t = 0f;
        _sumSpeed = _sumVert = _sumSlip = _sumKnee = _sumHip = _sumAnkle = 0f;
        _sumSwingKnee = _sumGate = 0f;
        _samples = _vertCount = _swingSamples = 0;
        _doubleFrames = _singleFrames = _downFrames = _frameCount = 0;
        _sumAnkleMove = _sumLegMove = 0f;
        _maxSteps = _maxPushEvents = 0;
        _maxPushDeg = _pushOffExt = _hipRange = _hipRangeMax = 0f;
        _ankleRange = _ankleRangeMax = 0f;
        _reachAhead = _maxLateral = 0f;
        _reachN = 0; _reachSum = 0f;
        _prevDownL = _prevDownR = false;
        _maxFootLift = _maxKnee = _maxAnkle = 0f;
        _hasPrev = false;

        _startZ = agent.PelvisZ;
        _maxZ = _startZ;

        if (_firstBegin) _firstBegin = false;
        else agent.EndEpisode();

        _seen = agent.EpisodeIndex;
        _running = true;
    }

    void Update()
    {
        if (!_running) return;
        _t += Time.deltaTime;

        float h = agent.PelvisHeight;
        if (h < _globalMinH) _globalMinH = h;
        if (h > _globalMaxH) _globalMaxH = h;

        float z = agent.PelvisZ;
        if (z > _maxZ) _maxZ = z;

        float liftL = agent.FootLift(0), liftR = agent.FootLift(1);
        float kneeL = agent.KneeFlexDeg(0), kneeR = agent.KneeFlexDeg(1);
        float hipL = agent.HipAngleDeg(0), hipR = agent.HipAngleDeg(1);
        float ankleL = agent.AnkleFlexDeg(0), ankleR = agent.AnkleFlexDeg(1);

        bool downL = agent.FootDown(0), downR = agent.FootDown(1);

        // ---- покадровые суммы ----
        _sumVert += agent.PelvisVerticalSpeed;
        _vertCount++;
        _sumSlip += agent.MeanSlip;
        _sumSpeed += agent.LastAvgSpeed;
        _sumGate += agent.LastMotionGate;
        _samples++;

        _sumKnee += 0.5f * (kneeL + kneeR);
        _sumHip += 0.5f * (agent.HipFlexDeg(0) + agent.HipFlexDeg(1));
        _sumAnkle += 0.5f * (ankleL + ankleR);
        if (kneeL > _maxKnee) _maxKnee = kneeL;
        if (kneeR > _maxKnee) _maxKnee = kneeR;
        if (ankleL > _maxAnkle) _maxAnkle = ankleL;
        if (ankleR > _maxAnkle) _maxAnkle = ankleR;

        // колено в переносе: стопа должна быть РЕАЛЬНО поднята
        if (liftL > agent.swingLift) { _sumSwingKnee += kneeL; _swingSamples++; }
        if (liftR > agent.swingLift) { _sumSwingKnee += kneeR; _swingSamples++; }

        if (liftL > _maxFootLift) _maxFootLift = liftL;
        if (liftR > _maxFootLift) _maxFootLift = liftR;

        _frameCount++;
        if (downL) _downFrames++;
        if (downR) _downFrames++;
        if (downL && downR) _doubleFrames++;
        else if (downL != downR) _singleFrames++;

        // ДОЛЯ ЛОДЫЖКИ в движении ноги (в опоре)
        if (_hasPrev)
        {
            float dA = Mathf.Abs(ankleL - _prevAnkleL) + Mathf.Abs(ankleR - _prevAnkleR);
            float dK = Mathf.Abs(kneeL - _prevKneeL) + Mathf.Abs(kneeR - _prevKneeR);
            float dH = Mathf.Abs(hipL - _prevHipL) + Mathf.Abs(hipR - _prevHipR);
            if (downL || downR)
            {
                _sumAnkleMove += dA;
                _sumLegMove += dA + dK + dH;
            }
        }
        _prevAnkleL = ankleL; _prevAnkleR = ankleR;
        _prevKneeL = kneeL; _prevKneeR = kneeR;
        _prevHipL = hipL; _prevHipR = hipR;
        _hasPrev = true;

        // ---- агрегаты агента (он обнуляет их на новом эпизоде) ----
        int steps = agent.Steps(0) + agent.Steps(1);
        if (steps > _maxSteps) _maxSteps = steps;

        // ---- ПОСТАНОВКА СТОПЫ ВПЕРЕДИ ТАЗА: по событиям приземления ----
        // Считаем сами, по фактическим позициям: начало опоры (down false→true)
        // = момент постановки. Проекция — в системе ТАЗА, как в награде.
        if (agent.FootDown(0) && !_prevDownL) SampleReach(0, "L");
        if (agent.FootDown(1) && !_prevDownR) SampleReach(1, "R");
        _prevDownL = agent.FootDown(0);
        _prevDownR = agent.FootDown(1);

        int ev = agent.PushOffEvents(0) + agent.PushOffEvents(1);
        if (ev > _maxPushEvents) _maxPushEvents = ev;

        float pd = agent.PushOffDeg(0) + agent.PushOffDeg(1);
        if (pd > _maxPushDeg) _maxPushDeg = pd;

        float pe = agent.MeanPushOffExtension;
        if (pe > _pushOffExt) _pushOffExt = pe;

        float er = agent.MeanExtensionRate;
        if (er > _extRate) _extRate = er;

        float hr = agent.MeanHipRange;
        if (hr > _hipRange) _hipRange = hr;
        float hl = Mathf.Max(agent.LastHipRange(0), agent.LastHipRange(1));
        if (hl > _hipRangeMax) _hipRangeMax = hl;

        float ar = agent.MeanAnkleRange;
        if (ar > _ankleRange) _ankleRange = ar;
        float al = Mathf.Max(agent.LastAnkleRange(0), agent.LastAnkleRange(1));
        if (al > _ankleRangeMax) _ankleRangeMax = al;

        if (agent.EpisodeIndex != _seen) { Record(); return; }
        if (_t >= episodeSeconds + 0.5f) Record();
    }

    /// <summary>
    /// Замер постановки стопы в момент приземления: на сколько стопа ушла
    /// ВПЕРЁД ТАЗА в системе таза и насколько вбок.
    /// </summary>
    void SampleReach(int leg, string tag)
    {
        Vector3 d = agent.FootPosition(leg) - agent.PelvisPosition;
        float fwd = Vector3.Dot(new Vector3(d.x, 0f, d.z), agent.PelvisForward);
        float lat = Mathf.Abs(Vector3.Dot(new Vector3(d.x, 0f, d.z), agent.PelvisRight));
        _reachSum += fwd;
        _reachN++;
        _reachAhead = _reachN > 0 ? _reachSum / _reachN : 0f;
        if (lat > _maxLateral) _maxLateral = lat;
    }

    void Record()
    {
        _running = false;
        if (_discardFirst) { _discardFirst = false; Begin(); return; }

        float meters = Mathf.Max(0f, _maxZ - _startZ);
        float meanSpeed = _samples > 0 ? _sumSpeed / _samples : 0f;
        float vert = _vertCount > 0 ? _sumVert / _vertCount : 0f;
        float slip = _samples > 0 ? _sumSlip / _samples : 0f;
        float knee = _samples > 0 ? _sumKnee / _samples : 0f;
        float hip = _samples > 0 ? _sumHip / _samples : 0f;
        float ankle = _samples > 0 ? _sumAnkle / _samples : 0f;
        float swingKnee = _swingSamples > 0 ? _sumSwingKnee / _swingSamples : 0f;
        float gate = _samples > 0 ? _sumGate / _samples : 0f;
        float doubleFrac = _frameCount > 0 ? (float)_doubleFrames / _frameCount : 0f;
        float singleFrac = _frameCount > 0 ? (float)_singleFrames / _frameCount : 0f;
        float downFrac = _frameCount > 0 ? (float)_downFrames / (2f * _frameCount) : 0f;
        float ankleShare = _sumLegMove > 1e-6f ? _sumAnkleMove / _sumLegMove : 0f;
        float cadence = _t > 0.01f ? _maxSteps / _t : 0f;
        float reward = agent.GetCumulativeReward();

        if (meters > _bestMeters) _bestMeters = meters;
        _sumMeters += meters;
        _sumSurvive += _t;
        _sumReward += reward;
        if (_t < episodeSeconds - 0.5f) _falls++;
        _physEpisodes++;

        string[] f = new string[Cols.Length];
        f[0] = _episode.ToString();
        f[1] = _t.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        f[2] = meters.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        f[3] = meanSpeed.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        f[4] = agent.TargetSpeed.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        f[5] = _maxSteps.ToString();
        f[6] = cadence.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        f[7] = swingKnee.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        f[8] = knee.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        f[9] = _pushOffExt.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        f[10] = _maxPushEvents.ToString();
        f[11] = _extRate.ToString("F0", System.Globalization.CultureInfo.InvariantCulture);
        f[12] = _hipRange.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        f[13] = _hipRangeMax.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        f[14] = _ankleRange.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        f[15] = ankleShare.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        float metersPerStep = _maxSteps > 0 ? meters / _maxSteps : 0f;
        f[16] = metersPerStep.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        f[17] = _maxFootLift.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        f[18] = doubleFrac.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        f[19] = slip.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        f[20] = vert.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        f[21] = reward.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        // постановка стопы впереди таза (проекция в системе таза) и
        // боковое разведение — то, за что теперь платят/штрафуют
        f[22] = _reachAhead.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        f[23] = _maxLateral.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        _rows.Add(f);

        Debug.Log($"[WMEASURE-ROW] ep {_episode}: {_t:F2}s meters {meters:F2} | " +
                  $"swingKnee {swingKnee:F1} | pushOff {_pushOffExt:F1}° x{_maxPushEvents} " +
                  $"rate {_extRate:F0}°/s | hipRange {_hipRange:F1} | " +
                  $"ankleRange {_ankleRange:F1} share {ankleShare:F2} | " +
                  $"lift {_maxFootLift:F3} double {doubleFrac:F2} steps {_maxSteps} " +
                  $"m/step {metersPerStep:F3} | reach {_reachAhead:F3} lateral {_maxLateral:F3}");

        _episode++;
        if (_episode >= episodes) { Finish(); return; }
        Begin();
    }

    void Finish()
    {
        float range = _globalMaxH - _globalMinH;
        float meanSwingKnee = 0f, meanKnee = 0f, meanHip = 0f, meanAnkle = 0f;
        float meanSlip = 0f, meanVert = 0f, meanMeters = 0f, meanPush = 0f;
        float meanHipRange = 0f, meanAnkleRange = 0f, meanAnkleShare = 0f;
        float meanDouble = 0f, meanLift = 0f, meanSteps = 0f, meanReward = 0f;
        float meanStride = 0f;
        float meanReach = 0f, meanLateral = 0f;

        // Средние по эпизодам (не по кадрам): иначе короткий эпизод с
        // падением весит столько же, сколько полный.
        int n = _rows.Count;
        float meanExtRate = 0f;
        if (n > 0)
        {
            float[] acc = new float[Cols.Length];
            foreach (var r in _rows)
                for (int i = 1; i < Cols.Length && i < r.Length; i++)
                {
                    float v;
                    if (float.TryParse(r[i], System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out v))
                        acc[i] += v;
                }
            for (int i = 1; i < Cols.Length; i++) acc[i] /= n;

            meanMeters = acc[2]; meanSwingKnee = acc[7]; meanKnee = acc[8];
            meanPush = acc[9]; meanExtRate = acc[11]; meanHipRange = acc[12];
            meanAnkleRange = acc[14]; meanAnkleShare = acc[15];
            meanStride = acc[16]; meanLift = acc[17];
            meanDouble = acc[18]; meanSlip = acc[19]; meanVert = acc[20];
            meanReward = acc[21]; meanSteps = acc[5];
            meanReach = acc[22]; meanLateral = acc[23];
        }
        meanHip = _samples > 0 ? _sumHip / _samples : 0f;
        meanAnkle = _samples > 0 ? _sumAnkle / _samples : 0f;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine(string.Join(",", Cols));
        foreach (var r in _rows) sb.AppendLine(string.Join(",", r));
        sb.AppendLine();
        sb.AppendLine("# SUMMARY");
        sb.AppendLine($"# episodes={_episode} best_meters={_bestMeters:F2} mean_meters={meanMeters:F2} " +
                      $"mean_survival={(_episode > 0 ? _sumSurvive / _episode : 0f):F2}s falls={_falls}");
        sb.AppendLine($"# STEP: steps/15s={meanSteps:F1} pushOff_ext={meanPush:F1} deg " +
                      $"(human 15-25; <5 = no knee extension) ext_rate={meanExtRate:F0} deg/s " +
                      $"(human 100-300; <50 = slow drift) hip_range={meanHipRange:F1} deg " +
                      $"(human 30-45; <15 = hip does not swing) ankle_range={meanAnkleRange:F1} deg " +
                      $"ankle_share={meanAnkleShare:F2} (healthy <0.40; >0.55 = ankle-driven) " +
                      $"stride={meanStride:F3} m/step (human 0.25-0.35; <0.10 = шарканье)");
        sb.AppendLine($"# PLACEMENT: reach_ahead={meanReach:F3} m per step " +
                      $"(порог награды 0.10, полная 0.25) lateral={meanLateral:F3} m " +
                      $"(порог штрафа 0.22; рост = шпагат)");
        sb.AppendLine($"# SWING: swing_knee_flex={meanSwingKnee:F1} deg (human 40-60), " +
                      $"all_frames_knee={meanKnee:F1}, foot_lift={meanLift:F3} m " +
                      $"(step >0.05; <0.02 = shuffle), double_support={meanDouble:F2} " +
                      $"(walk 0.10-0.25; roll ~1.00), hip_all={meanHip:F1}, ankle_all={meanAnkle:F1}");
        sb.AppendLine($"# PHYSICS: foot_slip={meanSlip:F3} m/s, pelvis_vert={meanVert:F4} m/s, " +
                      $"pelvis_range={range:F4} m, mean_reward={meanReward:F1}, ALIVE={(range > 0.005f)}");
        sb.AppendLine($"# WALKS={(_bestMeters >= 1.0f)} " +
                      $"STEPS={(meanSwingKnee >= 25f && meanLift >= 0.03f)} " +
                      $"PUSH_OFF={(meanPush >= 10f)} HIP_SWING={(meanHipRange >= 18f)} " +
                      $"ANKLE_NOT_ENGINE={(meanAnkleShare < 0.50f)}");

        Debug.Log($"[WMEASURE] RESULT meters best {_bestMeters:F2} mean {meanMeters:F2} | " +
                  $"falls {_falls}/{_episode} | swingKnee {meanSwingKnee:F1} | " +
                  $"pushOff {meanPush:F1}° @{meanExtRate:F0}°/s | hipRange {meanHipRange:F1} | " +
                  $"ankleRange {meanAnkleRange:F1} share {meanAnkleShare:F2} | " +
                  $"stride {meanStride:F3} | lift {meanLift:F3} | double {meanDouble:F2} | " +
                  $"slip {meanSlip:F3} | reach {meanReach:F3} lateral {meanLateral:F3}");

        if (writeReport)
        {
            try
            {
                string root = System.IO.Path.GetFullPath(
                    System.IO.Path.Combine(Application.dataPath, ".."));
                System.IO.File.WriteAllText(
                    System.IO.Path.Combine(root, "walker_report.csv"), sb.ToString());
                Debug.Log("[WMEASURE] report: walker_report.csv");
            }
            catch (System.Exception ex) { Debug.LogWarning($"[WMEASURE] {ex.Message}"); }
        }
        Application.Quit(0);
    }
}
