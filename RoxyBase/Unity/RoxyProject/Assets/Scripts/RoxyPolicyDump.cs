using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// DAgger-разметка: пока сеть САМА управляет телом, на каждом решении пишем
/// пару «наблюдения сети → команда стабилизатора» (метка учителя в состоянии,
/// куда зашла сеть). Файл пополняет датасет для следующего BC-круга.
/// Разметка НЕ вмешивается в управление: стабилизатор только считает команду.
/// </summary>
public class RoxyPolicyDump : MonoBehaviour
{
    public RoxyStanceAgent agent;
    public RoxyStabilizer stabilizer;
    public string outPath = @"C:\SAIRON\RoxyBase\Docs\dataset\dagger.csv";
    public bool append = true;
    public int maxRows = 200000;

    StreamWriter _w;
    int _rows;
    readonly float[] _cmd = new float[20];
    readonly System.Collections.Generic.List<float> _obs = new System.Collections.Generic.List<float>(RoxyStanceAgent.ObsSize);
    float _lastT;

    void Start()
    {
        if (agent == null) agent = GetComponent<RoxyStanceAgent>();
        if (stabilizer == null) stabilizer = FindObjectOfType<RoxyStabilizer>();
        if (stabilizer == null) stabilizer = gameObject.AddComponent<RoxyStabilizer>();
        stabilizer.balance = agent.balance;
        stabilizer.muscles = agent.muscles;
        stabilizer.EnsureInitPublic();

        bool exists = File.Exists(outPath);
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        _w = new StreamWriter(outPath, append && exists, new UTF8Encoding(false));
        if (!(append && exists))
        {
            var head = new StringBuilder("episode,t");
            for (int i = 0; i < RoxyStanceAgent.ObsSize; i++) head.Append(",o" + i);
            for (int i = 0; i < 20; i++) head.Append(",a" + i);
            _w.WriteLine(head.ToString());
        }
        Debug.Log($"[DAGGER] пишем в {outPath}");
    }

    void FixedUpdate()
    {
        if (_w == null || agent == null || stabilizer == null) return;
        if (_rows >= maxRows) { _w.Flush(); _w.Close(); _w = null; return; }

        _obs.Clear();
        agent.FillObservations(_obs);
        stabilizer.ComputeCommand(Time.fixedDeltaTime, _cmd);

        var sb = new StringBuilder(1024);
        sb.Append(agent.EpisodeIndexForDump.ToString(CultureInfo.InvariantCulture)).Append(',');
        sb.Append(Time.timeSinceLevelLoad.ToString("F3", CultureInfo.InvariantCulture));
        for (int i = 0; i < _obs.Count; i++)
            sb.Append(',').Append(_obs[i].ToString("F4", CultureInfo.InvariantCulture));
        for (int i = 0; i < 20; i++)
            sb.Append(',').Append(_cmd[i].ToString("F3", CultureInfo.InvariantCulture));
        _w.WriteLine(sb.ToString());
        _rows++;
    }

    void OnDestroy()
    {
        if (_w != null) { _w.Flush(); _w.Close(); _w = null; }
    }
}
