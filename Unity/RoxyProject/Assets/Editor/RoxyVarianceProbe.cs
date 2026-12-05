using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// НЕСТАБИЛЬНОСТЬ СТОЙКИ: почему 1 прогон из 5 даёт 98%, остальные 12-19%.
///
/// Гипотеза: стартовая поза после SetFrozen(false) не идентична. Проверяем
/// позу и первые кадры каждого прогона.
/// </summary>
public static class RoxyVarianceProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/variance_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Разброс стойки")]
    public static void Run()
    {
        R.Clear();
        Line($"# РАЗБРОС СТОЙКИ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        for (int trial = 1; trial <= 6; trial++)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = GameObject.Find("ROXY_MASTER");
            var rig = root.GetComponent<RagdollRig>();
            var mus = root.GetComponent<RoxyMuscles>();
            var bal = root.GetComponent<RoxyBalance>();
            rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
            var hips = Find(root, "Hips");

            // расслабить, дать осесть, потом встать (как в успешном прогоне)
            rig.SetFrozen(false);
            mus.RelaxAll();
            for (int i = 0; i < 120; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            rig.ResetPose();
            mus.PrepareForStance();
            bal.enabledBalance = true;
            bal.weightLeft = 0.5f;
            bal.ResetState();
            rig.SetFrozen(false);
            bal.ResetState();
            Physics.SyncTransforms();

            // СНИМОК стартового состояния
            Vector3 hip0 = hips.position;
            float tilt0 = bal.tiltFwdDeg;
            Vector3 com0 = bal.com;
            var footL0 = Find(root, "Left Foot").position;
            var footR0 = Find(root, "Right Foot").position;

            float h0 = hips.position.y;
            float maxTilt = 0f;
            for (int i = 0; i < 600; i++)
            {
                bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
            }
            float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);

            Line($"  прогон {trial}: {pct,4:F0}%  макс наклон {maxTilt,5:F1}°");
            Line($"    старт: таз=({hip0.x:F4},{hip0.y:F4},{hip0.z:F4}) наклон={tilt0:F2}° " +
                 $"ЦМ=({com0.x:F4},{com0.z:F4})");
            Line($"    стопы: L=({footL0.x:F4},{footL0.y:F4},{footL0.z:F4}) " +
                 $"R=({footR0.x:F4},{footR0.y:F4},{footR0.z:F4})");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}