using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ИЗМЕРИТЕЛЬ «ЧИСТАЯ СТОЙКА ПОД УДАРАМИ».
///
/// Доказывает три вещи по физике, а не по награде:
///   1. Стойка есть: таз держится (средняя высота, минимум), наклон мал.
///   2. ВИБРАЦИИ СТОП НЕТ: считается суммарный путь стоп по горизонтали и
///      число переключений «на полу / в воздухе». У стоящей куклы путь
///      стоп ~0, переключений 0. «Семенит» — это переключения и путь.
///   3. Удары реальные: сколько попаданий, с какими массами, сколько
///      эпизодов закончилось падением.
/// </summary>
[DefaultExecutionOrder(3000)]
public class RoxyStanceMeasure : MonoBehaviour
{
    public RoxyStanceAgent agent;
    public BallShooter shooter;

    public int episodes = 12;
    public float episodeSeconds = 15f;
    public bool writeReport = true;

    int _episode, _seen;
    float _t, _sumH, _sumTilt, _minH, _maxTilt;
    int _samples, _falls, _hits;

    // шумность стоп
    float _footPath, _maxLift;
    int _flips;

    // ---- ДЕТЕКТОР «СУДОРОГИ»: отрывы стопы ----
    // Заказчик: «шаг — это 1 короткий отрыв с переносом; если топчется на месте —
    // это судорога». Считаем: число отрывов (начало подъёма стопы), отрывов в
    // секунду, средний ПЕРЕНОС стопы за отрыв и признак «топтание».
    int _lifts;                 // сколько раз стопа отрывалась
    float _liftDispSum;         // сумма переносов за отрыв
    Vector3 _liftStartL, _liftStartR;
    bool _prevUpL, _prevUpR;
    public int Lifts => _lifts;
    // ФАЗА 2: метрика раскачки — RMS горизонтальной скорости ЦМ и макс. наклон.
    float _comSpeedSqSum; int _comSpeedN;
    public float RmsComSpeed => _comSpeedN > 0 ? Mathf.Sqrt(_comSpeedSqSum / _comSpeedN) : 0f;

    // ФАЗА 2 (ТЗ): доля времени, когда ЦМ над опорным многоугольником.
    // Опорный многоугольник ~ 0.37 x 0.155 м; берём допуск 0.12 (вперёд/назад)
    // и 0.10 (вбок) от центра опоры.
    float _comInSupport; int _comSupportN;
    // ---- РАЗБОР ЦМ-В-ПОЛИГОНЕ (запрос заказчика) ----
    // Считаем ДВА способа по ФАКТИЧЕСКОМУ полигону контактов (как в награде):
    //   (1) за первые 2.0 с эпизода, (2) за всё время эпизода.
    // Плюс площадь полигона по кадрам и переключения контактов в секунду —
    // чтобы увидеть, не схлопывается ли полигон от дребезга.
    int _comPolyIn2s, _comPolyN2s;      // первые 2 с
    int _comPolyInAll, _comPolyNAll;    // весь эпизод
    float _polyAreaSum, _polyAreaMin = 99f; int _polyFrames, _polyEmpty;
    readonly List<Vector3> _mPts = new List<Vector3>(8);
    readonly List<Vector3> _mHull = new List<Vector3>(8);
    public float ComPolyPct2s => _comPolyN2s > 0 ? (float)_comPolyIn2s / _comPolyN2s : 0f;
    public float ComPolyPctAll => _comPolyNAll > 0 ? (float)_comPolyInAll / _comPolyNAll : 0f;
    public float PolyAreaMean => _polyFrames > 0 ? _polyAreaSum / _polyFrames : 0f;
    public float PolyAreaMin => _polyFrames > 0 ? _polyAreaMin : 0f;
    public float PolyEmptyPct => _polyFrames > 0 ? (float)_polyEmpty / _polyFrames : 0f;
    public float ContactFlipsPerSec => _t > 0.01f ? _flips / _t : 0f;
    // ---- КОНТРОЛЬ КИВКОВ: RMS локального pitch (X) шеи и головы, пока СТОИТ (наклон<10°) ----
    float _neckPitchSq, _headPitchSq; int _pitchN;
    public float NeckPitchRmsDeg => _pitchN > 0 ? Mathf.Sqrt(_neckPitchSq / _pitchN) : 0f;
    public float HeadPitchRmsDeg => _pitchN > 0 ? Mathf.Sqrt(_headPitchSq / _pitchN) : 0f;
    // ---- ОФФЛАЙН-РАЗЛИЧИЕ ПОЗ: средние локальные углы 13 суставов в стойке ----
    // Храним среднее отклонение (рад) от эталона по каждой оси: факт = эталон + Δ.
    float[,] _locDelta = new float[13, 3]; int _locN;
    // RAN 22: средняя ошибка от КЛИПА по кадрам (все 13 суставов, |ΔX|, рад) — только для IDLE-эпизодов
    float _clipErrSum; int _clipErrN;
    public float ClipErrRad => _clipErrN > 0 ? _clipErrSum / _clipErrN : 0f;
    // разложение clipErr по суставам (для диагноза «где именно не трекает»)
    float[] _clipJointSum = new float[13];
    float[] _clipJointFactMean = new float[13];
    float[] _clipJointRefMean = new float[13];
    public float ClipJointErrDeg(int i) { return _clipErrN > 0 ? _clipJointSum[i] / _clipErrN * Mathf.Rad2Deg : 0f; }
    public float ClipJointFactDeg(int i) { return _clipErrN > 0 ? _clipJointFactMean[i] / _clipErrN * Mathf.Rad2Deg : 0f; }
    public float ClipJointRefDeg(int i) { return _clipErrN > 0 ? _clipJointRefMean[i] / _clipErrN * Mathf.Rad2Deg : 0f; }
    // средний ФАКТИЧЕСКИЙ локальный X по суставам за прогон (для сравнения команд: |поза(cmd1) − поза(cmd2)|)
    float[] _factXSum = new float[13]; int _factXN;
    public float FactMeanXDeg(int i) { return _factXN > 0 ? _factXSum[i] / _factXN * Mathf.Rad2Deg : 0f; }
    public int FactXN { get { return _factXN; } }
    // ---- СТАТИСТИКА ДЕЙСТВИЙ (запрос заказчика): по каждому из 20 действий ----
    // mean|a|, доля шагов |a|<0.05 (мёртвая зона), доля шагов |a|>0.95 (насыщение).
    const int NA = 20;
    float[] _aAbsSum = new float[NA];
    int[] _aN = new int[NA];
    int[] _aDead = new int[NA];
    int[] _aSaturated = new int[NA];
    public void ActionStat(int i, out float meanAbs, out float deadPct, out float satPct)
    {
        int n = (i >= 0 && i < NA) ? _aN[i] : 0;
        meanAbs = n > 0 ? _aAbsSum[i] / n : 0f;
        deadPct = n > 0 ? (float)_aDead[i] / n : 0f;
        satPct = n > 0 ? (float)_aSaturated[i] / n : 0f;
    }
    // АУДИТ ШЕИ/ГОЛОВЫ: средняя угловая скорость шеи и головы (рад/с) — «болтание».
    float _neckW; float _headW; int _headN;
    // МОТАНИЕ: амплитуда (макс-мин) наклона торса и головы + число реверсов/с
    float _tiltMin = 999f, _tiltMax = -999f, _headPitchMin = 999f, _headPitchMax = -999f;
    int _headRev; float _prevHeadPitch; bool _hasHeadPrev;
    public float TorsoAmpDeg => (_tiltMax > -900f && _tiltMin < 900f) ? (_tiltMax - _tiltMin) : 0f;
    public float HeadAmpDeg => (_headPitchMax > -900f && _headPitchMin < 900f) ? (_headPitchMax - _headPitchMin) : 0f;
    public float HeadRevPerSec => _t > 0.01f ? _headRev / _t : 0f;
    // «СТОЛБ» от пяток до макушки: углы от вертикали по сегментам и их амплитуды (макс-мин).
    static readonly string[] _colBones = { "Hips", "Spine", "Chest", "Neck", "Head" };
    float[] _colMin = new float[5], _colMax = new float[5];
    float _colChainMax;
    public float ColHipsAmp => _colMax[0] - _colMin[0];
    public float ColChestAmp => _colMax[2] - _colMin[2];
    public float ColHeadAmp => _colMax[4] - _colMin[4];
    public float ColMaxAbs => _colChainMax;
    // ЗАМЕР (по просьбе заказчика): расстояние между ЛОДЫЖКАМИ (Foot кости) и между
    // стопами (SoleCenter) — «насколько раздвинуты ноги».
    float _ankleSepSum; float _soleSepSum; int _sepN;
    public float AnkleSepMean => _sepN > 0 ? _ankleSepSum / _sepN : 0f;
    public float SoleSepMean => _sepN > 0 ? _soleSepSum / _sepN : 0f;
    // ТРЕКИНГ ПОЗЫ (RAN19c): средняя |q - q_ref| за эпизод по суставам корпуса, рад.
    float _headErr, _neckErr, _spineErr; int _errN; int _refIdx;
    public float HeadErrRad => _errN > 0 ? _headErr / _errN : 0f;
    public float NeckErrRad => _errN > 0 ? _neckErr / _errN : 0f;
    public float SpineErrRad => _errN > 0 ? _spineErr / _errN : 0f;
    public int RefIdx => _refIdx;
    public float NeckWSpeed => _headN > 0 ? _neckW / _headN : 0f;
    public float HeadWSpeed => _headN > 0 ? _headW / _headN : 0f;
    public float ComInSupportPct => _comSupportN > 0 ? _comInSupport / _comSupportN : 0f;
    public float LiftsPerSec => _t > 0.01f ? _lifts / _t : 0f;
    public float MeanLiftDisp => _lifts > 0 ? _liftDispSum / _lifts : 0f;
    public bool Spasm => LiftsPerSec > 2f || (LiftsPerSec > 0.7f && MeanLiftDisp < 0.05f);

