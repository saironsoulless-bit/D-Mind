using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// СПИННОЙ МОЗГ: связывает нейросеть с телом.
///
/// Никаких ПД-регуляторов, никаких правил «если наклон, то команда».
/// Только: сенсоры → нейросеть → целевые углы мышц.
///
/// «Сознание» (внешний код или игрок) просто говорит «стой» — этот
/// компонент дальше всё делает сам, как спинной мозг.
///
/// ЧТО ДЕЛАЕТ:
///   1. собирает сенсоры (ЦМ, наклон, высота, углы и скорости суставов)
///   2. прогоняет их через нейросеть
///   3. превращает выход сети в целевые углы суставов
///   4. отдаёт их мышцам (RoxyMuscles → ConfigurableJoint.slerpDrive)
///
/// АНАТОМИЧЕСКИЕ ПРЕДЕЛЫ соблюдаются: выход сети масштабируется в
/// допустимый диапазон каждого сустава, заданный шарниром.
/// </summary>
public class RoxySpinalCord : MonoBehaviour
{
    [Header("Ссылки")]
    public RagdollRig rig;
    public RoxyMuscles muscles;
    public RoxyBalance body;          // только для чтения ЦМ/наклона
    public RoxySkin skin;             // осязание: давление на стопы и касания

    [Header("Мозг")]
    public string brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    public RoxyBrain brain;

    [Header("Размерности")]
    public int hiddenNeurons = 32;

    [Header("Управляемые суставы (в этом порядке — моторные команды)")]
    // Суставы, которые ведёт КЛИП, а не сеть (гибридный режим).
    public string[] clipDrivenJoints;

    /// <summary>
    /// БАЗОВЫЙ УГОЛ ОТ КЛИПА, к которому сеть ДОБАВЛЯЕТ коррекцию.
    ///
    /// ЗАМЕР (hybrid): вариант «ноги из клипа 1x + торс от сети» дал
    /// НАСТОЯЩИЙ ШАГ — подъём стоп 7.9 см, вынос 30.7 см, вперёд 1.03 м.
    /// Но падал на 2.4 с: сеть и клип ПЕРЕЗАПИСЫВАЛИ друг друга.
    /// А если исключить ноги из сети — падает на 0.4 с, потому что
    /// сеть нужна на ногах для баланса.
    ///
    /// РЕШЕНИЕ: не заменять, а СКЛАДЫВАТЬ. Клип даёт базу (шаг),
    /// сеть даёт коррекцию (баланс). Как в реальном теле: CPG даёт ритм,
    /// кора поправляет.
    /// </summary>
    public System.Collections.Generic.Dictionary<string, float> clipBaseAngle;
    [Range(0f, 1f)] public float clipCorrectionGain = 0.35f;

    public string[] motorJoints = {
        "Left leg", "Right leg",
        "Left Knee", "Right Knee",
        "Left Foot", "Right Foot",
        "Spine", "Chest",
    };

    [Header("Состояние")]
    public bool active;

    /// <summary>
    /// КОМАНДА ПЕРЕНОСА ВЕСА (-1 = левая нога, 0 = ровно, +1 = правая).
    /// Это «намерение» от коры: сеть решает, как его выполнить мышцами.
    /// </summary>
    [Range(-1f, 1f)] public float commandLateral;

    /// <summary>Команда приседа: -1 встать, 0 стоять, +1 присесть.</summary>
    [Range(-1f, 1f)] public float commandSquat;

    /// <summary>Фаза походки в циклах (0..1): для датчика sin/cos.</summary>
    public float gaitPhase;
    public float[] lastSensors;
    public float[] lastMotor;

    // ---------- внутреннее ----------
    bool _inited;
    int _initedIn, _initedOut;
    ConfigurableJoint[] _joints;
    Transform[] _jointTransforms;
    Quaternion[] _restRot;
    float[] _loLimit, _hiLimit;      // допустимый диапазон угла, градусы
    Vector3 _startPos;

