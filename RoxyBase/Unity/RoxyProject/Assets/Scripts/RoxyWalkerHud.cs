using UnityEngine;

/// <summary>
/// HUD ПЛАНА Б: скорость, метры, шаги и фаза. Клавиши:
///   1 / 2 / 3 — цель 0.5 / 1.0 / 1.15 м/с
///   R — перезапустить эпизод, H — скрыть панель
/// </summary>
[DefaultExecutionOrder(2000)]
public class RoxyWalkerHud : MonoBehaviour
{
    public RoxyWalkerAgent agent;
    public bool show = true;

    GUIStyle _style;
    Texture2D _bg;
    float _lastZ;
    float _meters;
    float _t;

    void Awake()
    {
        if (agent == null) agent = FindObjectOfType<RoxyWalkerAgent>();
        if (agent != null) _lastZ = agent.PelvisZ;
        _bg = new Texture2D(1, 1);
        _bg.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.72f));
        _bg.Apply();
    }

    void Update()
    {
        if (agent == null) return;

        if (Input.GetKeyDown(KeyCode.Alpha1)) { agent.targetWalkingSpeed = 0.5f; agent.randomizeSpeedEachEpisode = false; }
        if (Input.GetKeyDown(KeyCode.Alpha2)) { agent.targetWalkingSpeed = 1.0f; agent.randomizeSpeedEachEpisode = false; }
        if (Input.GetKeyDown(KeyCode.Alpha3)) { agent.targetWalkingSpeed = 1.15f; agent.randomizeSpeedEachEpisode = false; }
        if (Input.GetKeyDown(KeyCode.R)) { agent.EndEpisode(); _meters = 0f; _t = 0f; _lastZ = agent.PelvisZ; }
        if (Input.GetKeyDown(KeyCode.H)) show = !show;

        _t += Time.deltaTime;
        float z = agent.PelvisZ;
        _meters += Mathf.Max(0f, z - _lastZ);
        _lastZ = z;
    }

    void OnGUI()
    {
        if (!show || agent == null || _style == null && !InitStyle()) return;
        GUI.DrawTexture(new Rect(10, 10, 470, 242), _bg);
        float y = 18;
        foreach (var s in new[]
        {
            $"цель: {agent.TargetSpeed:F2} м/с   (1/2/3 — сменить)",
            $"скорость тела: {agent.LastAvgSpeed:F2} м/с",
            $"matchSpeed: {agent.LastMatchSpeed:F2}   lookAt: {agent.LastLookAt:F2}",
            $"пройдено: {_meters:F2} м за {_t:F1} с",
            $"таз: {agent.PelvisHeight:F3} м   падений: {agent.FallCount}",
            $"шагов: {agent.Steps(0) + agent.Steps(1)}   push-off: {agent.LastPushOff:F2}",
            $"колено: L {agent.KneeFlexDeg(0):F0}° R {agent.KneeFlexDeg(1):F0}°   " +
            $"бедро: L {agent.HipAngleDeg(0):F0}° R {agent.HipAngleDeg(1):F0}°",
            $"постановка: {agent.LastStride:F3} м   частота: {agent.LastCadence:F2}/с   " +
            $"вбок: {agent.LastLateral:F3} м",
        })
        {
            GUI.Label(new Rect(22, y, 450, 24), s, _style);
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
