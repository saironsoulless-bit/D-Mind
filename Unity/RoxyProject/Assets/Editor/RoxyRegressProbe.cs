using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО СЛОМАЛО СТОЙКУ.
///
/// После правок пальцев (умеренный привод, игнор-пары, демпфирование)
/// стойка упала с 100% до 31.6%. Отключаем правки по одной.
/// </summary>
public static class RoxyRegressProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/regress.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Что сломало стойку")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЧТО СЛОМАЛО СТОЙКУ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("вариант | таз% | ЦМ.err | наклон");

        Try("A. как есть", (rig, bal) => { });

        Try("B. без демпфирования мелких", (rig, bal) =>
        {
            foreach (var rb in rig.bodies)
                if (rb != null) { rb.angularDamping = 0.05f; rb.linearDamping = 0f; }
        });

        Try("C. без игнора рука-бедро", (rig, bal) =>
        {
            rig.RebuildIgnorePairs(false, false, false);
        });

        Try("D. без игнора палец-палец", (rig, bal) =>
        {
            rig.RebuildIgnorePairs(true, false, true);
        });

        Try("E. без всех новых игноров", (rig, bal) =>
        {
            rig.RebuildIgnorePairs(false, false, true);
        });

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Try(string label, Action<RagdollRig, RoxyBalance> setup)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        setup(rig, bal);

        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.weightLeft = 0.5f;
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        Line($"{label,-32} | {pct,4:F0} | {bal.comError * 100,5:F1} | {bal.tiltFwdDeg,5:F1}°");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}