    /// <summary>
    /// Сенсоров: 11 общих + 2 на каждый сустав (угол + скорость) + тактильные.
    ///
    /// 11-й общий сенсор — КОМАНДА ПЕРЕНОСА ВЕСА (этап 3).
    /// Без неё сеть не знает, куда переносить: замер weight_shift показал
    /// ровно 50/50 и амплитуду 1% за 20 секунд — переноса не было вообще.
    /// Команда приходит от «коры» (в тесте — синусоида, в игре — ввод).
    /// </summary>
    public int SensorCount => 25 + motorJoints.Length * 2 + (skin != null ? skin.SensorCount : 0);
    /// <summary>
    /// Моторных команд: на каждый сустав ДВА выхода — целевой угол и сила.
    /// Сознание не думает, сколько тянуть: сеть решает и куда гнуть,
    /// и насколько напрячь мышцу.
    /// </summary>
    /// <summary>
    /// ТРИ ВЫХОДА НА СУСТАВ: угол вперёд/назад, угол ВБОК, сила.
    ///
    /// ЗАМЕР (two_axis): SetTarget2D существовал, но не вызывался нигде.
    /// Сеть управляла одной осью, поэтому боковое движение было недоступно.
    /// А замер показал: Right leg вперёд 3.07 см, ВБОК 21.09 см — в 7 раз
    /// больше. Без боковой оси перенос веса упирался в архитектуру.
    ///
    /// Порядок выходов: [0..n-1] угол вперёд, [n..2n-1] угол вбок,
    /// [2n..3n-1] сила. Именно в таком порядке, чтобы тёплый старт мог
    /// перенести старые веса: угол и сила остаются на своих местах.
    /// </summary>
    public int MotorCount => motorJoints.Length * 3;

    public void EnsureInit()
    {
        // ЗАЩИТА ОТ ПОВТОРНОГО ВЫЗОВА.
        //
        // КРИТИЧНЫЙ БАГ (замер outputs): все выходы сети были РОВНО 0.000,
        // все 8 суставов имели активацию ровно 50%. Причина: EnsureInit не
        // имел флага инициализации и вызывался из КАЖДОГО Think(). Он
        // перезагружал мозг с диска и пересоздавал lastMotor = new float[nOut]
        // каждый кадр — то есть выходы обнулялись сразу после вычисления.
        //
        // Теперь инициализация проходит один раз, а при смене размерности
        // (например, подключили кожу) — заново.
        if (_inited && _initedIn == SensorCount && _initedOut == MotorCount) return;

        // ИНИЦИАЛИЗИРОВАТЬ КОЖУ ДО РАСЧЁТА РАЗМЕРНОСТИ.
        // Иначе skin.SensorCount = 0, и мозг создаётся на 26 входов вместо 43.
        // В плеере это давало «сенсоров 26» и загрузку СЛУЧАЙНОГО мозга:
        // обученный не подходил по размеру, и кукла падала (замер: hipsY 0.13).
        if (skin == null) skin = GetComponent<RoxySkin>();
        if (skin == null) skin = gameObject.AddComponent<RoxySkin>();   // в сцене его может не быть
        if (skin != null)
        {
            if (skin.rig == null) skin.rig = GetComponent<RagdollRig>();
            skin.EnsureInit();
        }

        if (rig == null) rig = GetComponent<RagdollRig>();
        if (muscles == null) muscles = GetComponent<RoxyMuscles>();
        if (body == null) body = GetComponent<RoxyBalance>();
        if (skin == null) skin = GetComponent<RoxySkin>();
        if (rig != null) rig.EnsureInit();
        if (muscles != null) muscles.EnsureInit();
        if (body != null) body.EnsureInit();
        if (skin != null) skin.EnsureInit();

        int n = motorJoints.Length;
        _joints = new ConfigurableJoint[n];
        _jointTransforms = new Transform[n];
        _restRot = new Quaternion[n];
        _loLimit = new float[n];
        _hiLimit = new float[n];

        for (int i = 0; i < n; i++)
        {
            var t = FindBone(motorJoints[i]);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            _joints[i] = j;
            _jointTransforms[i] = t;
            _restRot[i] = t.localRotation;

            // анатомические пределы берём из шарнира
            ReadLimits(j, out _loLimit[i], out _hiLimit[i]);
        }

        int nIn = SensorCount;
        int nOut = MotorCount;

        brain = RoxyBrain.Load(brainPath);
        if (brain == null || brain.nIn != nIn || brain.nOut != nOut)
        {
            brain = new RoxyBrain(nIn, hiddenNeurons, nOut);
            brain.Randomize(new System.Random(12345));
            Debug.Log($"[CORD] новый мозг {nIn}->{hiddenNeurons}->{nOut}, " +
                      $"весов {brain.WeightCount}");
        }
        else
        {
            Debug.Log($"[CORD] мозг загружен из {brainPath}, весов {brain.WeightCount}");
        }

        lastSensors = new float[nIn];
        lastMotor = new float[nOut];
        _inited = true;
        _initedIn = nIn;
        _initedOut = nOut;
        _startPos = rig != null && rig.pelvis != null ? rig.pelvis.position : transform.position;
    }

