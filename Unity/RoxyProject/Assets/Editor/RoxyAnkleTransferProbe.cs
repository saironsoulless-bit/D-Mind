using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДЕРЖИТ ЛИ СТОПА МОМЕНТ.
///
/// Ankle strategy работает только если стопа ПРИЖАТА к полу: момент от
/// голеностопа передаётся телу через контакт. Если стопа отрывается или
/// переворачивается, момент уходит в воздух.
///
/// Тест: фиксируем стопы (kinematic) и смотрим, удержится ли кукла.
/// Если да — проблема в стопе, а не в мощности мышц.
/// </summary>
public static class RoxyAnkleTransferProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/ankle_transfer.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Передача момента через стопу")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПЕРЕДАЧА МОМЕНТА ЧЕРЕЗ СТОПУ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // ---------- A. обычная стопа ----------
        RunCase("A. обычная стопа", false, false);

        // ---------- B. стопы kinematic ----------
        RunCase("B. стопы зафиксированы", true, false);

        // ---------- C. стопы зафиксированы + большой предел голеностопа ----------
        RunCase("C. стопы фикс + предел 40°", true, true);

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void RunCase(string label, bool fixFeet, bool bigAnkle)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");

        rig.SetFrozen(true);
        mus.PrepareForStance();
        bal.enabledBalance = true;
        bal.weightLeft = 0.5f;
        if (bigAnkle) bal.maxAnkleDeg = 40f;
        bal.ResetState();
        rig.SetFrozen(false);
        bal.ResetState();
        Physics.SyncTransforms();

        // зафиксировать стопы
        if (fixFeet)
        {
            var lfrb = lf.GetComponent<Rigidbody>();
            var rfrb = rf.GetComponent<Rigidbody>();
            if (lfrb != null) lfrb.isKinematic = true;
            if (rfrb != null) rfrb.isKinematic = true;
        }

        float h0 = hips.position.y;
        float maxTilt = 0f;
        float maxFootLift = 0f;
        Line("");
        Line($"=== {label} ===");

        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
            maxFootLift = Mathf.Max(maxFootLift, lf.position.y - 0.0899f);

            if (i % 60 == 0 && i <= 300)
                Line($"  t={i / 60f:F0}: таз={100f * hips.position.y / h0:F0}% " +
                     $"наклон={bal.tiltFwdDeg,6:F1}° стопаL Y={lf.position.y:F4} " +
                     $"гол={bal.ankleCmdL,6:F1}°");
        }

        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        Line($"  ИТОГ: {pct:F0}%, макс наклон {maxTilt:F1}°, " +
             $"макс подъём стопы {maxFootLift * 100:F1} см");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}