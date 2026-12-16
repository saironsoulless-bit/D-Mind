using UnityEngine;

/// <summary>
/// ДЕМО «БЕССОЗНАТЕЛЬНЫЙ РЭГДОЛЛ»: показать, что без управления она падает.
///
/// Заказчик: «покажи как падает бессознательный ragdoll или просто не держит
/// стойку». Человек без сознания — это тело без мышечного тонуса: суставы
/// свободны, и оно складывается. Здесь это два режима:
///
///   1 (по умолчанию при старте) — ВСЕ МЫШЦЫ РАССЛАБЛЕНЫ: приводы выключены
///      полностью (spring = damper = force = 0). Это и есть бессознательный
///      рэгдолл: она обязана упасть.
///   2 — тонус мышц включён, но управление нулевое (сеть «выключена»):
///      тело держится на пассивной жёсткости мышц. Это НЕ управление:
///      так человек не стоит, так держится труп на верёвках — и при
///      полноценной коллизии левая/правая он тоже со временем падает.
///
/// Клавиши: 1 — расслабить (рэгдолл), 2 — тонус, R — перезапуск, H — панель.
/// </summary>
[DefaultExecutionOrder(2000)]
public class RoxyRagdollDemo : MonoBehaviour
{
    public RoxyStanceAgent agent;
    public RagdollRig rig;
    public RoxyMuscles muscles;
    public bool show = true;

    [Tooltip("Стартовать сразу как бессознательный рэгдолл")]
    public bool startRelaxed = true;

    GUIStyle _style;
    Texture2D _bg;
    bool _relaxed;
    float _t;
    int _flips;
    bool _prevL, _prevR;
    float _maxTilt;

    void Awake()
    {
        if (agent == null) agent = FindObjectOfType<RoxyStanceAgent>();
        if (rig == null) rig = FindObjectOfType<RagdollRig>();
        if (muscles == null) muscles = FindObjectOfType<RoxyMuscles>();
        _bg = new Texture2D(1, 1);
        _bg.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.75f));
        _bg.Apply();
    }

    void Start()
    {
        if (agent != null) agent.ballsEnabled = false;
        var shooter = FindObjectOfType<BallShooter>();
        if (shooter != null) shooter.autoFire = false;
        if (startRelaxed) Relax(); else Tonus();
        ResetCounters();
    }

    void Relax()
    {
        if (muscles == null) return;
        muscles.RelaxAll();
        _relaxed = true;
    }

    void Tonus()
    {
        if (muscles == null) return;
        muscles.RestoreAll();
        _relaxed = false;
    }

    void ResetCounters()
    {
        _t = 0f; _flips = 0; _maxTilt = 0f;
        if (agent != null)
        {
            _prevL = agent.FootContact(0);
            _prevR = agent.FootContact(1);
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.H)) show = !show;
        if (Input.GetKeyDown(KeyCode.R))
        {
            if (agent != null) agent.EndEpisode();
            ResetCounters();
        }
        if (Input.GetKeyDown(KeyCode.Alpha1)) { Relax(); ResetCounters(); }
        if (Input.GetKeyDown(KeyCode.Alpha2)) { Tonus(); ResetCounters(); }

        // в режиме рэгдолла держим приводы выключенными каждый кадр:
        // OnEpisodeBegin сбрасывает мышцы в тонус
        if (_relaxed && muscles != null) muscles.RelaxAll();

        if (agent == null) return;
        _t += Time.deltaTime;
        if (agent.TiltDeg > _maxTilt) _maxTilt = agent.TiltDeg;
        if (agent.FootContact(0) != _prevL) { _flips++; _prevL = agent.FootContact(0); }
        if (agent.FootContact(1) != _prevR) { _flips++; _prevR = agent.FootContact(1); }
    }

    void OnGUI()
    {
        if (!show || _style == null && !InitStyle()) return;
        GUI.DrawTexture(new Rect(10, 10, 560, 196), _bg);
        float y = 18;
        string mode = _relaxed ? "БЕССОЗНАТЕЛЬНЫЙ РЭГДОЛЛ (мышцы расслаблены)" : "ТОНУС МЫШЦ (управления нет)";
        foreach (var s in new[]
        {
            $"режим: {mode}",
            "1 — расслабить все мышцы (рэгдолл), 2 — тонус, R — заново, H — панель",
            $"таз: {agent.PelvisHeight:F3} м   наклон: {agent.TiltDeg:F1}°   макс. наклон: {_maxTilt:F1}°",
            $"стопы: L {(agent.FootContact(0) ? "на полу" : "в воздухе")}  R {(agent.FootContact(1) ? "на полу" : "в воздухе")}   отрывов: {_flips}",
            $"время: {_t:F1} с   приводы: {(_relaxed ? "ВЫКЛЮЧЕНЫ" : "включены")}",
        })
        {
            GUI.Label(new Rect(22, y, 540, 24), s, _style);
            y += 28;
        }
    }

    bool InitStyle()
    {
        _style = new GUIStyle(GUI.skin.label) { fontSize = 15 };
        _style.normal.textColor = Color.white;
        return true;
    }
}
