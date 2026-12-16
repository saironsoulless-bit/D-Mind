using UnityEngine;

/// <summary>
/// HUD COMMAND-BASED: видно режим (Stand/Rescue/Walk/WalkHit), команду
/// скорости, спасения и ходьбу. Клавиши 1/2/3 — переключить режим вручную,
/// B — бросить шар, R — новый эпизод, H — спрятать панель.
/// </summary>
[DefaultExecutionOrder(2000)]
public class RoxyCmdHud : MonoBehaviour
{
    public RoxyCommandAgent agent;
    public BallShooter shooter;
    public bool show = true;

    GUIStyle _style;
    Texture2D _bg;

    void Awake()
    {
        if (agent == null) agent = FindObjectOfType<RoxyCommandAgent>();
        if (shooter == null) shooter = FindObjectOfType<BallShooter>();
        _bg = new Texture2D(1, 1);
        _bg.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.72f));
        _bg.Apply();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.H)) show = !show;
        if (Input.GetKeyDown(KeyCode.R) && agent != null) agent.EndEpisode();
        if (Input.GetKeyDown(KeyCode.B) && shooter != null) shooter.Fire();

        var c = agent != null ? agent.commands : null;
        if (c != null)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) { c.mode = RoxyCommands.Mode.Stand; c.desiredSpeed = 0f; c.ballsEnabled = false; if (shooter != null) shooter.autoFire = false; }
            if (Input.GetKeyDown(KeyCode.Alpha2)) { c.mode = RoxyCommands.Mode.Rescue; c.desiredSpeed = 0f; c.ballsEnabled = true; if (shooter != null) shooter.autoFire = true; }
            if (Input.GetKeyDown(KeyCode.Alpha3)) { c.mode = RoxyCommands.Mode.Walk; c.desiredSpeed = 0.5f; c.ballsEnabled = false; if (shooter != null) shooter.autoFire = false; }
        }
    }

    void OnGUI()
    {
        if (!show || agent == null || _style == null && !InitStyle()) return;
        GUI.DrawTexture(new Rect(10, 10, 500, 196), _bg);
        float y = 18;
        string[] names = { "Stand", "Rescue", "Walk", "WalkHit" };
        string modeName = agent.ModeCode >= 0 && agent.ModeCode < 4 ? names[agent.ModeCode] : "?";
        foreach (var s in new[]
        {
            $"режим: {modeName} (1/2/3)   команда скорости: {agent.CurrentSpeed:F2} м/с",
            $"таз {agent.PelvisHeight:F3} м   наклон {agent.TiltDeg:F1}°   метров {agent.Meters:F2}",
            $"ударов {agent.HitsThisEpisode}   шагов-спасений {agent.RescueSteps}   возвратов {agent.Recoveries}",
            $"стопы: L {(agent.FootDown(0) ? "на полу" : "в воздухе")}  R {(agent.FootDown(1) ? "на полу" : "в воздухе")}",
            $"бедро L {agent.HipAngleDeg(0):F0}° R {agent.HipAngleDeg(1):F0}°   " +
            $"колено L {agent.KneeFlexDeg(0):F0}° R {agent.KneeFlexDeg(1):F0}°",
            $"шар: {(shooter != null ? $"{shooter.LastMass:F1} кг" : "-")}   (B — бросить)",
        })
        {
            GUI.Label(new Rect(22, y, 480, 24), s, _style);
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
