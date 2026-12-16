using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ШУТЕР ШАРОВ — внешнее воздействие на Roxy.
///
/// ЗАЧЕМ. База «спасательный шаг» проверяется только так: по ней бьют.
/// Каждые minInterval..maxInterval секунд в сторону торса/таза летит
/// физический шар с массой, достаточной, чтобы сбить равновесие.
///
/// ПОЧЕМУ ФИЗИЧЕСКИЙ ШАР, А НЕ ИМПУЛЬС. Импульс, приложенный скриптом,
/// невидим для агента и не проверяет контакты/самоколлизии. Шар летит в
/// мире, сталкивается с настоящим рэгдоллом, и его удар — это обычная
/// физика. Плюс он виден в плеере, то есть заказчик сам видит, что в неё
/// действительно бросают.
///
/// Попадание считается по первому касанию шара с телом Roxy: это и есть
/// «удар», от которого нужно сделать спасательный шаг.
/// </summary>
[DisallowMultipleComponent]
public class BallShooter : MonoBehaviour
{
    [Header("Кого бьём")]
    public Transform target;                 // ROXY_MASTER
    public Transform aimAt;                  // Chest (падает на Hips, если пусто)

    [Header("Расписание")]
    public bool autoFire = true;
    public float minInterval = 3f;
    public float maxInterval = 5f;

    [Tooltip("Пауза после начала эпизода, прежде чем стрелять, с")]
    public float firstShotDelay = 1.5f;

    [Header("Курикулум силы удара")]
    // ЗАМЕР (этап 2, 100k): при массе 14-30 кг политика, никогда не видевшая
    // ударов, падает 12/12 — удар слишком тяжёл для первого контакта.
    // scale = 1 (полный удар по ТЗ) поднимается постепенно за эпизоды, чтобы
    // сначала выучить «подними ногу», а потом держать настоящий удар.
    // ЗАМЕР (rescue7, 300k): курс 0.15 давал шары 2-5 кг, она их держала
    // стоя, но НЕ ШАГАЛА (шаг 4/37 попаданий). На настоящем весе 8-15 кг
    // шага нет вовсе. Начинаем с 0.4 (8-12 кг) — удар уже требует реакции.
    [Range(0.05f, 1f)] public float impactScale = 0.35f;

    [Tooltip("За сколько эпизодов сила удара доходит до полной")]
    public int rampEpisodes = 800;

    [Header("Снаряд: РАЗНЫЙ вес и размер")]
    // ТЗ: шары должны быть разного веса. Лёгкий (3 кг) учит не реагировать
    // на мелочь, тяжёлый (16 кг) — обязательно шагать. Если вес всегда
    // одинаковый, политика подгоняет один ответ под один импульс.
    // ЗАМЕР (400k): при 3-9 кг она перестала падать и НЕ ШАГАЕТ —
    // гасит удар корпусом и остатком лодыжки (0 шагов на 7 попаданий).
    // По ТЗ шар должен быть тяжёлым, чтобы без шага равновесие терялось.
    // ЗАМЕР (200k, шары 9-22 кг): 28 попаданий — 0 шагов, наклон максимум
    // 11°, таз держится 0.866 м. Приводы (бедро 3000 Н·м, колено 1200,
    // лодыжка 600 после ослабления) в разы сильнее человеческих, поэтому
    // такой шар она просто «держит». Чтобы удар реально сбивал с опоры,
    // импульс должен быть сопоставим с её массой (105 кг): 20-45 кг при
    // 6-10 м/с даёт 200-450 кг·м/с, то есть 2-4 м/с изменения скорости.
    // Подбор по замеру: 9-22 кг она держит без шага (0 шагов на 28
    // попаданий), 20-45 кг сбивает гарантированно и не спасается вообще.
    // Рабочая зона между ними: удар требует реакции, но шаг может спасти.
    public float ballMassMin = 14f;
    public float ballMassMax = 30f;

    [Tooltip("Радиус шара: масштабируется от массы (0.10 .. 0.28 м)")]
    public float ballRadiusMin = 0.22f;
    public float ballRadiusMax = 0.36f;

    public float speedMin = 5f;
    public float speedMax = 8.5f;

    [Header("Откуда летит: СФЕРА вокруг Roxy")]
    // ТЗ: разные направления в сфере вокруг неё. Берём точку на сфере
    // радиуса distance вокруг таза: азимут 0..360, возвышение от
    // elevationMin до elevationMax (ниже пола не бросаем — шар уйдёт в пол).
    public float distanceMin = 4.0f;
    public float distanceMax = 7.0f;
    public float elevationMinDeg = 2f;
    public float elevationMaxDeg = 55f;

