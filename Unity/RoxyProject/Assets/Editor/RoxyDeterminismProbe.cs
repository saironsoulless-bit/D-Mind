using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДЕТЕРМИНИЗМ СИМУЛЯЦИИ.
///
/// Замер activation: стоит при 0.4 и 1.0, падает при 0.5-0.9. Немонотонно.
/// Это либо хаос (система на грани устойчивости), либо недетерминизм.
///
/// Если симуляция недетерминирована — эволюция НИКОГДА не сойдётся:
/// одинаковый мозг будет получать разный фитнес, и отбор пойдёт по шуму.
///
/// Проверяем: один и тот же мозг 3 раза. Одинаковый результат = детерминизм.
/// </summary>
public static class RoxyDeterminismProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/determinism.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Детерминизм")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДЕТЕРМИНИЗМ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("актив | попытка 1 | попытка 2 | попытка 3 | разброс");
        Line("------|-----------|-----------|-----------|--------");

        foreach (float act in new[] { 0.35f, 0.4f, 0.45f, 0.5f, 0.55f, 1.0f })
        {
            var res = new List<float>();
            for (int k = 0; k < 3; k++) res.Add(RunOne(act));
            float spread = Mathf.Max(res[0], Mathf.Max(res[1], res[2]))
                         - Mathf.Min(res[0], Mathf.Min(res[1], res[2]));
            Line($"{act,5:F2} | {res[0],8:F1}% | {res[1],8:F1}% | {res[2],8:F1}% | {spread,5:F1}%");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float RunOne(float activation)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        float minH = h0;

        for (int i = 0; i < 600; i++)
        {
            foreach (var m in mus.All)
            {
                var j = m.joint;
                if (j == null) continue;
                j.rotationDriveMode = RotationDriveMode.Slerp;
                var d = j.slerpDrive;
                d.positionSpring = RoxyMuscles.SpringFor(m.group) * activation;
                d.positionDamper = RoxyMuscles.DamperFor(m.group) * Mathf.Max(0.15f, activation);
                d.maximumForce = RoxyMuscles.ForceFor(m.group) * activation;
                j.slerpDrive = d;
                j.targetRotation = Quaternion.identity;
            }
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            minH = Mathf.Min(minH, hips.position.y);
        }

        return 100f * minH / h0;
    }
}