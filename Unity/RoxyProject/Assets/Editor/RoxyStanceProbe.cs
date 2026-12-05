using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТОЙКА: минимальный воспроизводимый тест.
/// Проверяет один и тот же сценарий 3 раза, чтобы увидеть разброс.
/// </summary>
public static class RoxyStanceProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/stance_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Стойка: минимальный тест")]
    public static void Run()
    {
        R.Clear();
        Line($"# СТОЙКА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        for (int trial = 1; trial <= 3; trial++)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = GameObject.Find("ROXY_MASTER");
            var rig = root.GetComponent<RagdollRig>();
            var mus = root.GetComponent<RoxyMuscles>();
            var bal = root.GetComponent<RoxyBalance>();
            rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
            var hips = Find(root, "Hips");

            // СЦЕНАРИЙ: фиксатор -> мышцы -> снять фиксатор
            rig.SetFrozen(true);
            mus.PrepareForStance();
            bal.enabledBalance = true;
            bal.weightLeft = 0.5f;
            bal.ResetState();
            rig.SetFrozen(false);
            bal.ResetState();
            Physics.SyncTransforms();

            float h0 = hips.position.y;
            float minPct = 100f;
            float maxTilt = 0f;

            for (int i = 0; i < 600; i++)
            {
                bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
                if (pct < minPct) minPct = pct;
                maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
            }

            float final = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
            Line($"  прогон {trial}: таз {final,4:F0}% (мин {minPct,4:F0}%), " +
                 $"макс наклон {maxTilt,5:F1}°, ЦМ.err {bal.comError * 100,5:F1} см, " +
                 $"колеб {bal.swayAmplitude * 1000:F1} мм/с");
        }

        // ---------- вариант с RelaxAll перед ----------
        Line("");
        Line("=== С ПРЕДВАРИТЕЛЬНЫМ РАССЛАБЛЕНИЕМ ===");
        for (int trial = 1; trial <= 3; trial++)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = GameObject.Find("ROXY_MASTER");
            var rig = root.GetComponent<RagdollRig>();
            var mus = root.GetComponent<RoxyMuscles>();
            var bal = root.GetComponent<RoxyBalance>();
            rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
            var hips = Find(root, "Hips");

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

            float h0 = hips.position.y;
            for (int i = 0; i < 600; i++)
            {
                bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            Line($"  прогон {trial}: таз {100f * hips.position.y / Mathf.Max(1e-4f, h0),4:F0}%, " +
                 $"наклон {bal.tiltFwdDeg,6:F1}°, ЦМ.err {bal.comError * 100,5:F1} см");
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