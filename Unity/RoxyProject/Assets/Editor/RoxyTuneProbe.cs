using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОДБОР ПАРАМЕТРОВ РЕГУЛЯТОРА.
///
/// Цель: держать 100% высоты 10 с, ЦМ над опорой < 4 см, колебание 3-15 мм/с.
/// Перебираем kp/kd/tiltGain и меряем.
/// </summary>
public static class RoxyTuneProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/tune_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Подбор параметров")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОДБОР ПАРАМЕТРОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        Line("kp | kd | tiltGain | высота | наклон кон | макс | ЦМ.err | колеб мм/с");

        foreach (var (kp, kd, tg) in new[] {
            (180f, 45f, 220f),      // текущие
            (400f, 100f, 220f),
            (800f, 200f, 220f),
            (180f, 45f, 600f),
            (400f, 100f, 600f),
            (800f, 200f, 600f),
            (180f, 45f, 50f),
            (400f, 100f, 50f) })
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = true;
            bal.kp = kp; bal.kd = kd; bal.tiltGain = tg;
            bal.ResetState();
            Physics.SyncTransforms();

            float h0 = hips.position.y;
            float maxTilt = 0f, path = 0f;
            Vector3 prev = Vector3.zero;
            bool hasPrev = false;

            for (int i = 0; i < 600; i++)
            {
                bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();

                if (hasPrev)
                {
                    Vector3 d = bal.com - prev; d.y = 0f;
                    path += d.magnitude;
                }
                prev = bal.com; hasPrev = true;
                maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
            }

            float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
            float sway = path / 10f * 1000f;
            Line($"{kp,5:F0} | {kd,4:F0} | {tg,6:F0} | {pct,5:F0}% | {bal.tiltFwdDeg,8:F1}° | " +
                 $"{maxTilt,5:F1}° | {bal.comError * 100,5:F1} см | {sway,6:F1}");
        }

        // ---------- стартовая просадка ----------
        Line("");
        Line("=== ПРОСАДКА ПО КАДРАМ (текущие параметры) ===");
        bal.kp = 180f; bal.kd = 45f; bal.tiltGain = 220f;
        rig.ResetPose();
        rig.SetFrozen(false);
        mus.RestoreAll();
        bal.enabledBalance = true;
        bal.ResetState();
        Physics.SyncTransforms();
        float hh = hips.position.y;
        for (int i = 0; i < 120; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i % 12 == 0)
                Line($"  t={i / 60f:F1}: таз={100f * hips.position.y / hh:F0}% " +
                     $"наклон={bal.tiltFwdDeg,6:F2}° ЦМ.err={bal.comError * 100,5:F1} см");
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