    // ТРЯСКА: реверсы углов суставов и скорость изменения углов.
    // «Стоит и дрожит» — это тысячи реверсов в секунду; «стоит ровно» — единицы.
    float[] _prevJoint = new float[6];
    float[] _prevDelta = new float[6];
    int _reversals;
    float _jointTravel, _swayX, _maxAnkle, _sumAnkleDev, _minSep = 99f;
    bool _haveJoint;
    bool _prevL, _prevR;
    Vector3 _prevLPos, _prevRPos;
    readonly List<float> _masses = new List<float>();
    readonly List<string> _rows = new List<string>();
    bool _running, _firstBegin = true;
    float _prevPelvisX;

    // ---- ЗАМЕР ПО КАЖДОМУ ПОПАДАНИЮ (требование ТЗ этапа 2) ----
    // Шаг: стопа поднялась >= stepLift И сдвинулась >= stepShift.
    // Возврат: после шага обе стопы на полу, таз >= 95% стойки, наклон <= 8
    //          и так держится >= 0.25 с.
    class Hit
    {
        public float t0;
        public Vector3[] at = new Vector3[2];
        public float mass;
        public bool stepped, recovered;
        public float peakLift, peakShift, peakAnkle;
    }
    readonly List<Hit> _hitWin = new List<Hit>();
    Hit _cur;
    float _recoverT;

    [Header("Критерии замера (ТЗ этапа 2)")]
    public float stepLift = 0.05f;
    public float stepShift = 0.05f;
    public float recoverTilt = 8f;
    public float recoverHeightFrac = 0.95f;
    public float recoverHold = 0.25f;
    int _hitCount, _stepCount, _recoverCount;

    // ---- ЦИКЛ ШАГА БЕЗ ШАРОВ (для «репетиции»): сколько раз нога поднялась
    // выше 5 см, сколько раз вернулась на пол и сколько стоят на двух ногах.
    int _liftsOver5, _returns, _liftCount; public int LiftsOver5 => _liftsOver5;
    float _lastLiftTime = -99f; bool _wasUp;

    [Header("Цикл шага (без шаров)")]
    public float liftThreshold = 0.05f;