    [Tooltip("Разброс точки прицеливания по высоте, м")]
    public float aimSpreadY = 0.25f;

    [Tooltip("Дополнительный разброс прицела, градусы")]
    public float aimSpreadDeg = 5f;

    [Tooltip("Через сколько секунд шар исчезает")]
    public float ballLifetime = 7f;

    [Header("Диагностика")]
    public int Shots { get; private set; }
    public int Hits { get; private set; }
    public float TimeSinceShot { get; private set; }
    public bool ShotPending { get; private set; }

    /// <summary>Вызывается в момент выстрела (агент по нему открывает окно спасения).</summary>
    public event System.Action OnShot;

    /// <summary>Вызывается при первом касании шара с телом Roxy.</summary>
    public event System.Action OnHit;

    readonly List<GameObject> _balls = new List<GameObject>();
    float _nextShotAt;
    bool _armed;

    void Awake()
    {
        if (target == null)
        {
            var go = GameObject.Find("ROXY_MASTER");
            if (go == null) go = GameObject.Find("ROXY_SAVE");
            if (go != null) target = go.transform;
        }
        if (aimAt == null && target != null)
        {
            foreach (var t in target.GetComponentsInChildren<Transform>(true))
                if (t.name == "Chest") { aimAt = t; break; }
        }
        _nextShotAt = firstShotDelay;
    }

    /// <summary>Сброс расписания на новый эпизод.</summary>
    public void ResetForEpisode()
    {
        _nextShotAt = firstShotDelay;
        _armed = true;
        ShotPending = false;
        TimeSinceShot = 0f;
        for (int i = _balls.Count - 1; i >= 0; i--)
            if (_balls[i] != null) Destroy(_balls[i]);
        _balls.Clear();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        TimeSinceShot += dt;

        if (ShotPending && TimeSinceShot > 0.05f) ShotPending = false;

        for (int i = _balls.Count - 1; i >= 0; i--)
            if (_balls[i] == null) _balls.RemoveAt(i);

        if (!autoFire || !_armed) return;
        if (Time.time < _nextShotAt) return;

        Fire();
        _nextShotAt = Time.time + Random.Range(minInterval, maxInterval);
    }

