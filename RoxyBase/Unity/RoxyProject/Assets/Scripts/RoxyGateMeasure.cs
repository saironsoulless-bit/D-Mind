using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ИЗМЕРИТЕЛЬ ГЕЙТА — прогоняет эпизоды БЕЗ человека и отвечает
/// на единственный вопрос шага 1: держит ли она стойку N секунд.
///
/// КАК ЗАМЕР УЗНАЁТ О КОНЦЕ ЭПИЗОДА: по счётчику EpisodeIndex самого агента.
/// Первая версия пробовала сравнивать внутреннее время — это ненадёжно:
/// агент сбрасывает его в OnEpisodeBegin, и сравнение путалось с кадром.
/// Номер эпизода меняет только агент, поэтому он однозначен.
/// </summary>
[DefaultExecutionOrder(3000)]
public class RoxyGateMeasure : MonoBehaviour
{
    public RoxyGateAgent agent;

    [Tooltip("Сколько эпизодов прогнать")]
    public int episodes = 8;

    [Tooltip("Максимальная длительность эпизода, с")]
    public float episodeSeconds = 15f;

    [Tooltip("Порог успеха, с")]
    public float targetHold = 10f;

    public bool writeReport = true;

    int _episode;
    int _seenIndex;
    float _t;
    float _sumH, _sumTilt, _minH, _maxH;
    int _hSamples;
    bool _running;

    readonly List<string> _rows = new List<string>();
    float _bestHold;
    int _passed;
    float _globalMin = float.MaxValue, _globalMax = -float.MaxValue;

    void Awake()
    {
        if (agent == null) agent = FindObjectOfType<RoxyGateAgent>();
    }

    void Start()
    {
        if (agent == null) { Debug.LogError("[GMEASURE] нет агента"); enabled = false; return; }
        agent.episodeSeconds = episodeSeconds;
        agent.logTelemetry = false;
        Begin();
    }

    void Begin()
    {
        _t = 0f; _sumH = 0f; _sumTilt = 0f;
        _minH = float.MaxValue; _maxH = 0f; _hSamples = 0;

        // ПЕРВЫЙ вызов EndEpisode НЕ делаем: агент уже начал эпизод сам,
        // а лишний EndEpisode создавал «пустой» эпизод длиной 0.02 с,
        // который попадал в отчёт и занижал статистику.
        if (_firstBegin) _firstBegin = false;
        else agent.EndEpisode();

        _seenIndex = agent.EpisodeIndex;
        _running = true;
    }

    bool _firstBegin = true;

    void Update()
    {
        if (!_running) return;

        float dt = Time.deltaTime;
        _t += dt;

        float h = agent.PelvisHeight;
        float tilt = agent.TiltDeg;
        _sumH += h; _sumTilt += tilt; _hSamples++;
        if (h < _minH) _minH = h;
        if (h > _maxH) _maxH = h;
        if (h < _globalMin) _globalMin = h;
        if (h > _globalMax) _globalMax = h;

        // агент завершил эпизод сам (падение/наклон/просадка) — сменился номер
        if (agent.EpisodeIndex != _seenIndex)
        {
            Record();
            return;
        }
        if (_t >= episodeSeconds + 0.5f) Record();   // страховка
    }

    void Record()
    {
        _running = false;
        float meanH = _hSamples > 0 ? _sumH / _hSamples : 0f;
        float meanTilt = _hSamples > 0 ? _sumTilt / _hSamples : 0f;
        bool passed = _t >= targetHold;

        if (_t > _bestHold) _bestHold = _t;
        if (passed) _passed++;

        _rows.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0},{1:F2},{2},{3:F3},{4:F2},{5:F3},{6:F3}",
            _episode, _t, passed ? 1 : 0, meanH, meanTilt, _minH, _maxH));

        Debug.Log($"[GMEASURE-ROW] эпизод {_episode}: прожила {_t:F2} с, " +
                  $"высота {meanH:F3}, наклон {meanTilt:F1}°, " +
                  $"{(passed ? "ГЕЙТ ПРОЙДЕН" : "НЕ ДОТЯНУЛА")}");

        _episode++;
        if (_episode >= episodes) { Finish(); return; }
        Begin();
    }

    void Finish()
    {
        float range = _globalMax - _globalMin;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("episode,seconds,passed,meanHeight,meanTilt,minH,maxH");
        foreach (var r in _rows) sb.AppendLine(r);
        sb.AppendLine();
        sb.AppendLine("# SUMMARY");
        sb.AppendLine($"# episodes={_episode} target_hold={targetHold:F0}s " +
                      $"best_hold={_bestHold:F2}s passed={_passed}/{_episode}");
        sb.AppendLine($"# pelvis range = {range:F4} m (min {_globalMin:F3}, max {_globalMax:F3})");
        sb.AppendLine($"# PHYSICS_ALIVE={(range > 0.005f)}");
        sb.AppendLine($"# GATE_PASSED={(_bestHold >= targetHold)}");

        Debug.Log($"[GMEASURE] ИТОГ: лучший холд {_bestHold:F2} с из {targetHold:F0} с, " +
                  $"прошли {_passed}/{_episode}, размах таза {range:F4} м, " +
                  $"физика жива={(range > 0.005f)}, ГЕЙТ={( _bestHold >= targetHold ? "ПРОЙДЕН" : "НЕ ПРОЙДЕН")}");

        if (writeReport)
        {
            try
            {
                string root = System.IO.Path.GetFullPath(
                    System.IO.Path.Combine(Application.dataPath, ".."));
                string p = System.IO.Path.Combine(root, "gate_report.csv");
                System.IO.File.WriteAllText(p, sb.ToString());
                Debug.Log($"[GMEASURE] отчёт: {p}");
            }
            catch (System.Exception e) { Debug.LogWarning($"[GMEASURE] отчёт не записан: {e.Message}"); }
        }

        Application.Quit(0);
    }
}
