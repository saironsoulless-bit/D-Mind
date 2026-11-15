// RoxyTelemetry.cs
// Телеметрия 31×float32 = 124 байта в Python-мозг (контракт как в Godot/MuJoCo).
// Python — СЕРВЕР на 127.0.0.1:11434, Unity — КЛИЕНТ.
// Раскладка:
//   [0:8)  углы суставов: l_hip, l_knee, r_hip, r_knee, l_shoulder, r_shoulder, neck, spine
//   [8:16) угловые скорости
//   [16:24) усилие приводов (нормировано 0..1)
//   [24:28) контакты: стопа-Л, стопа-П, кисть-Л, кисть-П
//   [28:31) линейная скорость корпуса (x,y,z)
using System;
using System.Net.Sockets;
using UnityEngine;

public class RoxyTelemetry : MonoBehaviour
{
    [Header("Суставы (по порядку раскладки)")]
    public ArticulationBody[] joints;   // 8 суставов
    public Transform root;              // для скорости корпуса
    public Transform footL, footR;      // для контакта

    [Header("Сеть")]
    public string host = "127.0.0.1";
    public int port = 11434;
    public float interval = 1f / 60f;

    TcpClient client;
    NetworkStream stream;
    float nextSend;

    void Start()
    {
        try
        {
            client = new TcpClient(host, port);
            stream = client.GetStream();
            Debug.Log("RoxyTelemetry: подключено к " + host + ":" + port);
        }
        catch (Exception e)
        {
            Debug.LogWarning("RoxyTelemetry: нет соединения — " + e.Message);
        }
    }

    void Update()
    {
        if (stream == null || Time.time < nextSend) return;
        nextSend = Time.time + interval;

        float[] f = new float[31];
        for (int i = 0; i < 8 && i < joints.Length; i++)
        {
            var j = joints[i];
            if (j == null) continue;
            f[i] = (float)j.jointPosition[0];           // 0-я DOF
            f[8 + i] = (float)j.jointVelocity[0];
            f[16 + i] = Mathf.Clamp01(Mathf.Abs((float)j.driveForce[0]) / 2000f);
        }
        f[24] = IsTouching(footL) ? 1f : 0f;
        f[25] = IsTouching(footR) ? 1f : 0f;
        f[26] = 0f;
        f[27] = 0f;
        if (root != null)
        {
            var v = root.GetComponent<Rigidbody>()?.velocity ?? Vector3.zero;
            f[28] = v.x; f[29] = v.y; f[30] = v.z;
        }

        byte[] bytes = new byte[31 * 4];
        Buffer.BlockCopy(f, 0, bytes, 0, bytes.Length);
        try { stream.Write(bytes, 0, bytes.Length); }
        catch { /* связь оборвалась — не падаем */ }
    }

    bool IsTouching(Transform t)
    {
        if (t == null) return false;
        foreach (var c in t.GetComponentsInChildren<Collider>())
            if (Physics.CheckSphere(c.bounds.center, 0.02f, ~0, QueryTriggerInteraction.Ignore))
                return true;
        return false;
    }

    void OnDestroy()
    {
        stream?.Close();
        client?.Close();
    }
}
