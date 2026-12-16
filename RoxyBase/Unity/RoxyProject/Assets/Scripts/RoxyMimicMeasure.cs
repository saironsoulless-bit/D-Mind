using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ИЗМЕРИТЕЛЬ DEEPMIMIC — без человека прогоняет эпизоды и пишет CSV.
///
/// Заказчик: «Каждые 200k проверяй: растёт ли poseReward? Есть ли прогресс
/// в метрах?» Поэтому в отчёте на каждый эпизод: прожитое время, метры,
/// средний poseReward и три остальные компоненты, падение.
/// </summary>
[DefaultExecutionOrder(3000)]
public class RoxyMimicMeasure : MonoBehaviour
{
    public RoxyMimicAgent agent;
    public int episodes = 8;
    public float episodeSeconds = 10f;
    public bool writeReport = true;

    int _episode, _seen;
    float _t;
    float _sumPose, _sumEff, _sumVel, _sumCom;
    int _samples;
    bool _running;
    readonly List<string> _rows = new List<string>();
    float _bestMeters, _bestPose, _sumMeters;
    float _globalMinH = float.MaxValue, _globalMaxH = -float.MaxValue;
    bool _firstBegin = true;
    bool _discardFirst = true;

    void Awake() { if (agent == null) agent = FindObjectOfType<RoxyMimicAgent>(); }

    void Start()
    {
        if (agent == null) { Debug.LogError("[MMEASURE] нет агента"); enabled = false; return; }
        agent.episodeSeconds = episodeSeconds;
        agent.logTelemetry = false;
        Begin();
    }

    void Begin()
    {
        _t = 0f; _sumPose = _sumEff = _sumVel = _sumCom = 0f; _samples = 0;
        if (_firstBegin) _firstBegin = false;
        else agent.EndEpisode();
        _seen = agent.EpisodeIndex;
        _running = true;
    }

    void Update()
    {
        if (!_running) return;
        _t += Time.deltaTime;

        _sumPose += agent.LastPoseReward;
        _sumEff += agent.LastEffReward;
        _sumVel += agent.LastVelReward;
        _sumCom += agent.LastComReward;
        _samples++;

        float h = agent.PelvisHeight;
        if (h < _globalMinH) _globalMinH = h;
        if (h > _globalMaxH) _globalMaxH = h;

        if (agent.EpisodeIndex != _seen) { Record(); return; }
        if (_t >= episodeSeconds + 0.5f) Record();
    }

    void Record()
    {
        _running = false;

        // ПЕРВЫЙ эпизод отбрасываем: Academy сама перезапускает агента на
        // первом кадре, и в отчёт попадала строка длиной 0.02 с. Она занижала
        // средние и выглядела как «падение», хотя это артефакт регистрации.
        if (_discardFirst) { _discardFirst = false; Begin(); return; }

        float p = _samples > 0 ? _sumPose / _samples : 0f;
        float e = _samples > 0 ? _sumEff / _samples : 0f;
        float v = _samples > 0 ? _sumVel / _samples : 0f;
        float c = _samples > 0 ? _sumCom / _samples : 0f;
        float m = agent.Meters;

        if (m > _bestMeters) _bestMeters = m;
        if (p > _bestPose) _bestPose = p;
        _sumMeters += m;

        _rows.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0},{1:F2},{2:F2},{3:F3},{4:F3},{5:F3},{6:F3}",
            _episode, _t, m, p, e, v, c));

        Debug.Log($"[MMEASURE-ROW] эпизод {_episode}: {_t:F2} с, метров {m:F2}, " +
                  $"pose {p:F3}, eff {e:F3}, vel {v:F3}, com {c:F3}");

        _episode++;
        if (_episode >= episodes) { Finish(); return; }
        Begin();
    }

    void Finish()
    {
        float range = _globalMaxH - _globalMinH;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("episode,seconds,meters,pose,effector,velocity,com");
        foreach (var r in _rows) sb.AppendLine(r);
        sb.AppendLine();
        sb.AppendLine("# SUMMARY");
        sb.AppendLine($"# episodes={_episode} best_meters={_bestMeters:F2} " +
                      $"mean_meters={(_episode > 0 ? _sumMeters / _episode : 0f):F2} " +
                      $"best_pose={_bestPose:F3}");
        sb.AppendLine($"# pelvis range = {range:F4} m");
        sb.AppendLine($"# PHYSICS_ALIVE={(range > 0.005f)}");

        Debug.Log($"[MMEASURE] ИТОГ: метры лучший {_bestMeters:F2} / средний " +
                  $"{(_episode > 0 ? _sumMeters / _episode : 0f):F2}, " +
                  $"pose лучший {_bestPose:F3}, размах таза {range:F4} м");

        if (writeReport)
        {
            try
            {
                string root = System.IO.Path.GetFullPath(
                    System.IO.Path.Combine(Application.dataPath, ".."));
                System.IO.File.WriteAllText(
                    System.IO.Path.Combine(root, "mimic_report.csv"), sb.ToString());
                Debug.Log("[MMEASURE] отчёт: mimic_report.csv");
            }
            catch (System.Exception ex) { Debug.LogWarning($"[MMEASURE] {ex.Message}"); }
        }
        Application.Quit(0);
    }
}
