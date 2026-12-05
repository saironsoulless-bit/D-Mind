using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТОЧНОЕ УСЛОВИЕ УСПЕХА.
///
/// muscle_tune дал 98%, а stance_probe — 12% при почти том же коде.
/// Разница в вызовах. Перебираем ВСЕ варианты по одному и находим
/// минимальный набор, который держит стойку.
/// </summary>
public static class RoxyExactProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/exact_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Точное условие")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТОЧНОЕ УСЛОВИЕ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("вариант | таз % | наклон | ЦМ.err");

        // V1: как muscle_tune (работает 98%)
        Test("V1: SetFrozen(true)->Prep->SetFrozen(false)", (rig, mus, bal, hips) =>
        {
            rig.SetFrozen(true);
            bal.enabledBalance = false;
            bal.useDirectTorque = false;
            bal.ResetState();
            mus.PrepareForStance();
            rig.SetFrozen(false);
        });

        // V2: с bal.enabledBalance = true
        Test("V2: то же + баланс ВКЛ", (rig, mus, bal, hips) =>
        {
            rig.SetFrozen(true);
            bal.enabledBalance = true;
            bal.ResetState();
            mus.PrepareForStance();
            rig.SetFrozen(false);
        });

        // V3: без SetFrozen(true)
        Test("V3: Prep->SetFrozen(false)", (rig, mus, bal, hips) =>
        {
            bal.enabledBalance = false;
            bal.useDirectTorque = false;
            bal.ResetState();
            mus.PrepareForStance();
            rig.SetFrozen(false);
        });

        // V4: с лишним ResetState после SetFrozen(false)
        Test("V4: + ResetState после unfreeze", (rig, mus, bal, hips) =>
        {
            rig.SetFrozen(true);
            bal.enabledBalance = false;
            bal.useDirectTorque = false;
            bal.ResetState();
            mus.PrepareForStance();
            rig.SetFrozen(false);
            bal.ResetState();
        });

        // V5: ResetPose перед
        Test("V5: ResetPose->Prep->unfreeze", (rig, mus, bal, hips) =>
        {
            rig.ResetPose();
            bal.enabledBalance = false;
            bal.useDirectTorque = false;
            bal.ResetState();
            mus.PrepareForStance();
            rig.SetFrozen(false);
        });

        // V6: три раза подряд (проверка стабильности V1)
        for (int k = 1; k <= 3; k++)
        {
            Test($"V6.{k}: повтор V1", (rig, mus, bal, hips) =>
            {
                rig.SetFrozen(true);
                bal.enabledBalance = false;
                bal.useDirectTorque = false;
                bal.ResetState();
                mus.PrepareForStance();
                rig.SetFrozen(false);
            });
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Test(string label, Action<RagdollRig, RoxyMuscles, RoxyBalance, Transform> prep)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        prep(rig, mus, bal, hips);
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        for (int i = 0; i < 600; i++)
        {
            if (bal.enabledBalance) bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (!bal.enabledBalance) bal.Step(1f / 60f);
        }
        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        Line($"{label,-46} | {pct,5:F0} | {bal.tiltFwdDeg,7:F1}° | {bal.comError * 100,5:F1} см");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}