    static void ReadLimits(ConfigurableJoint j, out float lo, out float hi)
    {
        // основной диапазон — по оси X (сгиб), он у нас рабочий
        lo = j.lowAngularXLimit.limit;
        hi = j.highAngularXLimit.limit;

        // у колен и локтей знак инвертирован при сборке
        string n = j.name;
        if (n.Contains("Knee") || n.Contains("Elbow"))
        {
            lo = -j.highAngularXLimit.limit;
            hi = -j.lowAngularXLimit.limit;
        }

        // страховка от вырожденных пределов
        if (hi - lo < 5f) { lo = -30f; hi = 30f; }
    }

    Transform FindBone(string name)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    // ==================================================================
    //  СЕНСОРЫ
    // ==================================================================

    /// <summary>
    /// Собрать состояние тела так, как его «чувствует» спинной мозг.
    /// Всё нормировано в примерно [-1, 1], чтобы сеть работала устойчиво.
    /// </summary>
    public float[] ReadSensors()
    {
        EnsureInit();
        var s = lastSensors;
        int k = 0;

        Vector3 com = body != null ? body.com : Vector3.zero;
        Vector3 sup = body != null ? body.supportCenter : Vector3.zero;
        Vector3 cv = body != null ? body.comVelocity : Vector3.zero;

        // 1-2: смещение ЦМ относительно опоры (горизонталь)
        s[k++] = Clamp((com.x - sup.x) / 0.15f);
        s[k++] = Clamp((com.z - sup.z) / 0.15f);

        // 3-4: скорость ЦМ (горизонталь)
        s[k++] = Clamp(cv.x / 1.0f);
        s[k++] = Clamp(cv.z / 1.0f);

        // 5-6: наклон корпуса
        s[k++] = Clamp((body != null ? body.tiltFwdDeg : 0f) / 45f);
        s[k++] = Clamp((body != null ? body.tiltSideDeg : 0f) / 45f);

        // 7-8: скорость наклона
        float rf = body != null ? body.tiltRateDeg : 0f;
        s[k++] = Clamp(rf / 180f);
        s[k++] = Clamp(rf / 180f);

        // 9: высота таза над опорой
        float pelvisY = rig != null && rig.pelvis != null ? rig.pelvis.position.y : 0f;
        s[k++] = Clamp((pelvisY - sup.y) / 1.0f);

        // 10: вертикальная скорость таза
        float vy = rig != null && rig.pelvis != null && rig.pelvis.GetComponent<Rigidbody>() != null
            ? rig.pelvis.GetComponent<Rigidbody>().linearVelocity.y : 0f;
        s[k++] = Clamp(vy / 1.0f);

        // дальше: угол и скорость каждого сустава
        for (int i = 0; i < motorJoints.Length; i++)
        {
            float ang = 0f, vel = 0f;
            if (_jointTransforms[i] != null)
            {
                ang = AngleOf(i);
                var rb = _jointTransforms[i].GetComponent<Rigidbody>();
                if (rb != null) vel = rb.angularVelocity.magnitude;
            }
            // угол нормируем по пределу сустава
            float span = Mathf.Max(1f, Mathf.Abs(_hiLimit[i] - _loLimit[i]));
            s[k++] = Clamp(ang / span);
            s[k++] = Clamp(vel / 10f);
        }

        // ОСЯЗАНИЕ: давление на зоны стоп и касания по телу.
        // Это и есть «чувство веса»: пятка/носок/внутренняя/наружная сторона.
        if (skin != null)
        {
            skin.Sense();
            k = skin.WriteSensors(s, k);
        }

        // XCoM — ЭКСТРАПОЛИРОВАННЫЙ ЦЕНТР МАСС (некролог).
        //
        // XCoM = CoM + скорость/ω₀, где ω₀ = sqrt(g / h_com).
        // Это точка, куда тело ЛЕТИТ с учётом скорости. Именно по XCoM
        // человек понимает, что пора отдать таз или надавить носками.
        // Без него сеть видит только текущее положение и опаздывает.
        if (body != null)
        {
            Vector3 c = body.com;
            Vector3 cmv = body.comVelocity;
            float hCom = Mathf.Max(0.1f, c.y - sup.y);
            float omega0 = Mathf.Sqrt(9.81f / hCom);
            Vector3 xcom = c + cmv / Mathf.Max(0.1f, omega0);
            s[k++] = Clamp((xcom.x - sup.x) / 0.15f);
            s[k++] = Clamp((xcom.z - sup.z) / 0.15f);
        }
        else { s[k++] = 0f; s[k++] = 0f; }

        // ОСАНКА: НАСКОЛЬКО ГОЛОВА ВЫНЕСЕНА ВПЕРЁД ОТНОСИТЕЛЬНО ТАЗА.
        //
        // ЗАМЕР (hunch): голова уходила на 11.5 см вперёд от таза, хотя
        // таз стоял вертикально. Это сгорбленность, и прежний показатель
        // наклона (up таза) её не видел. Человек держит голову НАД тазом.
        {
            var hd = FindBone("Head");
            var pv = rig != null ? rig.pelvis : null;
            if (hd != null && pv != null)
            {
                Vector3 d = hd.position - pv.position;
                s[k++] = Clamp(Vector3.Dot(d, Vector3.forward) / 0.15f);
                s[k++] = Clamp(Vector3.Dot(d, Vector3.right) / 0.15f);
            }
            else { s[k++] = 0f; s[k++] = 0f; }
        }

        // МЯЧ: БЛИЖАЙШАЯ УГРОЗА — 7 сенсоров.
        //
        // ЗАМЕР: сеть не видела шаров вообще (0 упоминаний). Она реагировала
        // только на последствия удара, поэтому «выставить стопу заранее»
        // было физически невозможно. Заказчик: «пусть учится ловить себя
        // ногой, выставлять её в сторону падения».
        //
        // Подаём: относительное положение (3), скорость (3), время до
        // контакта (1). Нормализация такая же, как у остальных сенсоров:
        // делим на характерный масштаб, чтобы значения были в -1..1.
        {
            Vector3 bp, bv; float ttc;
            if (rig != null && rig.NearestThreat(out bp, out bv, out ttc))
            {
                s[k++] = Clamp(bp.x / 3f);
                s[k++] = Clamp(bp.y / 3f);
                s[k++] = Clamp(bp.z / 3f);
                s[k++] = Clamp(bv.x / 12f);
                s[k++] = Clamp(bv.y / 12f);
                s[k++] = Clamp(bv.z / 12f);
                // 0 с = вот-вот, 2 с и больше = далеко/нет угрозы
                s[k++] = Clamp(1f - ttc / 2f);
            }
            else
            {
                for (int bi = 0; bi < 7; bi++) s[k++] = 0f;
            }
        }

        // КОМАНДА ПРИСЕДА (этап 12): -1 встать, 0 стоять, +1 присесть.
        // Сеть сама решает, как гнуть колени, наклонять таз и держать
        // равновесие. Скриптового управления приседом нет.
        s[k++] = Clamp(commandSquat);

        // КОМАНДА ПЕРЕНОСА ВЕСА (этап 3) — В КОНЦЕ.
        // Так первые 43 входа сохраняют прежний порядок, и мозг,
        // обученный на 43 сенсорах, переносится тёплым стартом:
        // его веса копируются как есть, а новый вход получает 0.
        s[k++] = Clamp(commandLateral);

        // ФАЗА ПОХОДКИ — 2 сенсора (sin/cos) — В САМОМ КОНЦЕ.
        //
        // ЗАМЕР: сеть получала 56 сенсоров, но НИ ОДИН не говорил, где она
        // в цикле походки. Траектория эталона зависит от времени, а время
        // сети недоступно — следовать ей физически невозможно. Обучение
        // стояло на «эталон 0.21» тридцать поколений именно из-за этого.
        //
        // ВАЖНО: пишем В КОНЦЕ, а не в середине. Тёплый старт копирует веса
        // ПО ИНДЕКСАМ: если вставить сенсор в середину, все последующие
        // сдвигаются, и веса попадают не к тем входам. Замер: после вставки
        // в середину стойка упала до 14-16% даже у рабочего мозга.
        s[k++] = Mathf.Sin(gaitPhase * 2f * Mathf.PI);
        s[k++] = Mathf.Cos(gaitPhase * 2f * Mathf.PI);

        return s;
    }

