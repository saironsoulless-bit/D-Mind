using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СБОР ДАТАСЕТА «состояние → команда скрипта» для supervised-претрейна.
/// Только реальная физика (без подвеса): случайные стартовые позы, импульсы
/// 20–100 Н в случайных направлениях, эпизод до падения. На каждом тике пишем
/// 88 наблюдений сети и 20 команд стабилизатора.
/// </summary>
public static class RoxyDatasetCollector
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutDir = @"C:\SAIRON\RoxyBase\Docs\dataset";
    static StreamWriter W;
    static int _rows;

    [MenuItem("Roxy/Собрать датасет (стабилизатор)")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        string csv = Path.Combine(OutDir, "stab_dataset2.csv");
        W = new StreamWriter(csv, false, new UTF8Encoding(false));

        var head = new StringBuilder("episode,t");
        for (int i = 0; i < RoxyStanceAgent.ObsSize; i++) head.Append(",o" + i);
        for (int i = 0; i < 20; i++) head.Append(",a" + i);
        W.WriteLine(head.ToString());

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        // агента в Stage15 нет (его добавляет сборщик) — создаём на время сбора
        var body = root.AddComponent<RoxyStanceAgent>();
        body.rig = rig; body.muscles = mus; body.balance = bal;
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        body.Initialize();   // без этого _legs/_rest == null и FillObservations падает

        var go = new GameObject("Stab");
        var stab = go.AddComponent<RoxyStabilizer>();
        stab.balance = bal; stab.muscles = mus;

        var hips = Find(root, "Hips");
        var hipsRb = hips.GetComponent<Rigidbody>();

        int target = 250000;
        int ep = 0;
        var lens = new List<float>();
        var rnd = new System.Random(1234);
        var obs = new List<float>(RoxyStanceAgent.ObsSize);
        var cmd = new float[20];

        while (_rows < target && ep < 20000)
        {
            ep++;
            rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
            Physics.SyncTransforms();
            bal.SetStanceWidth(0.25f);
            foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
            // БОЛЬШИЕ стартовые отклонения: чтобы в датасете были «почти-падения»
            // и восстановления (замер BC: без них сеть в замкнутом контуре падала 2.3 с).
            for (int k = 0; k < RoxyStanceAgent.LegJoints.Length; k++)
            {
                float f = (float)(rnd.NextDouble() * 20.0 - 10.0);
                float s = (float)(rnd.NextDouble() * 10.0 - 5.0);
                mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], f, s);
            }
            Physics.SyncTransforms();
            float y0 = hips.position.y;
            float mag = 60f + (float)rnd.NextDouble() * 140f;   // 60-200 Н
            Vector3 dir = new Vector3((float)rnd.NextDouble() * 2f - 1f, 0f, (float)rnd.NextDouble() * 2f - 1f);
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            hipsRb.AddForce(dir.normalized * mag, ForceMode.Impulse);
            Physics.SyncTransforms();

            float t = 0f;
            while (t < 12f)
            {
                stab.Step(1f / 60f, cmd);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                t += 1f / 60f;

                obs.Clear();
                body.FillObservations(obs);
                WriteRow(ep, t, obs, cmd);
                if (_rows >= target) break;

                float tilt = Mathf.Abs(stab.TiltFwd) + Mathf.Abs(stab.TiltSide);
                if (hips.position.y < y0 - 0.30f || tilt > 65f) break;
            }
            lens.Add(t);
        }

        W.Flush(); W.Close();

        float avg = 0f, mx = 0f;
        foreach (var l in lens) { avg += l; if (l > mx) mx = l; }
        avg /= Mathf.Max(1, lens.Count);

        var sb = new StringBuilder();
        sb.AppendLine("# ДАТАСЕТ СТАБИЛИЗАТОРА " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("пар (строк): " + _rows);
        sb.AppendLine("эпизодов: " + lens.Count);
        sb.AppendLine("длительность эпизода: среднее " + avg.ToString("F2") + " с, максимум " + mx.ToString("F2") + " с");
        File.WriteAllText(Path.Combine(OutDir, "dataset_info.txt"), sb.ToString());
        Debug.Log("[DS] " + sb);
        EditorApplication.Exit(0);
    }

    static void WriteRow(int ep, float t, List<float> s, float[] cmd)
    {
        var sb = new StringBuilder(1024);
        sb.Append(ep.ToString(CultureInfo.InvariantCulture)).Append(',');
        sb.Append(t.ToString("F3", CultureInfo.InvariantCulture));
        for (int i = 0; i < s.Count; i++)
            sb.Append(',').Append(s[i].ToString("F4", CultureInfo.InvariantCulture));
        for (int i = 0; i < 20; i++)
            sb.Append(',').Append(cmd[i].ToString("F3", CultureInfo.InvariantCulture));
        W.WriteLine(sb.ToString());
        _rows++;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