    void Awake()
    {
        if (agent == null) agent = FindObjectOfType<RoxyStanceAgent>();
        if (shooter == null) shooter = FindObjectOfType<BallShooter>();
    }

    void Start()
    {
        if (agent == null) { Debug.LogError("[STMEASURE] нет агента"); enabled = false; return; }
        agent.episodeSeconds = episodeSeconds;
        // ДЕТЕРМИНИРОВАННЫЙ ИНФЕРЕНС: -det 1 (mean действия, без сэмплирования).
        // По умолчанию — как в старом протоколе (сэмплирование), чтобы 10M-детерм.
        // можно было сравнить с текущей точкой 10M.
        {
            var bpM = agent.GetComponent<Unity.MLAgents.Policies.BehaviorParameters>();
            bool det = false;
            var ar = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < ar.Length - 1; i++) if (ar[i] == "-det" && ar[i + 1] == "1") det = true;
            if (bpM != null) bpM.DeterministicInference = det;
            Debug.Log("[STMEASURE] deterministic inference: " + (det ? "ON (mean)" : "OFF (сэмплирование)"));
        }
        // CLI: -balls 0 (замер вибрации без ударов) и -ankle 0.4|1.0
        bool balls = true;
        float ankle = -1f;
        var argv = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < argv.Length - 1; i++)
        {
            if (argv[i] == "-balls")
                balls = argv[i + 1] != "0";
            if (argv[i] == "-ankle")
                float.TryParse(argv[i + 1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out ankle);
            if (argv[i] == "-ref")
            {
                int ri;
                if (int.TryParse(argv[i + 1], out ri)) { agent.ForceRef(ri); Debug.Log("[STMEASURE] REF зафиксирован: " + (ri == 0 ? "REF_A" : (ri == 1 ? "REF_B" : "случайно"))); }
            }
        }
        if (ankle > 0f && agent.muscles != null) agent.muscles.ankleForceScale = ankle;

        // ВАЖНО: агент сам включает шары на новом эпизоде (этап 2). Чтобы
        // флаг -balls 0 действительно выключал удары, гасим его в агенте.
        if (!balls) agent.ballsEnabled = false;

        // -impact 1.0 — замер на ПОЛНОЙ силе удара по ТЗ (14-30 кг),
        // иначе курикулум даёт 40% и замер получается «тепличным».
        float impactFix = 0f;
        for (int i = 0; i < argv.Length - 1; i++)
        {
            if (argv[i] != "-impact") continue;
            float imp;
            if (float.TryParse(argv[i + 1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out imp) && shooter != null)
            {
                impactFix = Mathf.Clamp(imp, 0.05f, 1f);
                Debug.Log($"[STMEASURE] сила удара зафиксирована на {impactFix:P0}");
                agent.impactScaleOverride = impactFix;
            }
        }

        if (shooter != null)
        {
            shooter.autoFire = balls;
            shooter.OnHit += OnHit;
            shooter.OnHit += OnHitWindow;
        }
        Debug.Log($"[STMEASURE] режим: шары={(balls ? "ВКЛ" : "ВЫКЛ")}, " +
                  $"лодыжка {(agent.muscles != null ? agent.muscles.ankleForceScale : 0f):P0}");
        Begin();
    }

    void OnHit()
    {
        _hits++;
        if (shooter != null) _masses.Add(shooter.LastMass);
    }

    void OnHitWindow()
    {
        if (!_running) return;
        var w = new Hit
        {
            t0 = _t,
            mass = shooter != null ? shooter.LastMass : 0f,
        };
        for (int i = 0; i < 2; i++) w.at[i] = agent.FootPos(i);
        _hitWin.Add(w);
        _cur = w;
        _recoverT = 0f;
    }

    void Begin()
    {
        _t = 0f; _sumH = 0f; _sumTilt = 0f; _samples = 0;
        _minH = 99f; _maxTilt = 0f; _hits = 0;
        _footPath = 0f; _maxLift = 0f; _flips = 0;
        _lifts = 0; _liftDispSum = 0f; _prevUpL = false; _prevUpR = false;
        _comSpeedSqSum = 0f; _comSpeedN = 0;
        _comInSupport = 0f; _comSupportN = 0;
        _comPolyIn2s = 0; _comPolyN2s = 0; _comPolyInAll = 0; _comPolyNAll = 0;
        _polyAreaSum = 0f; _polyAreaMin = 99f; _polyFrames = 0; _polyEmpty = 0;
        _neckPitchSq = 0f; _headPitchSq = 0f; _pitchN = 0;
        _locN = 0; _clipErrSum = 0f; _clipErrN = 0;
        for (int ci2 = 0; ci2 < 13; ci2++) { _clipJointSum[ci2] = 0f; _clipJointFactMean[ci2] = 0f; _clipJointRefMean[ci2] = 0f; }
        _factXN = 0;
        for (int ci3 = 0; ci3 < 13; ci3++) _factXSum[ci3] = 0f;
        for (int li = 0; li < 13; li++) for (int ax = 0; ax < 3; ax++) _locDelta[li, ax] = 0f;
        for (int ai = 0; ai < NA; ai++) { _aAbsSum[ai] = 0f; _aN[ai] = 0; _aDead[ai] = 0; _aSaturated[ai] = 0; }
        _neckW = 0f; _headW = 0f; _headN = 0;
        _tiltMin = 999f; _tiltMax = -999f; _headPitchMin = 999f; _headPitchMax = -999f;
        _headRev = 0; _hasHeadPrev = false;
        for (int ci = 0; ci < 5; ci++) { _colMin[ci] = 999f; _colMax[ci] = -999f; }
        _colChainMax = 0f;
        _ankleSepSum = 0f; _soleSepSum = 0f; _sepN = 0;
        _headErr = 0f; _neckErr = 0f; _spineErr = 0f; _errN = 0;
        _liftStartL = agent.SoleCenter(0); _liftStartR = agent.SoleCenter(1);
        _reversals = 0; _jointTravel = 0f; _swayX = 0f; _haveJoint = false;
        _maxAnkle = 0f; _sumAnkleDev = 0f; _minSep = 99f;
        _wasUp = false;
        _hitWin.Clear(); _cur = null; _recoverT = 0f;
        _prevL = agent.FootDown(0); _prevR = agent.FootDown(1);
        _prevLPos = agent.SoleCenter(0); _prevRPos = agent.SoleCenter(1);

        if (_firstBegin) _firstBegin = false;
        else agent.EndEpisode();
        _seen = agent.EpisodeIndex;
        _running = true;
    }

    void Update()
    {
        if (!_running) return;
        float dt = Time.deltaTime;
        _t += dt;

        float h = agent.PelvisHeight, tilt = agent.TiltDeg;
        _sumH += h; _sumTilt += tilt; _samples++;
        if (h < _minH) _minH = h;
        if (tilt > _maxTilt) _maxTilt = tilt;

        bool l = agent.FootContact(0), r = agent.FootContact(1);
        if (l != _prevL) _flips++;
        if (r != _prevR) _flips++;
        // статистика действий политики (что реально выдаёт сеть)
        {
            var la = agent.LastActions;
            for (int ai = 0; ai < NA && la != null && ai < la.Length; ai++)
            {
                float av = Mathf.Abs(la[ai]);
                _aAbsSum[ai] += av; _aN[ai]++;
                if (av < 0.05f) _aDead[ai]++;
                if (av > 0.95f) _aSaturated[ai]++;
            }
        }

        // отрыв = переход «была на полу -> в воздухе»
        bool upL = !l, upR = !r;
        if (upL && !_prevUpL) { _lifts++; _liftStartL = agent.SoleCenter(0); }
        if (upR && !_prevUpR) { _lifts++; _liftStartR = agent.SoleCenter(1); }
        if (!upL && _prevUpL) { Vector3 d = agent.SoleCenter(0) - _liftStartL; d.y = 0f; _liftDispSum += d.magnitude; }
        if (!upR && _prevUpR) { Vector3 d = agent.SoleCenter(1) - _liftStartR; d.y = 0f; _liftDispSum += d.magnitude; }
        _prevUpL = upL; _prevUpR = upR;
        if (agent.balance != null)
        {
            Vector3 cv = agent.balance.comVelocity; cv.y = 0f;
            _comSpeedSqSum += cv.x * cv.x + cv.z * cv.z; _comSpeedN++;
            // ЦМ и центр опоры считаем САМИ (в замере balance.Step не вызывается,
            // поэтому balance.com/supportCenter == 0 — отсюда были нули).
            Vector3 comM = Vector3.zero; float massM = 0f;
            if (agent.rig != null && agent.rig.bodies != null)
            {
                for (int bi = 0; bi < agent.rig.bodies.Length; bi++)
                {
                    var rbB = agent.rig.bodies[bi];
                    if (rbB == null) continue;
                    comM += (rbB.position + rbB.rotation * rbB.centerOfMass) * rbB.mass;
                    massM += rbB.mass;
                }
            }
            {
                var neckT = FindBone(agent, "Neck"); var headT = FindBone(agent, "Head");
                var nrb = neckT != null ? neckT.GetComponent<Rigidbody>() : null;
                var hrb = headT != null ? headT.GetComponent<Rigidbody>() : null;
                // расстояние между лодыжками и между подошвами
                if (agent != null)
                {
                    Vector3 fa = agent.FootPos(0), fb = agent.FootPos(1);
                    Vector3 sa = agent.SoleCenter(0), sb = agent.SoleCenter(1);
                    _ankleSepSum += Mathf.Abs(fa.x - fb.x);
                    _soleSepSum += new Vector3(sa.x - sb.x, 0f, sa.z - sb.z).magnitude;
                    _sepN++;
                }
                // ошибка трекинга позы (только корпус/шея/голова)
                if (agent != null)
                {
                    _headErr += Mathf.Abs(agent.RefPoseError("Head"));
                    _neckErr += Mathf.Abs(agent.RefPoseError("Neck"));
                    _spineErr += Mathf.Abs(agent.RefPoseError("Chest"));
                    _errN++;
                    _refIdx = agent.RefIndex;
                    // контроль кивков: RMS локального pitch шеи и головы, пока СТОИТ
                    if (agent.TiltDeg < 10f)
                    {
                        var nT = FindBone(agent, "Neck"); var hT = FindBone(agent, "Head");
                        if (nT != null && hT != null)
                        {
                            float nx = nT.localRotation.eulerAngles.x; if (nx > 180f) nx -= 360f;
                            float hx = hT.localRotation.eulerAngles.x; if (hx > 180f) hx -= 360f;
                            _neckPitchSq += nx * nx; _headPitchSq += hx * hx; _pitchN++;
                        }
                        // средние локальные углы 13 суставов в стойке (факт − эталон), рад
                        var refTab = agent.RefLocal;
                        for (int li = 0; li < 13; li++)
                        {
                            var lt = FindBone(agent, RoxyStanceAgent.RefJoints[li]);
                            if (lt == null) continue;
                            Vector3 le = lt.localRotation.eulerAngles;
                            for (int ax = 0; ax < 3; ax++)
                            {
                                float v = ax == 0 ? le.x : (ax == 1 ? le.y : le.z);
                                if (v > 180f) v -= 360f;
                                _locDelta[li, ax] += v * Mathf.Deg2Rad - refTab[li][ax];
                            }
                        }
                        _locN++;
                        // средний локальный X по 13 суставам (для сравнения команд)
                        {
                            for (int li2 = 0; li2 < 13; li2++)
                            {
                                var lt2 = FindBone(agent, RoxyStanceAgent.RefJoints[li2]);
                                if (lt2 == null) continue;
                                float vx2 = lt2.localRotation.eulerAngles.x; if (vx2 > 180f) vx2 -= 360f;
                                _factXSum[li2] += vx2 * Mathf.Deg2Rad;
                            }
                            _factXN++;
                        }
                        // RAN 22: средняя ошибка от КЛИПА по кадрам (13 суставов, |ΔX|),
                        // для IDLE-эпизодов (RefIndex 1/2). Сравниваем ФАКТ с целью кадра.
                        if (agent.RefIndex != 0)
                        {
                            var tgC = agent.RefLocal;
                            float ce = 0f;
                            for (int li = 0; li < 13; li++)
                            {
                                var ltC = FindBone(agent, RoxyStanceAgent.RefJoints[li]);
                                if (ltC == null) continue;
                                float vx = ltC.localRotation.eulerAngles.x;
                                if (vx > 180f) vx -= 360f;
                                float fRad = vx * Mathf.Deg2Rad, rRad = tgC[li][0];
                                ce += Mathf.Abs(fRad - rRad);
                                _clipJointSum[li] += Mathf.Abs(fRad - rRad);
                                _clipJointFactMean[li] += fRad;
                                _clipJointRefMean[li] += rRad;
                            }
                            _clipErrSum += ce / 13f; _clipErrN++;
                        }
                    }
                }
                // наклон торса (Chest-Hips) и наклон головы (Head up)
                float tiltT = Vector3.Angle(agent.TorsoUp, Vector3.up);
                if (tiltT < _tiltMin) _tiltMin = tiltT;
                if (tiltT > _tiltMax) _tiltMax = tiltT;
                // СТОЛБ: считаем ТОЛЬКО пока стоит (наклон торса < 10°),
                // иначе в амплитуду попадает само падение, а не мотание.
                if (agent.TiltDeg < 10f)
                for (int ci = 0; ci < 5; ci++)
                {
                    var ct = FindBone(agent, _colBones[ci]);
                    if (ct == null) continue;
                    // кость может смотреть вниз (тогда угол 180°) — берём отклонение
                    // от ближайшего вертикального направления
                    float ca = Vector3.Angle(ct.up, Vector3.up);
                    if (ca > 90f) ca = 180f - ca;
                    if (ca < _colMin[ci]) _colMin[ci] = ca;
                    if (ca > _colMax[ci]) _colMax[ci] = ca;
                    if (ca > _colChainMax) _colChainMax = ca;
                }
                if (hrb != null)
                {
                    float hp = Vector3.Angle(hrb.transform.up, Vector3.up);
                    if (hp < _headPitchMin) _headPitchMin = hp;
                    if (hp > _headPitchMax) _headPitchMax = hp;
                    if (_hasHeadPrev && ((hp - _prevHeadPitch) > 0.15f || (hp - _prevHeadPitch) < -0.15f))
                    { _headRev++; _hasHeadPrev = false; }
                    else if (Mathf.Abs(hp - _prevHeadPitch) <= 0.15f) _hasHeadPrev = true;
                    _prevHeadPitch = hp;
                }
                if (nrb != null) _neckW += nrb.angularVelocity.magnitude;
                if (hrb != null) _headW += hrb.angularVelocity.magnitude;
                _headN++;
            }
            if (massM > 0.01f)
            {
                comM /= massM;
                Vector3 s0 = agent.SoleCenter(0), s1 = agent.SoleCenter(1);
                Vector3 support = (s0 + s1) * 0.5f;
                Vector3 dc = comM - support;
                if (Mathf.Abs(dc.x) <= 0.10f && Mathf.Abs(dc.z) <= 0.12f) _comInSupport += 1f;
                _comSupportN++;

                // ---- ЧЕСТНЫЙ ПОЛИГОН ИЗ ФАКТИЧЕСКИХ КОНТАКТОВ (как в награде) ----
                _mPts.Clear(); _mHull.Clear();
                RoxySupport.CollectContacts(agent, 0.06f, _mPts);
                RoxySupport.ConvexHull(_mPts, _mHull);
                float area = PolygonArea(_mHull);
                _polyFrames++;
                if (_mHull.Count < 3) _polyEmpty++;
                _polyAreaSum += area;
                if (area < _polyAreaMin) _polyAreaMin = area;
                bool inside = _mHull.Count >= 3 && RoxySupport.DistanceToPolygon(comM, _mHull) <= 0f;
                if (inside) _comPolyInAll++;
                _comPolyNAll++;
                if (_t <= 2.0f)
                {
                    if (inside) _comPolyIn2s++;
                    _comPolyN2s++;
                }
            }
        }

        Vector3 pl = agent.SoleCenter(0), pr = agent.SoleCenter(1);
        Vector3 dl = pl - _prevLPos; dl.y = 0f;
        Vector3 dr = pr - _prevRPos; dr.y = 0f;
        _footPath += dl.magnitude + dr.magnitude;
        _prevLPos = pl; _prevRPos = pr;

        float ank = Mathf.Max(Mathf.Abs(agent.AnkleDevDeg(0)), Mathf.Abs(agent.AnkleDevDeg(1)));
        if (ank > _maxAnkle) _maxAnkle = ank;
        _sumAnkleDev += ank;
        // РАССТОЯНИЕ МЕЖДУ ПОДОШВАМИ: если она сводит стопы, оно падает.
        // В стойке (сеть выключена) это ~0.17 м; сведение = «стопы входят
        // друг в друга», что заказчик и увидел.
        Vector3 sl = agent.SoleCenter(0), sr = agent.SoleCenter(1);
        sl.y = 0f; sr.y = 0f;
        float sep = Vector3.Distance(sl, sr);
        if (sep < _minSep) _minSep = sep;
        float lift = Mathf.Max(agent.FootLift(0), agent.FootLift(1));
        if (lift > _maxLift) _maxLift = lift;

        // цикл шага: подъём выше порога -> возврат на пол
        bool up = lift > liftThreshold;
        if (up && !_wasUp)
        {
            _liftsOver5++;
            _lastLiftTime = _t;
        }
        if (!up && _wasUp && _t - _lastLiftTime < 3f) _returns++;
        _wasUp = up;

        // ---- ТРЯСКА: считаем реверсы направления углов суставов ----
        float[] j = new float[6];
        j[0] = agent.HipAngleDeg(0);
        j[1] = agent.KneeFlexDeg(0);
        j[2] = agent.FootLift(0) * 100f;
        j[3] = agent.HipAngleDeg(1);
        j[4] = agent.KneeFlexDeg(1);
        j[5] = agent.FootLift(1) * 100f;
        if (_haveJoint)
        {
            for (int i = 0; i < 6; i++)
            {
                float d = j[i] - _prevJoint[i];
                _jointTravel += Mathf.Abs(d);
                if (Mathf.Abs(d) > 0.02f && Mathf.Abs(_prevDelta[i]) > 0.02f)
                    if (Mathf.Sign(d) != Mathf.Sign(_prevDelta[i])) _reversals++;
                _prevDelta[i] = d;
            }
        }
        for (int i = 0; i < 6; i++) _prevJoint[i] = j[i];
        _haveJoint = true;
        _swayX += Mathf.Abs(agent.PelvisPos.x - _prevPelvisX); _prevPelvisX = agent.PelvisPos.x;

        _prevL = l; _prevR = r;

        // ---- разбор окна после попадания ----
        if (_cur != null)
        {
            float since = _t - _cur.t0;
            for (int i = 0; i < 2; i++)
            {
                if (agent.FootDown(i)) continue;
                // высота относительно СВОЕЙ стойки, а не магическое 0.09:
                // при усилении приводов высота стопы изменилась, и жёсткий
                // порог занижал подъём (замер: 3.5 см вместо реальных 7 см).
                float hLift = agent.FootLift(i);
                Vector3 hd = agent.FootPos(i) - _cur.at[i]; hd.y = 0f;
                if (hLift > _cur.peakLift) _cur.peakLift = hLift;
                if (hd.magnitude > _cur.peakShift) _cur.peakShift = hd.magnitude;
                if (!_cur.stepped && hLift >= stepLift && hd.magnitude >= stepShift)
                    _cur.stepped = true;
            }
            float hAnk = Mathf.Max(Mathf.Abs(agent.AnkleDevDeg(0)), Mathf.Abs(agent.AnkleDevDeg(1)));
            if (hAnk > _cur.peakAnkle) _cur.peakAnkle = hAnk;

            if (_cur.stepped && !_cur.recovered)
            {
                bool ok = agent.FootDown(0) && agent.FootDown(1)
                          && agent.PelvisHeight >= agent.StandHeight * recoverHeightFrac
                          && agent.TiltDeg <= recoverTilt;
                if (ok) _recoverT += dt; else _recoverT = 0f;
                if (_recoverT >= recoverHold) _cur.recovered = true;
            }
            if (since > 3f) _cur = null;
        }

        if (agent.EpisodeIndex != _seen) { Record(); return; }
        if (_t >= episodeSeconds + 0.5f) Record();
    }

    void Record()
    {
        _running = false;
        float meanH = _samples > 0 ? _sumH / _samples : 0f;
        float meanTilt = _samples > 0 ? _sumTilt / _samples : 0f;
        bool fell = _t < episodeSeconds - 0.5f;
        if (fell) _falls++;

        int hN = _hitWin.Count, sN = 0, rN = 0;
        float pL = 0f, pS = 0f, pA = 0f;
        foreach (var w in _hitWin)
        {
            if (w.stepped) sN++;
            if (w.recovered) rN++;
            pL = Mathf.Max(pL, w.peakLift); pS = Mathf.Max(pS, w.peakShift);
            pA = Mathf.Max(pA, w.peakAnkle);
        }
        _hitCount += hN; _stepCount += sN; _recoverCount += rN;

        _rows.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0},{1:F2},{2},{3},{4:F3},{5:F3},{6:F1},{7:F1},{8:F3},{9:F3},{10},{11:F2},{12:F1},{13:F2},{14:F3},{15:F1},{16:F1},{17:F3},{18:F3},{19},{20},{21},{22:F3},{23:F3},{24:F1},{25},{26:F2},{27:F3},{28},{29:F3},{30:F3},{31:F3},{32:F3},{33:F1},{34:F1},{35:F2},{36:F1},{37:F1},{38:F1},{39:F1},{40:F3},{41:F3},{42:F3},{43:F3},{44:F3},{45},{46:F3},{47:F3},{48:F4},{49:F4},{50:F3},{51:F2},{52:F2},{53:F2},{54:F3}",
            _episode, _t, fell ? 0 : 1, _hits, meanH, _minH, meanTilt, _maxTilt,
            _footPath, _maxLift, _flips,
            _t > 0.01f ? _footPath / _t : 0f,
            _t > 0.01f ? _reversals / _t : 0f,
            _t > 0.01f ? _jointTravel / _t : 0f,
            _t > 0.01f ? _swayX / _t : 0f, _maxAnkle, _sumAnkleDev / Mathf.Max(1, _samples), _minSep, agent.LastActionErg,
            hN, sN, rN, pL, pS, pA,
            _lifts, LiftsPerSec, MeanLiftDisp, Spasm ? 1 : 0, RmsComSpeed, ComInSupportPct, NeckWSpeed, HeadWSpeed, TorsoAmpDeg, HeadAmpDeg, HeadRevPerSec, ColHipsAmp, ColChestAmp, ColHeadAmp, ColMaxAbs, HeadErrRad, NeckErrRad, SpineErrRad, AnkleSepMean, SoleSepMean, RefIdx,
            ComPolyPct2s, ComPolyPctAll, PolyAreaMean, PolyAreaMin, PolyEmptyPct, ContactFlipsPerSec, NeckPitchRmsDeg, HeadPitchRmsDeg, ClipErrRad));

        float fps = _t > 0.01f ? _footPath / _t : 0f;
        float rps = _t > 0.01f ? _reversals / _t : 0f;
        float jps = _t > 0.01f ? _jointTravel / _t : 0f;
        Debug.Log($"[STMEASURE-ROW] эп {_episode}: {_t:F2} с, ударов {_hits}, " +
                  $"таз {meanH:F3} (мин {_minH:F3}), наклон {meanTilt:F1}° (макс {_maxTilt:F1}), " +
                  $"путь стоп {_footPath:F3} м ({fps:F3} м/с), подъём {_maxLift:F3} м, " +
                  $"контакт-флипов {_flips}, РЕВЕРСОВ/с {rps:F1}, углы {jps:F1}°/с, " +
                  $"подошвы {_minSep:F3} м, erg {agent.LastActionErg:F3}, clipErr={ClipErrRad:F4} (n={_clipErrN}, locN={_locN})" +
                  (fell ? " ПАДЕНИЕ" : ""));

        _episode++;
        if (_episode >= episodes) { Finish(); return; }
        Begin();
    }

    void Finish()
    {
        float massMin = 99f, massMax = 0f, massSum = 0f;
        foreach (var m in _masses) { massMin = Mathf.Min(massMin, m); massMax = Mathf.Max(massMax, m); massSum += m; }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("episode,seconds,passed,hits,meanH,minH,meanTilt,maxTilt,footPath,footLiftMax,contactFlips,footPathPerSec,reversalsPerSec,jointDegPerSec,swayPerSec,ankleDevMax,ankleDevMean,minSoleSep,actionErg,hits,rescueSteps,recoveries,peakStepLift,peakStepShift,peakAnkleDev,lifts,liftsPerSec,meanLiftDisp,spasm,rmsComSpeed,comInSupportPct,neckWSpeed,headWSpeed,torsoAmpDeg,headAmpDeg,headRevPerSec,colHipsAmp,colChestAmp,colHeadAmp,colMaxAbs,headErrRad,neckErrRad,spineErrRad,ankleSepMean,soleSepMean,refIdx,comPolyPct2s,comPolyPctAll,polyAreaMean,polyAreaMin,polyEmptyPct,contactFlipsPerSec,neckPitchRmsDeg,headPitchRmsDeg,clipErrRad");
        foreach (var r in _rows) sb.AppendLine(r);
        sb.AppendLine();
        sb.AppendLine("# SUMMARY");
        sb.AppendLine($"# episodes={_episode} falls={_falls}");
        sb.AppendLine($"# BALLS: hits={_masses.Count} " +
                      $"mass_min={(massMin < 90 ? massMin : 0):F1} kg mass_max={massMax:F1} kg " +
                      $"mass_mean={(massSum / Mathf.Max(1, _masses.Count)):F1} kg");
        sb.AppendLine($"# STANCE: вибрация стоп оценивается путём стоп и переключениями контакта " +
                      $"(у стоящей: путь ~0, переключений 0; «семенит» = много и того, и другого)");
        sb.AppendLine($"# VIBRATION: footPathPerSec (м/с) — проскальзывание стоп; " +
                      $"reversalsPerSec — реверсы суставов (тряска); jointDegPerSec — общая болтанка; " +
                      $"swayPerSec — качание таза вбок. " +
                      $"Стоит ровно: reversals 0-5/с, footPath <0.02 м/с. Дрожит: десятки/с.");

        sb.AppendLine($"# STAGE2: hits={_hitCount} rescueSteps={_stepCount} " +
                      $"({(_hitCount > 0 ? 100f * _stepCount / _hitCount : 0f):F0}%) " +
                      $"recoveries={_recoverCount} " +
                      $"({(_hitCount > 0 ? 100f * _recoverCount / _hitCount : 0f):F0}%) " +
                      $"ПОРОГИ шаг: подъём>={stepLift:F2} м и сдвиг>={stepShift:F2} м; " +
                      $"возврат: таз>={recoverHeightFrac:P0}, наклон<={recoverTilt:F0}°, {recoverHold:F2} с");

        Debug.Log($"[STMEASURE] ИТОГ: падений {_falls}/{_episode}, попаданий {_hitCount} " +
                  $"(масса {(massMin < 90 ? massMin : 0):F1}-{massMax:F1} кг), " +
                  $"ШАГОВ {_stepCount}/{_hitCount}, ВОЗВРАТОВ {_recoverCount}/{_hitCount} | " +
                  $"ЦИКЛ ШАГА: подъёмов>{liftThreshold * 100:F0} см = {_liftsOver5}, " +
                  $"возвратов на пол = {_returns}");

        if (writeReport)
        {
            try
            {
                string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));
                System.IO.File.WriteAllText(System.IO.Path.Combine(root, "stance_report.csv"), sb.ToString());
                Debug.Log("[STMEASURE] отчёт: stance_report.csv");
                // ---- СТАТИСТИКА ДЕЙСТВИЙ: отдельный файл, 20 строк (сустав x ось) ----
                var ab = new System.Text.StringBuilder();
                ab.AppendLine("idx,joint,axis,meanAbs,deadPct,satPct,steps");
                string[] joints = RoxyStanceAgent.LegJoints;
                float quiet = 99f, noisy = 0f; int activeJoints = 0;
                for (int i = 0; i < NA; i++)
                {
                    float ma, dp, sp;
                    ActionStat(i, out ma, out dp, out sp);
                    string jn = (i / 2) < joints.Length ? joints[i / 2] : "?";
                    string ax = (i % 2 == 0) ? "fwd(pitch)" : "side(roll)";
                    ab.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "{0},{1},{2},{3:F4},{4:F4},{5:F4},{6}", i, jn, ax, ma, dp, sp, _aN[i]));
                    if (dp < quiet) quiet = dp;
                    if (ma > noisy) noisy = ma;
                    if (ma > 0.15f) activeJoints++;
                }
                if (_aN[0] > 0)
                {
                    int totalDead = 0, totalSat = 0, totalAll = 0;
                    for (int i = 0; i < NA; i++) { totalDead += _aDead[i]; totalSat += _aSaturated[i]; totalAll += _aN[i]; }
                    float deadAll = (float)totalDead / totalAll, satAll = (float)totalSat / totalAll;
                    string verdict = deadAll > 0.9f ? "ПОЛИТИКА МОЛЧИТ (все действия в мёртвой зоне)"
                        : satAll > 0.3f ? "ПОЛИТИКА ХАОСИТ (насыщение на многих суставах)"
                        : activeJoints <= 4 ? "ПОЛИТИКА ДЕЙСТВУЕТ АДРЕСНО (активны единицы, остальные молчат)"
                        : "ПОЛИТИКА ДЕЙСТВУЕТ (активны многие суставы, насыщения мало)";
                    ab.AppendLine();
                    ab.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "# SUMMARY: dead_all={0:F3} sat_all={1:F3} active_joints(|a|>0.15)={2}/{3} min_dead={4:F3} max_mean|a|={5:F3}",
                        deadAll, satAll, activeJoints, NA, quiet, noisy));
                    ab.AppendLine("# VERDICT: " + verdict);
                    Debug.Log("[ACTSTAT] " + verdict + $" dead_all={deadAll:F2} sat_all={satAll:F2} active={activeJoints}/{NA}");
                }
                System.IO.File.WriteAllText(System.IO.Path.GetFullPath(System.IO.Path.Combine(root, "actions_report.csv")), ab.ToString());
                Debug.Log("[STMEASURE] отчёт действий: actions_report.csv");

                // ---- ОФФЛАЙН-РАЗЛИЧИЕ ПОЗ: средние локальные углы 13 суставов в стойке ----
                if (_locN > 0)
                {
                    var pb2 = new System.Text.StringBuilder();
                    pb2.AppendLine("joint,axis,factMeanDeg,refDeg,diffDeg,refIdx,frames");
                    int refUse = _refIdx;
                    // эталон берём того REF, что был в этом прогоне (фиксируется -ref)
                    var refTab2 = refUse == 0
                        ? new float[][] {
                            new[]{-1.5670f,-1.3384f,1.3180f}, new[]{-0.0108f,3.1416f,3.1370f}, new[]{0.0083f,-0.0007f,-0.0028f},
                            new[]{0.2369f,0.0013f,0.0018f}, new[]{-0.2404f,-0.0006f,0.0009f},
                            new[]{-1.3264f,-2.2849f,-2.4431f}, new[]{-1.3276f,2.2901f,2.4375f},
                            new[]{-1.2165f,-0.1674f,0.0055f}, new[]{-1.2179f,0.1675f,-0.0062f},
                            new[]{0.0011f,-0.0974f,0.0217f}, new[]{0.0009f,0.0974f,-0.0223f},
                            new[]{-0.2639f,-0.1320f,-0.1216f}, new[]{-0.2396f,0.1246f,0.1349f} }
                        : new float[][] {
                            new[]{-1.5708f,0.0000f,0.0000f}, new[]{-0.0300f,3.1392f,3.0900f}, new[]{0.0559f,0.0036f,-0.1074f},
                            new[]{0.2282f,0.0120f,-0.0043f}, new[]{-0.2176f,0.0132f,-0.0071f},
                            new[]{-1.0857f,-1.7421f,-2.8218f}, new[]{-1.3135f,1.8963f,2.8514f},
                            new[]{-0.7415f,-0.4903f,0.1678f}, new[]{-0.8520f,0.4875f,-0.2129f},
                            new[]{-0.0096f,0.0227f,0.3974f}, new[]{-0.0011f,-0.0048f,-0.3846f},
                            new[]{-0.1226f,0.3902f,-0.1378f}, new[]{-0.3247f,-0.0325f,0.0149f} };
                    string[] axn = { "X", "Y", "Z" };
                    for (int li = 0; li < 13; li++)
                        for (int ax = 0; ax < 3; ax++)
                        {
                            float meanFact = refTab2[li][ax] + _locDelta[li, ax] / _locN;
                            pb2.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                                "{0},{1},{2:F2},{3:F2},{4:F2},{5},{6}",
                                RoxyStanceAgent.RefJoints[li], axn[ax], meanFact * Mathf.Rad2Deg,
                                refTab2[li][ax] * Mathf.Rad2Deg, (meanFact - refTab2[li][ax]) * Mathf.Rad2Deg,
                                refUse, _locN));
                        }
                System.IO.File.WriteAllText(System.IO.Path.GetFullPath(System.IO.Path.Combine(root, "pose_means.csv")), pb2.ToString());
                    Debug.Log("[STMEASURE] pose_means.csv: средние локальные углы 13 суставов");
                }
                // ---- РАЗЛОЖЕНИЕ clipErr ПО СУСТАВАМ (IDLE-эпизоды) ----
                if (_clipErrN > 0)
                {
                    var cb = new System.Text.StringBuilder();
                    cb.AppendLine("joint,factMeanDegX,refMeanDegX,meanAbsErrDegX,frames");
                    for (int li = 0; li < 13; li++)
                        cb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "{0},{1:F3},{2:F3},{3:F3},{4}",
                            RoxyStanceAgent.RefJoints[li], ClipJointFactDeg(li), ClipJointRefDeg(li), ClipJointErrDeg(li), _clipErrN));
                    System.IO.File.WriteAllText(System.IO.Path.GetFullPath(System.IO.Path.Combine(root, "clip_err_by_joint.csv")), cb.ToString());
                    Debug.Log("[STMEASURE] clip_err_by_joint.csv: разложение clipErr по 13 суставам");
                }
                // ---- СРЕДНИЙ ФАКТИЧЕСКИЙ ВЕКТОР ПОЗЫ (13 суставов, X) — для сравнения команд ----
                if (_factXN > 0)
                {
                    var fb = new System.Text.StringBuilder();
                    fb.AppendLine("joint,factMeanXDeg,frames,refIdx");
                    for (int li = 0; li < 13; li++)
                        fb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "{0},{1:F4},{2},{3}", RoxyStanceAgent.RefJoints[li], FactMeanXDeg(li), _factXN, _refIdx));
                    System.IO.File.WriteAllText(System.IO.Path.GetFullPath(System.IO.Path.Combine(root, "fact_pose_by_joint.csv")), fb.ToString());
                    Debug.Log("[STMEASURE] fact_pose_by_joint.csv");
                }
            }
            catch (System.Exception e) { Debug.LogWarning($"[STMEASURE] {e.Message}"); }
        }
        Application.Quit(0);
    }

    static Transform FindBone(RoxyStanceAgent a, string n)
    {
        if (a == null) return null;
        foreach (var t in a.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    /// <summary>Площадь выпуклой оболочки в плоскости XZ (м²), формула шнуровки.</summary>
    static float PolygonArea(List<Vector3> hull)
    {
        if (hull == null || hull.Count < 3) return 0f;
        float s = 0f;
        for (int i = 0; i < hull.Count; i++)
        {
            Vector3 a = hull[i], b = hull[(i + 1) % hull.Count];
            s += a.x * b.z - b.x * a.z;
        }
        return Mathf.Abs(s) * 0.5f;
    }
}
