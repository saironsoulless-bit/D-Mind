using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// ИНФЕРЕНС BC-СЕТИ ПРЯМО В C# (без ONNX).
///
/// ЗАЧЕМ. Сверка показала: ONNX-экспорт ML-Agents расходится с чекпоинтом
/// (сеть в движке давала 5–9° ошибки при точных весах). Чтобы исключить
/// весь класс ошибок экспорта, сеть считается здесь по той же формуле, что
/// в чекпоинте: 84 -> 128 (swish) -> 128 (swish) -> 20 (linear),
/// act = clip(mu, -3, 3) / 3. Веса — из Docs/bc_weights.txt (выгрузка из .pt).
/// </summary>
public class RoxyBcPolicy : MonoBehaviour
{
    public string weightsPath = @"C:\SAIRON\RoxyBase\Docs\bc_weights.txt";
    public float outputScale = 1f;   // 1 = как в ONNX (clip/3)

    int _obs, _hid, _act;
    float[] _mean, _var, _W1, _B1, _W2, _B2, _WM, _BM;
    float[] _h1, _h2, _mu;
    bool _ready;

    public bool Ready { get { if (!_ready) Load(); return _ready; } }

    void Awake() { Load(); }

    public void Load()
    {
        if (_ready) return;
        if (!File.Exists(weightsPath))
        {
            Debug.LogError($"[BC] нет файла весов: {weightsPath}");
            return;
        }
        var lines = new List<string>();
        foreach (var l in File.ReadAllLines(weightsPath))
            if (!l.StartsWith("#") && l.Trim().Length > 0) lines.Add(l.Trim());

        int li = 0;
        _obs = int.Parse(lines[li++].Split(' ')[1]);
        _hid = int.Parse(lines[li++].Split(' ')[1]);
        _act = int.Parse(lines[li++].Split(' ')[1]);

        _mean = Read1(lines, ref li);
        _var = Read1(lines, ref li);
        _W1 = Read2(lines, ref li, _hid, _obs);
        _B1 = Read1(lines, ref li);
        _W2 = Read2(lines, ref li, _hid, _hid);
        _B2 = Read1(lines, ref li);
        _WM = Read2(lines, ref li, _act, _hid);
        _BM = Read1(lines, ref li);

        _h1 = new float[_hid];
        _h2 = new float[_hid];
        _mu = new float[_act];
        _ready = true;
        Debug.Log($"[BC] веса загружены: {_obs} -> {_hid} -> {_hid} -> {_act}");
    }

    static float[] Read1(List<string> lines, ref int li)
    {
        var parts = lines[li++].Split(' ');
        int n = int.Parse(parts[1]);
        var res = new float[n];
        int k = 0;
        while (k < n)
        {
            foreach (var tok in lines[li++].Split(' '))
            {
                if (tok.Length == 0) continue;
                res[k++] = float.Parse(tok, CultureInfo.InvariantCulture);
                if (k >= n) break;
            }
        }
        return res;
    }

    static float[] Read2(List<string> lines, ref int li, int rows, int cols)
    {
        var parts = lines[li++].Split(' ');
        var dims = parts[1].Split('x');
        rows = int.Parse(dims[0]);
        cols = int.Parse(dims[1]);
        var res = new float[rows * cols];
        int k = 0;
        while (k < rows * cols)
        {
            foreach (var tok in lines[li++].Split(' '))
            {
                if (tok.Length == 0) continue;
                res[k++] = float.Parse(tok, CultureInfo.InvariantCulture);
                if (k >= rows * cols) break;
            }
        }
        return res;
    }

    static float Swish(float z) { return z / (1f + Mathf.Exp(-z)); }

    /// <summary>Посчитать действия (20) по наблюдениям (84).</summary>
    public float[] Predict(IList<float> obs)
    {
        if (!_ready) Load();
        if (!_ready || obs.Count < _obs) return new float[_act];

        for (int i = 0; i < _hid; i++)
        {
            float s = _B1[i];
            int off = i * _obs;
            for (int j = 0; j < _obs; j++)
                s += _W1[off + j] * ((obs[j] - _mean[j]) / Mathf.Sqrt(_var[j]));
            _h1[i] = Swish(s);
        }
        for (int i = 0; i < _hid; i++)
        {
            float s = _B2[i];
            int off = i * _hid;
            for (int j = 0; j < _hid; j++) s += _W2[off + j] * _h1[j];
            _h2[i] = Swish(s);
        }
        for (int i = 0; i < _act; i++)
        {
            float s = _BM[i];
            int off = i * _hid;
            for (int j = 0; j < _hid; j++) s += _WM[off + j] * _h2[j];
            _mu[i] = s;
        }
        // как в ONNX ML-Agents: clip(mu, -3, 3) / 3
        var act = new float[_act];
        for (int i = 0; i < _act; i++)
            act[i] = Mathf.Clamp(_mu[i], -3f, 3f) / 3f * outputScale;
        return act;
    }
}