    /// <summary>Текущий угол сустава в градусах (по основной оси).</summary>
    float AngleOf(int i)
    {
        if (_jointTransforms[i] == null) return 0f;
        return Quaternion.Angle(_jointTransforms[i].localRotation, _restRot[i]);
    }

    static float Clamp(float v) => Mathf.Clamp(v, -1f, 1f);

    // ==================================================================
    //  МОТОРНЫЕ КОМАНДЫ
    // ==================================================================

    /// <summary>
    /// Прогнать сенсоры через сеть и применить моторные команды к мышцам.
    /// Вызывается из шага физики.
    ///
    /// ВАЖНО: сеть задаёт не только ЦЕЛЕВОЙ УГОЛ, но и СИЛУ мышцы.
    /// Это и есть «спинной мозг»: сознание не думает, сколько тянуть —
    /// сеть решает и куда гнуть, и насколько напрячь.
    /// </summary>
    public void Think(float dt)
    {
        if (!active) return;
        EnsureInit();

        var sensors = ReadSensors();
        var motor = brain.Forward(sensors);
        lastMotor = motor;

        // последние motorJoints.Length значений — сила каждой мышцы (0..1)
        int sideOffset = motorJoints.Length;
        int forceOffset = motorJoints.Length * 2;

        // ОБНУЛИТЬ ВСЕ МЫШЦЫ, КРОМЕ УПРАВЛЯЕМЫХ СЕТЬЮ.
        //
        // ПРОБЛЕМА (замер обучения): фитнес стоял на 0.13-0.28, время стойки
        // 1-3 с. Причина — сеть управляла 8 суставами, а остальные 38 мышц
        // (руки, шея, пальцы, торс) жёстко держали позу покоя с ПОЛНОЙ силой.
        // Они гасили любые коррекции, которые давала сеть: ноги пытались
        // балансировать, а торс и руки были как бетон.
        //
        // Теперь неуправляемые мышцы держат позу МЯГКО (активация 0.35) —
        // как человек в стойке «смирно»: руки висят, но не напряжены.
        // Полную силу получают только те суставы, которыми управляет сеть.
        const float PassiveActivation = 0.35f;
        if (muscles != null)
        {
            foreach (var m in muscles.All)
            {
                if (m.joint == null) continue;
                if (IsMotor(m.bone)) continue;      // их задаст сеть ниже
                ApplyMuscle(m.bone, 0f, PassiveActivation);
            }
        }

        for (int i = 0; i < motorJoints.Length; i++)
        {
            if (_joints[i] == null) continue;

            // ПРОПУСТИТЬ СУСТАВЫ, КОТОРЫЕ ВЕДЁТ КЛИП.
            //
            // ЗАМЕР (hybrid): вариант «ноги из клипа 1x + торс от сети» дал
            // НАСТОЯЩИЙ ШАГ — подъём стоп 7.9 см, вынос 30.7 см (как в клипе
            // 28-34), вперёд 1.03 м. Но падал на 2.4 с, потому что СЕТЬ
            // перезаписывала ноги сразу после клипа — конфликт за суставы.
            //
            // Теперь можно исключить ноги из управления сети: клип ведёт
            // ноги, сеть ведёт торс и баланс. Никакого конфликта.
            if (clipDrivenJoints != null)
            {
                bool skip = false;
                for (int cj = 0; cj < clipDrivenJoints.Length; cj++)
                    if (motorJoints[i] == clipDrivenJoints[cj]) { skip = true; break; }
                if (skip) continue;
            }

            // выход сети [-1,1] → анатомический диапазон сустава
            float lo = _loLimit[i], hi = _hiLimit[i];
            float ang = motor[i] >= 0f
                ? motor[i] * hi
                : -motor[i] * lo;
            ang = Mathf.Clamp(ang, lo, hi);

            // КЛИП -> SECONDARY (ВЫНОС), СЕТЬ -> PRIMARY (КАК ОБУЧЕНА).
            //
            // ЗАМЕР (clip_reach): у бедра primary (-0.03,-1,0) ВЕРТИКАЛЬНА —
            // это поворот носком. Вынос вперёд живёт на secondary
            // (-1,0.03,0) с пределом ±120°.
            //
            // Попытка перевести СЕТЬ на secondary СЛОМАЛА стойку (99%->11%):
            // сеть обучена под primary. Поэтому:
            //   • сеть по-прежнему подаёт в primary — стойка цела
            //   • клип подаётся в SECONDARY отдельным параметром — вынос
            float clipSideAng = 0f;
            if (clipBaseAngle != null && clipBaseAngle.TryGetValue(motorJoints[i], out float baseAng))
            {
                ang = Mathf.Clamp(baseAng + ang * clipCorrectionGain, lo, hi);
                // ИНВЕРСИЯ ЗНАКА ДЛЯ БЁДЕР.
                //
                // ЗАМЕР (clip_reach): подали +20° по secondary -> факт -18.6°.
                // ЗАМЕР (foot_step): чистый клип гонит стопы НАЗАД
                //   Л: -24.2..10.0 см, П: -33.1..0.4 см, таз -96.8 см назад.
                // Тело валилось назад, потому что опора уезжала назад.
                //
                // Знак secondary у бедра инвертирован относительно «вперёд».
                // Инвертируем клип — тогда нога пойдёт ВПЕРЁД.
                bool hip = motorJoints[i] == "Left leg" || motorJoints[i] == "Right leg";
                clipSideAng = baseAng * (1f - clipCorrectionGain) * (hip ? -1f : 1f);
            }

            // СИЛА МЫШЦЫ — АНАТОМИЧЕСКИЙ ТОНУС + РЕФЛЕКС РАСТЯЖЕНИЯ.
            //
            // ЗАМЕР (muscle_audit): все 8 суставов жали ровно по 50%, и это
            // был «столб»: колени и корпус напряжены так же, как голеностоп.
            // Заказчик: «не увидел работы голеней, коленей, бёдер, спины».
            //
            // БИОМЕХАНИКА ЧЕЛОВЕКА (источники):
            //   • в спокойной стойке ведёт ГОЛЕНОСТОП — камбаловидная мышца
            //     держит наклон тела (перевёрнутый маятник);
            //   • колени выпрямлены и почти молчат (иначе человек устаёт);
            //   • бёдра работают только на боковой наклон (отводящие);
            //   • спина и руки практически не участвуют.
            //
            // СИЛА МЫШЦЫ: РЕКОМЕНДАЦИЯ + СВОБОДА СЕТИ.
            //
            // БЫЛО (ошибка): activation = tone × clamp01(out+1). При выходе
            // сети ≈0 множитель ≈1, и напряжение было ЗАПЕЧЕНО константой —
            // отсюда «паралич», который увидел заказчик.
            //
            // ТЕПЕРЬ тонус — это РЕКОМЕНДАЦИЯ (середина диапазона), а сеть
            // свободно двигает активацию в любую сторону:
            //
            //     activation = clamp01(tone + out * 0.60)
            //
            // При out = -1 мышца расслаблена почти в 0, при out = +1 —
            // напряжена почти в 100%. Тонус лишь подсказывает, где начинать:
            // голеностопу выгоднее начинать с высокой силы, колену — с низкой.
            // Но уйти от рекомендации сеть может всегда, и «всегда одинаково»
            // напряжение быть не может — это и было требованием заказчика.
            float tone;
            switch (GroupOfBone(motorJoints[i]))
            {
                case "ankle": tone = 0.55f; break;   // голеностоп ведёт стойку
                case "hip": tone = 0.30f; break;    // боковой наклон
                case "knee": tone = 0.20f; break;   // в норме почти молчит
                // ТОРС ПОДНЯТ С 0.25 ДО 0.60.
                // ЗАМЕР (torso_strength): выше таза 38.3 кг = 376 Н, а сила
                // сустава торса была 500 * 0.25 = 125 Н. Она физически
                // не могла удержать верх — отсюда «болтается, перевешивает».
                // Заказчик: «её верхняя часть тела расслаблена и болтается,
                // дай ей спину и шею в контроль».
                case "torso": tone = 0.45f; break;  // ТОРС: 0.25 -> 0.45 (переобучение)
                case "shoulder": tone = 0.30f; break; // руки в противовес ногам
                case "elbow": tone = 0.20f; break;
                default: tone = 0.30f; break;
            }

            int fi = forceOffset + i;
            float outForce = fi < motor.Length ? motor[fi] : 0f;
            float activation = Mathf.Clamp01(tone + outForce * 0.60f);

            int si = sideOffset + i;
            float outSide = si < motor.Length ? motor[si] : 0f;
            float sideAng = outSide * 45f;   // анатомический предел отведения

            ApplyMuscle2(motorJoints[i], ang, sideAng, activation, clipSideAng);
        }
    }

