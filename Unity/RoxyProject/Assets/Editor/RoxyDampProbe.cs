using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДЕМПФИРОВАНИЕ КАК ЛЕКАРСТВО ОТ РАЗБРОСА.
///
/// Замер: один и тот же код даёт 98% и 20% в разных прогонах — решатель
/// Unity недетерминирован на 160 телах, и мелкие возмущения раскачивают
/// куклу до падения.
///
/// Демпфирование гасит эти возмущения. Проверяем, насколько оно помогает
/// и не убивает ли «живость» стойки.
/// </summary>
public static class RoxyDampProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/damp_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Демпфирование")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДЕМПФИРОВАНИЕ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("angDrag | linDrag | прогон1 | прогон2 | прогон3 | среднее | разброс");

        foreach (float angDrag in new[] { 0.05f, 0.5f, 2f, 5f, 10f })
        {
            var results = new float[3];
            for (int k = 0; k < 3; k++)
                results[k] = RunOnce(angDrag, 0.1f);

            float avg = (results[0] + results[1] + results[2]) / 3f;
            float spread = Mathf.Max(results[0], Mathf.Max(results[1], results[2]))
                         - Mathf.Min(results[0], Mathf.Min(results[1], results[2]));
            Line($"{angDrag,7:F2} | {0.1f,7:F2} | {results[0],7:F0} | {results[1],7:F0} | " +
                 $"{results[2],7:F0} | {avg,7:F0} | {spread,7:F0}");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float RunOnce(float angDrag, float linDrag)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            rb.angularDamping = angDrag;
            rb.linearDamping = linDrag;
        }

        rig.SetFrozen(true);
        bal.enabledBalance = false;
        bal.useDirectTorque = false;
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        for (int i = 0; i < 600; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            bal.Step(1f / 60f);
        }
        return 100f * hips.position.y / Mathf.Max(1e-4f, h0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}