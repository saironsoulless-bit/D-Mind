using System.Text;
using UnityEngine;

/// <summary>
/// ОТЧЁТ ПО ЧЕКПОИНТУ — что делает обученная Roxy.
///
/// Главные вопросы заказчика:
///   • «если она просто стоит как статуя — PPO нашёл локальный минимум»;
///   • «растёт ли время до падения».
///
/// Поэтому пишем: прожитое время, пройденный путь, амплитуду коленей,
/// высоту таза и вердикт СТАТУЯ / ИДЁТ / ПАДАЕТ.
/// </summary>
public class RoxyCheckpointReport : MonoBehaviour
{
    public float seconds = 8f;
    public string ckptName = "";

    RoxyAgent _agent;
    float _t;
    Vector3 _start;
    float _maxTravel;
    float _minKneeAmp;
    float _maxKneeAmp;
    float _minHeight = 99f;
    float _maxHeight = -99f;
    bool _done;
    readonly StringBuilder _csv = new StringBuilder();
    float _maxFwd;
    float _maxComErr;
    float _sumFwd;
    int _nFwd;
    float _maxFwdUpright;
    float _sfwd => _nFwd > 0 ? _sumFwd / _nFwd : 0f;

    void Start()
    {
        _agent = GetComponent<RoxyAgent>();
        _start = transform.position;
        _csv.AppendLine("t,pelvisY,comErr,kneeAmp,forwardSpeed,travel");
    }

    void Update()
    {
        if (_done || _agent == null) return;

        _t += Time.deltaTime;
        float h = _agent.PelvisHeight();
        if (h < _minHeight) _minHeight = h;
        if (h > _maxHeight) _maxHeight = h;

        float travel = Vector3.Distance(_start, transform.position);
        if (travel > _maxTravel) _maxTravel = travel;

        // амплитуда колена — как в критерии ТЗ (>10°)
        var knee = FindBone("Left Knee");
        float amp = knee != null ? Vector3.Angle(knee.up, Vector3.up) : 0f;
        if (amp < _minKneeAmp) _minKneeAmp = amp;
        if (amp > _maxKneeAmp) _maxKneeAmp = amp;

        var hips = _agent.rig != null ? _agent.rig.pelvis : null;
        var rb = hips != null ? hips.GetComponent<Rigidbody>() : null;
        float fwd = rb != null ? Vector3.Dot(rb.linearVelocity, Vector3.forward) : 0f;
        if (Mathf.Abs(fwd) > Mathf.Abs(_maxFwd)) _maxFwd = fwd;
        // СРЕДНЯЯ скорость, а не максимум: максимум ловит момент падения.
        _sumFwd += fwd;
        _nFwd++;
        if (h > 0.7f && Mathf.Abs(fwd) > Mathf.Abs(_maxFwdUpright)) _maxFwdUpright = fwd;

        _csv.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0:F3},{1:F3},{2:F3},{3:F2},{4:F3},{5:F3}",
            _t, h, (_agent.balance != null ? _agent.balance.comError : 0f),
            amp, fwd, travel));

        float ce = _agent.balance != null ? _agent.balance.comError : 0f;
        if (ce > _maxComErr) _maxComErr = ce;

        if (_t >= seconds) Finish();
    }

    Transform FindBone(string n)
    {
        if (_agent == null || _agent.rig == null || _agent.rig.bones == null) return null;
        foreach (var b in _agent.rig.bones) if (b != null && b.name == n) return b;
        return null;
    }

    void Finish()
    {
        _done = true;
        float kneeRange = _maxKneeAmp - _minKneeAmp;

        // РАЗЛИЧАТЬ ТРИ РАЗНЫХ СОСТОЯНИЯ, а не путать их.
        // ЗАМЕР: в плеере кукла стояла ровно, таз не менялся (0.867),
        // скорость 0. Причина была не в политике, а в том, что физику
        // никто не шагал (SimulationMode.Script). Поэтому:
        //   • высота таза НЕ МЕНЯЕТСЯ вовсе  -> ФИЗИКА НЕ ИДЁТ (баг)
        //   • высота падает, но не идёт      -> ПАДАЕТ
        //   • стабильна, но скорость 0       -> СТАТУЯ (политика)
        // РАЗЛИЧАТЬ СОСТОЯНИЯ ЧЕСТНО.
        // ЗАМЕР (первая версия этого отчёта): вердикт «ИДЁТ» оказался
        // ЛОЖЬЮ. Таз шёл 0.96 -> 0.33 — то есть кукла ПАДАЛА, а максимум
        // скорости вперёд 1.85 м/с был скоростью ПАДЕНИЯ, а не шага.
        // Поэтому «идёт» больше не выводится из максимальной скорости:
        // нужны и устойчивость (таз), и реальное смещение.
        bool physicsFrozen = Mathf.Abs(_maxHeight - _minHeight) < 0.002f && _maxComErr < 0.002f;
        bool fellDuringRun = _minHeight < 0.55f;
        float heightDrop = _maxHeight - _minHeight;

        string verdict;
        if (physicsFrozen) verdict = "ФИЗИКА НЕ ИДЁТ (проверь simulationMode)";
        else if (fellDuringRun && _maxTravel < 0.3f) verdict = "ПАДАЕТ (скорость = скорость падения)";
        else if (fellDuringRun && _maxTravel >= 0.3f) verdict = "ПАДАЕТ, но смещается";
        else if (_maxTravel < 0.05f && Mathf.Abs(_sfwd) < 0.15f) verdict = "СТАТУЯ (политика)";
        else if (_sfwd > 0.4f) verdict = "ИДЁТ";
        else verdict = "ШЕВЕЛИТСЯ, не идёт";

        var sb = new StringBuilder();
        sb.AppendLine($"# ЧЕКПОИНТ {ckptName}");
        sb.AppendLine($"прожито: {_t:F2} с");
        sb.AppendLine($"пройдено: {_maxTravel:F2} м");
        sb.AppendLine($"макс. скорость вперёд: {_maxFwd:F2} м/с");
        sb.AppendLine($"СРЕДНЯЯ скорость вперёд: {_sfwd:F2} м/с (это и есть «идёт ли»)");
        sb.AppendLine($"макс. скорость пока таз выше 0.7 м: {_maxFwdUpright:F2} м/с");
        sb.AppendLine($"высота таза: {_minHeight:F2} .. {_maxHeight:F2} м (размах {_maxHeight - _minHeight:F4})");
        sb.AppendLine($"ошибка ЦМ макс: {_maxComErr:F4} м");
        sb.AppendLine($"амплитуда колена: {kneeRange:F1}° (критерий ТЗ: >10°)");
        sb.AppendLine($"режим физики в конце: {Physics.simulationMode}");
        sb.AppendLine($"ВЕРДИКТ: {verdict}");

        System.IO.Directory.CreateDirectory(@"C:\SAIRON\Roxy\Docs");
        System.IO.File.AppendAllText(@"C:\SAIRON\Roxy\Docs\checkpoint_results.log", sb.ToString() + "\n");
        System.IO.File.WriteAllText($@"C:\SAIRON\Roxy\Docs\checkpoint_{ckptName}.csv", _csv.ToString());
        Debug.Log($"[CKPT] {verdict}  прошла {_maxTravel:F2} м, колено {kneeRange:F1}°, " +
                  $"скорость {_maxFwd:F2} м/с, таз {_minHeight:F2}..{_maxHeight:F2}");

        Application.Quit(0);
    }

    void OnApplicationQuit() { if (!_done) Finish(); }
}