    /// <summary>Группа мышцы по имени кости (как в RoxyMuscles).</summary>
    static string GroupOfBone(string bone)
    {
        if (bone == "Left Foot" || bone == "Right Foot") return "ankle";
        if (bone == "Left Knee" || bone == "Right Knee") return "knee";
        if (bone == "Left leg" || bone == "Right leg") return "hip";
        return "torso";
    }

    /// <summary>Управляет ли сеть этим суставом.</summary>
    bool IsMotor(string bone)
    {
        for (int i = 0; i < motorJoints.Length; i++)
            if (motorJoints[i] == bone) return true;
        return false;
    }

    /// <summary>
    /// Применить ДВЕ оси: угол вперёд/назад и угол ВБОК, плюс сила.
    ///
    /// Раньше был только ApplyMuscle (одна ось). Замер two_axis показал:
    /// боковое движение бедра смещает таз на 21 см против 3 см вперёд —
    /// именно оно нужно для переноса веса, и его не было в управлении.
    ///
    /// Комбинируем как RoxyMuscles.SetTarget2D: сначала сагитталь вокруг
    /// оси привода, затем бок вокруг локальной forward. Порядок важен:
    /// при обратном бок заваливает сагиттальную составляющую.
    /// </summary>
    void ApplyMuscle2(string bone, float fwdDeg, float sideDeg, float activation,
                      float clipSideDeg = 0f)
    {
        if (muscles == null) return;

        RoxyMuscles.Muscle mm = default;
        bool found = false;
        foreach (var m in muscles.All)
            if (m.bone == bone) { mm = m; found = true; break; }
        if (!found) return;

        var j = mm.joint;
        if (j == null) return;

        j.rotationDriveMode = RotationDriveMode.Slerp;

        float spring = RoxyMuscles.SpringFor(mm.group) * activation;
        float damper = RoxyMuscles.DamperFor(mm.group) * Mathf.Max(0.15f, activation);
        float maxF = RoxyMuscles.ForceFor(mm.group) * activation;

        var d = j.slerpDrive;
        d.positionSpring = spring;
        d.positionDamper = damper;
        d.maximumForce = maxF;
        j.slerpDrive = d;

        bool noFwd = Mathf.Abs(fwdDeg) < 0.01f;
        bool noSide = Mathf.Abs(sideDeg) < 0.01f;

        if (noFwd && noSide) { j.targetRotation = Quaternion.identity; return; }

        Quaternion qF = noFwd ? Quaternion.identity
                              : Quaternion.AngleAxis(fwdDeg, mm.axisLocal);
        Quaternion qS = noSide ? Quaternion.identity
                               : Quaternion.AngleAxis(sideDeg, Vector3.forward);

        // КЛИП В SECONDARY: ВЫНОС НОГИ ВПЕРЁД.
        // Замер: secondary бедра (-1,0.03,0) горизонтальна — вращение
        // вокруг неё ВЫНОСИТ ногу вперёд (предел ±120°). Primary у бедра
        // вертикальна и лишь крутит носок, поэтому клип идёт сюда.
        Quaternion qClip = Quaternion.identity;
        if (Mathf.Abs(clipSideDeg) > 0.01f)
        {
            Vector3 secAx = j.secondaryAxis.sqrMagnitude > 1e-6f
                ? j.secondaryAxis.normalized
                : Vector3.right;
            qClip = Quaternion.AngleAxis(clipSideDeg, secAx);
        }

        j.targetRotation = qClip * qS * qF;
    }

