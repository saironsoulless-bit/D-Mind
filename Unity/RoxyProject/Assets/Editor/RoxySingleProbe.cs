using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ОДИН ПРОГОН — ОДИН ПРОЦЕСС.
///
/// Замер (sway_tune): одинаковые параметры в одной сессии редактора дают
/// 23% и 101% — состояние физики накапливается между загрузками сцены.
///
/// Этот скрипт делает РОВНО ОДИН замер и пишет в файл с суффиксом из
/// командной строки, чтобы можно было запускать его отдельными процессами
/// и сравнивать чистые результаты.
/// </summary>
public static class RoxySingleProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";

    [MenuItem("Roxy/Один замер")]
    public static void Run()
    {
        // параметры из командной строки: -tiltGain N -ankleDeg N -maxTorque N
        float tiltGain = ArgF("-tiltGain", 600f);
        float ankleDeg = ArgF("-ankleDeg", 14f);
        float maxTq = ArgF("-maxTorque", 500f);
        float hipSide = ArgF("-hipSide", -1.6f);
        float hipSideDamp = ArgF("-hipSideDamp", -0.35f);
        string tag = ArgS("-tag", "run");

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.weightLeft = 0.5f;
        bal.tiltGain = tiltGain;
        bal.maxAnkleDeg = ankleDeg;
        bal.maxTorque = maxTq;
        bal.hipSideGain = hipSide;
        bal.hipSideDamping = hipSideDamp;
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        float path = 0f, maxTilt = 0f;
        Vector3 prev = Vector3.zero;
        bool hasPrev = false;

        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i > 60)
            {
                if (hasPrev) { Vector3 d = bal.com - prev; d.y = 0f; path += d.magnitude; }
                prev = bal.com; hasPrev = true;
            }
            maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
        }

        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        float sway = path / 9f * 1000f;

        string line = $"tiltGain={tiltGain:F0} ankle={ankleDeg:F0} maxTq={maxTq:F0} | " +
                      $"таз={pct:F1}% ЦМ={bal.comError * 100:F1}см колеб={sway:F1}мм/с наклон={maxTilt:F1}°";
        Debug.Log("[SINGLE] " + line);

        Directory.CreateDirectory("C:/SAIRON/Roxy/Docs");
        File.AppendAllText("C:/SAIRON/Roxy/Docs/single_probe.log", line + "\n");

        Physics.simulationMode = SimulationMode.FixedUpdate;
        EditorApplication.Exit(0);
    }

    static float ArgF(string name, float def)
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++)
            if (a[i] == name && float.TryParse(a[i + 1],
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var v)) return v;
        return def;
    }

    static string ArgS(string name, string def)
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++)
            if (a[i] == name) return a[i + 1];
        return def;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}