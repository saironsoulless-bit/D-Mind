using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ИЗМЕРИТЕЛЬ AMP: метры, падения и ВИБРАЦИЯ (jitter) за эпизод.
/// Тот же формат отчёта, что у Walker, чтобы сравнение было прямым.
/// </summary>
[DefaultExecutionOrder(3000)]
public class RoxyAmpMeasure : MonoBehaviour
{
    public RoxyAmpAgent agent;
    public int episodes = 8;
    public float episodeSeconds = 15f;
    public bool writeReport = true;

    int _episode, _seen;
    float _t, _startZ, _maxZ;
    float _sumSpeed, _sumJitter, _sumStyle;
    int _samples;
    bool _running, _firstBegin = true, _discardFirst = true;

    readonly List<string> _rows = new List<string>();
    float _bestMeters, _sumMeters, _sumSurvive;
    int _falls;
    float _sumJitterEp; int _jitterEpCount;
    float _globalMinH = float.MaxValue, _globalMaxH = -float.MaxValue;

    void Awake() { if (agent == null) agent = FindObjectOfType<RoxyAmpAgent>(); }

    void Start()
    {
        if (agent == null) { Debug.LogError("[AMEASURE] нет агента"); enabled = false; return; }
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
                Debug.Log($"[AMEASURE] fixed target speed {v:F2}");
            }
        }

        Begin();
    }

    void Begin()
    {
        _t = 0f; _sumSpeed = 0f; _sumJitter = 0f; _sumStyle = 0f; _samples = 0;
        _startZ = agent.PelvisZ;
        _maxZ = _startZ;
        if (_firstBegin) _firstBegin = false;
        else agent.EndEpisode();
        _seen = agent.Episodes;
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

        _sumSpeed += agent.LastAvgSpeed;
        _sumJitter += Mathf.Sqrt(agent.LastActionRate);
        _sumStyle += agent.LastStyle;
        _samples++;

        if (agent.Episodes != _seen) { Record(); return; }
        if (_t >= episodeSeconds + 0.5f) Record();
    }

    void Record()
    {
        _running = false;
        if (_discardFirst) { _discardFirst = false; Begin(); return; }

        float meters = Mathf.Max(0f, _maxZ - _startZ);
        float meanSpeed = _samples > 0 ? _sumSpeed / _samples : 0f;
        float jitter = _samples > 0 ? _sumJitter / _samples : 0f;
        float style = _samples > 0 ? _sumStyle / _samples : 0f;

        if (meters > _bestMeters) _bestMeters = meters;
        _sumMeters += meters;
        _sumSurvive += _t;
        if (_t < episodeSeconds - 0.5f) _falls++;
        _sumJitterEp += jitter; _jitterEpCount++;

        _rows.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0},{1:F2},{2:F2},{3:F3},{4:F1},{5:F4},{6:F3}",
            _episode, _t, meters, meanSpeed, agent.TargetSpeed, jitter, style));

        Debug.Log($"[AMEASURE-ROW] эпизод {_episode}: {_t:F2} с, метров {meters:F2}, " +
                  $"скорость {meanSpeed:F2}, вибрация {jitter:F4}, стиль {style:F2}");

        _episode++;
        if (_episode >= episodes) { Finish(); return; }
        Begin();
    }

    void Finish()
    {
        float range = _globalMaxH - _globalMinH;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("episode,seconds,meters,meanSpeed,targetSpeed,jitter,style");
        foreach (var r in _rows) sb.AppendLine(r);
        sb.AppendLine();
        sb.AppendLine("# SUMMARY");
        sb.AppendLine($"# episodes={_episode} best_meters={_bestMeters:F2} " +
                      $"mean_meters={(_episode > 0 ? _sumMeters / _episode : 0f):F2} " +
                      $"mean_survival={(_episode > 0 ? _sumSurvive / _episode : 0f):F2}s falls={_falls}");
        sb.AppendLine($"# mean_jitter={(_jitterEpCount > 0 ? _sumJitterEp / _jitterEpCount : 0f):F4}");
        sb.AppendLine($"# pelvis range = {range:F4} m");
        sb.AppendLine($"# PHYSICS_ALIVE={(range > 0.005f)}");
        sb.AppendLine($"# WALKS={(_bestMeters >= 1.0f)}");

        Debug.Log($"[AMEASURE] ИТОГ: метры лучший {_bestMeters:F2} / средний " +
                  $"{(_episode > 0 ? _sumMeters / _episode : 0f):F2}, " +
                  $"падений {_falls}/{_episode}, " +
                  $"вибрация {(_jitterEpCount > 0 ? _sumJitterEp / _jitterEpCount : 0f):F4}, " +
                  $"ХОДИТ={(_bestMeters >= 1.0f)}");

        if (writeReport)
        {
            try
            {
                string root = System.IO.Path.GetFullPath(
                    System.IO.Path.Combine(Application.dataPath, ".."));
                System.IO.File.WriteAllText(
                    System.IO.Path.Combine(root, "amp_report.csv"), sb.ToString());
                Debug.Log("[AMEASURE] отчёт: amp_report.csv");
            }
            catch (System.Exception ex) { Debug.LogWarning($"[AMEASURE] {ex.Message}"); }
        }
        Application.Quit(0);
    }
}
