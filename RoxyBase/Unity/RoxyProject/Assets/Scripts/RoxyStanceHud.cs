using UnityEngine;

/// <summary>
/// HUD «ЧИСТАЯ СТОЙКА»: режим один — стоять. Видно высоту таза, наклон,
/// удары и (главное для проверки заказчика) НЕ ДВИГАЮТСЯ ЛИ СТОПЫ.
/// Клавиши: B — бросить шар, R — новый эпизод, H — спрятать панель.
/// </summary>
[DefaultExecutionOrder(2000)]
public class RoxyStanceHud : MonoBehaviour
{
    public RoxyStanceAgent agent;
    public BallShooter shooter;
    public bool show = true;

    GUIStyle _style;
    Texture2D _bg;
    Vector3 _prevL, _prevR;
    float _path;
    int _flips;
    bool _prevDownL, _prevDownR;

    // ТРЕМОР: реверсы углов + скорость пути стоп. Требование заказчика:
    // «если она стоит и дрожит или дёргается — переучивать». Поэтому
    // показатель выведен в панель и считается тем же способом, что в замере.
    float[] _pj = new float[6];
    float[] _pd = new float[6];
    int _rev;
    float _t, _footRate, _revRate;
    bool _haveJ;

    void Awake()
    {
        if (agent == null) agent = FindObjectOfType<RoxyStanceAgent>();
        if (shooter == null) shooter = FindObjectOfType<BallShooter>();
        _bg = new Texture2D(1, 1);
        _bg.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.75f));
        _bg.Apply();
        if (agent != null)
        {
            _prevL = agent.FootPos(0); _prevR = agent.FootPos(1);
            _prevDownL = agent.FootDown(0); _prevDownR = agent.FootDown(1);
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.H)) show = !show;
        if (Input.GetKeyDown(KeyCode.R) && agent != null)
        {
            agent.EndEpisode(); _path = 0f; _flips = 0;
        }
        if (Input.GetKeyDown(KeyCode.B) && shooter != null) shooter.Fire();
        if (Input.GetKeyDown(KeyCode.F) && shooter != null) shooter.autoFire = !shooter.autoFire;
        // 1 — полная сила лодыжки, 2 — 40%. Проверка гипотезы: стойка
        // обучена под полную силу, и ослабление сбивает её с толку.
        // ПЛЕЕР (RAN 22): 1 — «смирно» (REF_A), 2 — IDLE-лево, 3 — IDLE-право, 0 — случайно.
        // ВАЖНО: смена команды НЕ сбрасывает эпизод/физику/цели — только канал команды
        // в наблюдениях (SetCommand). Переход отрабатывает сама политика.
        if (agent != null)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) agent.SetCommand(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) agent.SetCommand(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) agent.SetCommand(2);
            if (Input.GetKeyDown(KeyCode.Alpha0)) agent.SetCommand(-1);
        }
        // сила лодыжки — на 3 / 4 (в этом плеере не нужна, оставлена для других)
        if (Input.GetKeyDown(KeyCode.Alpha3)) agent.muscles.ankleForceScale = 1.0f;
        if (Input.GetKeyDown(KeyCode.Alpha4)) agent.muscles.ankleForceScale = 0.4f;

        if (agent != null)
        {
            Vector3 l = agent.FootPos(0), r = agent.FootPos(1);
            Vector3 dl = l - _prevL; dl.y = 0f;
            Vector3 dr = r - _prevR; dr.y = 0f;
            _path += dl.magnitude + dr.magnitude;
            _prevL = l; _prevR = r;
            if (agent.FootDown(0) != _prevDownL) _flips++;
            if (agent.FootDown(1) != _prevDownR) _flips++;
            _prevDownL = agent.FootDown(0); _prevDownR = agent.FootDown(1);

            float[] j = new float[6];
            j[0] = agent.HipAngleDeg(0); j[1] = agent.KneeFlexDeg(0); j[2] = agent.FootLift(0) * 100f;
            j[3] = agent.HipAngleDeg(1); j[4] = agent.KneeFlexDeg(1); j[5] = agent.FootLift(1) * 100f;
            if (_haveJ)
                for (int i = 0; i < 6; i++)
                {
                    float d = j[i] - _pj[i];
                    if (Mathf.Abs(d) > 0.02f && Mathf.Abs(_pd[i]) > 0.02f &&
                        Mathf.Sign(d) != Mathf.Sign(_pd[i])) _rev++;
                    _pd[i] = d;
                }
            for (int i = 0; i < 6; i++) _pj[i] = j[i];
            _haveJ = true;

            _t += Time.deltaTime;
            if (_t > 0.5f) { _footRate = _path / _t; _revRate = _rev / _t; }
        }
    }

    void OnGUI()
    {
        if (!show || agent == null || _style == null && !InitStyle()) return;
        GUI.DrawTexture(new Rect(10, 10, 520, 198), _bg);
        float y = 18;
        foreach (var s in new[]
        {
            $"таз {agent.PelvisHeight:F3} м (стойка {agent.StandHeight:F3})   наклон {agent.TiltDeg:F1}°",
            $"эпизод {agent.EpisodeIndex}: падений {agent.FallCount}, успехов {agent.SuccessCount}",
            $"ударов в эпизоде: {agent.HitsThisEpisode}   " +
            $"шар: {(shooter != null ? $"{shooter.LastMass:F1} кг, {shooter.LastSpeed:F1} м/с" : "-")}",
            $"ПУТЬ СТОП: {_path:F3} м   переключений контакта: {_flips}   " +
            $"(стоит = 0.00 м / 0; семенит = растёт)",
            $"стопы: L {(agent.FootDown(0) ? "на полу" : "в воздухе")}  R {(agent.FootDown(1) ? "на полу" : "в воздухе")}",
            $"ТРЕМОР: путь стоп {_footRate:F3} м/с, реверсов {_revRate:F1}/с, " +
            $"скольжение {agent.LastSlip:F3} м/с, резкость {agent.LastActionRate:F3}, " +
            $"величина действий {agent.LastActionErg:F3}, подошвы {agent.LastSoleSep:F3} м, поза {agent.LastPoseErr:F3} " +
            $"{(agent.FootDown(0) && agent.FootDown(1) ? "" : "(одна стопа в воздухе — это уже шаг)")}",
            $"лодыжка {(agent.muscles != null ? agent.muscles.ankleForceScale * 100f : 0f):F0}% силы (1/2)   " +
            $"шары {(shooter != null && shooter.autoFire ? "ЛЕТЯТ" : "выкл")} (F)   B — бросить, R — эпизод",
        })
        {
            GUI.Label(new Rect(22, y, 500, 24), s, _style);
            y += 26;
        }
    }

    bool InitStyle()
    {
        _style = new GUIStyle(GUI.skin.label) { fontSize = 15 };
        _style.normal.textColor = Color.white;
        return true;
    }
}