    /// <summary>
    /// Применить команду к мышце: цель + сила.
    /// activation = 0 — мышца расслаблена, 1 — полная сила.
    /// </summary>
    void ApplyMuscle(string bone, float angleDeg, float activation)
    {
        if (muscles == null) return;

        // найти мышцу и её группу
        RoxyMuscles.Muscle mm = default;
        bool found = false;
        foreach (var m in muscles.All)
            if (m.bone == bone) { mm = m; found = true; break; }
        if (!found) return;

        var j = mm.joint;
        if (j == null) return;

        j.rotationDriveMode = RotationDriveMode.Slerp;

        // жёсткость и предел масштабируются активацией
        float spring = RoxyMuscles.SpringFor(mm.group) * activation;
        float damper = RoxyMuscles.DamperFor(mm.group) * Mathf.Max(0.15f, activation);
        float maxF = RoxyMuscles.ForceFor(mm.group) * activation;

        var d = j.slerpDrive;
        d.positionSpring = spring;
        d.positionDamper = damper;
        d.maximumForce = maxF;
        j.slerpDrive = d;

        j.targetRotation = Mathf.Abs(angleDeg) < 0.01f
            ? Quaternion.identity
            : Quaternion.AngleAxis(angleDeg, mm.axisLocal);
    }

    // ==================================================================
    //  СЛУЖЕБНОЕ
    // ==================================================================

    public void ResetState()
    {
        _inited = false;
        EnsureInit();
        if (rig != null && rig.pelvis != null) _startPos = rig.pelvis.position;
    }

    public void SaveBrain() => brain?.Save(brainPath);
    public void LoadBrain()
    {
        var b = RoxyBrain.Load(brainPath);
        if (b != null && b.nIn == SensorCount && b.nOut == MotorCount)
        {
            brain = b;
            Debug.Log($"[CORD] мозг перезагружен: {brainPath}");
        }
    }

    /// <summary>Поставить тело в стартовую позу и включить управление.</summary>
    public void StandUp()
    {
        EnsureInit();
        if (rig != null)
        {
            rig.SetFrozen(true);
            muscles.PrepareForStance();
            rig.SetFrozen(false);
            Physics.SyncTransforms();
        }
        if (body != null) body.ResetState();
        _startPos = rig != null && rig.pelvis != null ? rig.pelvis.position : transform.position;
        active = true;
    }

    public void Stop() => active = false;
}
