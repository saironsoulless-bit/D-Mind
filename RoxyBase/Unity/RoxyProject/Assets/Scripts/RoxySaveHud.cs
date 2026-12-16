using UnityEngine;

/// <summary>
/// HUD ЭТАПА «СПАСАТЕЛЬНЫЙ ШАГ»: видно, что в неё летят шары, что она
/// шагает и что возвращается в стойку.
/// </summary>
[DefaultExecutionOrder(2000)]
public class RoxySaveHud : MonoBehaviour
{
    public RoxySaveAgent agent;
    public BallShooter shooter;
    public bool show = true;

    GUIStyle _style;
    Texture2D _bg;

    void Awake()
    {
        if (agent == null) agent = FindObjectOfType<RoxySaveAgent>();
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
    }

    void OnGUI()
    {
        if (!show || agent == null || _style == null && !InitStyle()) return;
        GUI.DrawTexture(new Rect(10, 10, 470, 190), _bg);
        float y = 18;
        foreach (var s in new[]
        {
            $"эпизод: {agent.EpisodeIndex}   падений: {agent.FallCount}   успехов: {agent.SuccessCount}",
            $"таз: {agent.PelvisHeight:F3} м   наклон: {agent.TiltDeg:F1}°",
            $"ударов: {agent.HitsThisEpisode}   шагов-спасений: {agent.RescueSteps}   возвратов: {agent.Recoveries}",
            $"стопы: L {(agent.LeftFootDown ? "на полу" : "в воздухе")}  " +
            $"R {(agent.RightFootDown ? "на полу" : "в воздухе")}",
            $"бедро: L {agent.HipAngleDeg(0):F0}° R {agent.HipAngleDeg(1):F0}°   " +
            $"колено: L {agent.KneeFlexDeg(0):F0}° R {agent.KneeFlexDeg(1):F0}°",
            $"шар: {(shooter != null ? $"{shooter.LastMass:F1} кг, {shooter.LastSpeed:F1} м/с" : "-")}   " +
            $"(B — бросить шар вручную)",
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
