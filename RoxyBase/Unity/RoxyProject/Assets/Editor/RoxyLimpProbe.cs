using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПАРАЛИЧ УБРАН: мышцы должны быть НУЛЕВЫМИ после снятия фиксатора.
/// </summary>
public static class RoxyLimpProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/limp.log";

    [MenuItem("Roxy/Проверка расслабления")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();
        var hips = Find(root, "Hips");

        Line($"# ПРОВЕРКА РАССЛАБЛЕНИЯ  {DateTime.Now:HH:mm:ss}");

        // === 1. на фиксаторе ===
        rig.SetFrozen(true);
        Physics.SyncTransforms();
        Line("");
        Line("=== НА ФИКСАТОРЕ ===");
        Report(Line, mus);

        // === 2. снять фиксатор (как в игре) ===
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        Line("");
        Line("=== ПОСЛЕ СНЯТИЯ ФИКСАТОРА ===");
        Report(Line, mus);

        float h0 = hips.position.y;
        Line($"  старт таза: {h0:F3}");

        // === 3. падение ===
        Line("");
        Line("=== ПАДЕНИЕ ===");
        Line("t | таз Y | таз % | угл.скор. тела");
        for (int i = 0; i < 180; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i % 30 == 0)
            {
                float maxSp = 0f;
                foreach (var rb in rig.bodies)
                    if (rb != null) maxSp = Mathf.Max(maxSp, rb.angularVelocity.magnitude);
                Line($"{i / 60f,4:F1} | {hips.position.y:F3} | " +
                     $"{100f * hips.position.y / h0,4:F0}% | {maxSp:F2} рад/с");
            }
        }

        float pct = 100f * hips.position.y / h0;
        Line("");
        Line($"ИТОГ: таз {pct:F0}%");
        Line(pct < 50f
            ? "ПАДАЕТ как тряпичная — паралича нет"
            : "НЕ ПАДАЕТ — мышцы всё ещё держат!");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Report(Action<string> Line, RoxyMuscles mus)
    {
        int zero = 0, notZero = 0;
        float maxSpring = 0f, maxForce = 0f;
        foreach (var m in mus.All)
        {
            var d = m.joint.slerpDrive;
            if (d.positionSpring < 0.01f && d.maximumForce < 0.01f) zero++;
            else notZero++;
            maxSpring = Mathf.Max(maxSpring, d.positionSpring);
            maxForce = Mathf.Max(maxForce, d.maximumForce);
        }
        Line($"  приводов с нулевой силой: {zero} из {mus.Count}");
        Line($"  макс spring={maxSpring:F0}, макс maxForce={maxForce:F0}");
        if (notZero > 0) Line($"  ВНИМАНИЕ: {notZero} приводов НЕ расслаблены!");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}