    /// <summary>Выстрел в текущую цель.</summary>
    public void Fire()
    {
        if (target == null) return;
        Transform aim = aimAt != null ? aimAt : target;

        // точка прицела — торс/таз с небольшим разбросом
        Vector3 aimPoint = aim.position + Vector3.up * Random.Range(-aimSpreadY, aimSpreadY);

        // ТОЧКА СТАРТА НА СФЕРЕ вокруг цели: случайный азимут по всему кругу,
        // случайное возвышение. Так удары приходят и в спину, и сбоку, и
        // сверху — политика не может выучить одно направление.
        float azimuth = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        float elev = Random.Range(elevationMinDeg, elevationMaxDeg) * Mathf.Deg2Rad;
        Vector3 onSphere = new Vector3(
            Mathf.Cos(elev) * Mathf.Cos(azimuth),
            Mathf.Sin(elev),
            Mathf.Cos(elev) * Mathf.Sin(azimuth));
        float dist = Random.Range(distanceMin, distanceMax);
        Vector3 start = aimPoint + onSphere * dist;

        Vector3 dir = (aimPoint - start).normalized;
        float spread = Random.Range(-aimSpreadDeg, aimSpreadDeg) * Mathf.Deg2Rad;
        dir = Quaternion.AngleAxis(spread, Vector3.Cross(dir, Vector3.up).normalized) * dir;

        // РАЗНЫЙ ВЕС И РАЗМЕР: масса и радиус выбираются независимо,
        // скорость обратно пропорциональна корню из массы (тяжёлый летит
        // медленнее, но бьёт сильнее — импульс сохраняется физикой).
        float mass = Random.Range(ballMassMin, ballMassMax) * impactScale;
        float t = Mathf.InverseLerp(ballMassMin, ballMassMax, mass);
        float radius = Mathf.Lerp(ballRadiusMin, ballRadiusMax, t);
        // СКОРОСТЬ НЕ МАСШТАБИРУЕМ: замер показал, что при 0.25 шар летит
        // 1.5 м/с с 4-7 м и падает на пол, не долетев — попаданий 0.
        // Курикулум только по МАССЕ: лёгкий шар долетает, но бьёт слабее.
        float speed = Mathf.Lerp(speedMax, speedMin, t) * Random.Range(0.9f, 1.1f);

        var go = new GameObject("Ball");
        go.transform.position = start;

        var col = go.AddComponent<SphereCollider>();
        col.radius = radius;
        col.material = new PhysicsMaterial("BallMat")
        {
            bounciness = 0.15f,
            dynamicFriction = 0.6f,
            staticFriction = 0.6f,
        };

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.linearDamping = 0f;
        rb.angularDamping = 0.05f;
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = dir * speed;

        var vis = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        vis.name = "BallVisual";
        Destroy(vis.GetComponent<Collider>());
        vis.transform.SetParent(go.transform, false);
        vis.transform.localScale = Vector3.one * radius * 2f;
        var mr = vis.GetComponent<Renderer>();
        if (mr != null)
        {
            var mat = new Material(Shader.Find("Standard"));
            // цвет по весу: лёгкий — жёлтый, тяжёлый — красный
            mat.color = Color.Lerp(new Color(0.95f, 0.85f, 0.2f),
                                   new Color(0.85f, 0.1f, 0.08f), t);
            mr.material = mat;
        }

        var marker = go.AddComponent<BallMarker>();
        marker.lifetime = ballLifetime;
        marker.owner = this;

        _balls.Add(go);
        Shots++;
        ShotPending = true;
        TimeSinceShot = 0f;
        LastMass = mass;
        LastSpeed = speed;
        if (OnShot != null) OnShot();

        Debug.Log($"[BALL] выстрел #{Shots}: азимут {azimuth * Mathf.Rad2Deg:F0}°, " +
                  $"возвышение {elev * Mathf.Rad2Deg:F0}°, дистанция {dist:F1} м, " +
                  $"масса {mass:F1} кг, радиус {radius:F2} м, скорость {speed:F1} м/с");
    }

    public float LastMass { get; private set; }
    public float LastSpeed { get; private set; }

    /// <summary>
    /// БЛИЖАЙШИЙ ЛЕТЯЩИЙ ШАР: позиция относительно тела и скорость.
    /// Нужно, чтобы политика видела удар ЗАРАНЕЕ (как человек видит летящий
    /// мяч) и успевала переставить ногу, а не реагировала после толчка.
    /// </summary>
    public bool NearestBall(Vector3 from, out Vector3 relPos, out Vector3 relVel, out float tti)
    {
        relPos = Vector3.zero; relVel = Vector3.zero; tti = 999f;
        float best = float.MaxValue;
        bool found = false;

        foreach (var go in _balls)
        {
            if (go == null) continue;
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) continue;
            Vector3 d = rb.position - from;
            if (d.sqrMagnitude < best)
            {
                best = d.sqrMagnitude;
                relPos = d;
                relVel = rb.linearVelocity;
                found = true;
            }
        }

        if (found)
        {
            Vector3 v = relVel;
            float speed = v.magnitude;
            tti = speed > 0.1f ? Mathf.Max(0f, -Vector3.Dot(relPos, v) / (speed * speed)) : 999f;
        }
        return found;
    }

    /// <summary>Шар коснулся тела — это и есть удар.</summary>
    public void ReportHit(GameObject ball)
    {
        Hits++;
        Debug.Log($"[BALL] попадание #{Hits}");
        if (OnHit != null) OnHit();
    }
}

/// <summary>Живёт на шаре: убирает его по таймеру и сообщает о попадании.</summary>
public class BallMarker : MonoBehaviour
{
    public float lifetime = 7f;
    public BallShooter owner;
    bool _hitReported;
    float _t;

    void Update()
    {
        _t += Time.deltaTime;
        if (_t >= lifetime) Destroy(gameObject);
    }

    void OnCollisionEnter(Collision c)
    {
        if (_hitReported || owner == null) return;
        // интересует только касание тела Roxy, а не пола/стены
        var t = c.collider.transform;
        bool isRoxy = false;
        while (t != null)
        {
            if (t.name == "ROXY_MASTER" || t.name == "ROXY_SAVE") { isRoxy = true; break; }
            t = t.parent;
        }
        if (!isRoxy) return;
        _hitReported = true;
        if (owner != null) owner.ReportHit(gameObject);
    }
}
