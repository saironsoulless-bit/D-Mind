using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РУКИ В БЁДРАХ ПОСЛЕ СНЯТИЯ ФИКСАТОРА.
///
/// Заказчик: в позе на фиксаторе зазор 21 см, но после снятия руки входят
/// в бёдра. Значит мерить надо В ДИНАМИКЕ, а не на фиксаторе.
///
/// Смотрим покадрово: зазор кисть-бедро, наличие коллайдеров у руки,
/// и пары проникновения рука<->бедро.
/// </summary>
public static class RoxyArmHipProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/arm_hip.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Руки в бёдрах")]
    public static void Run()
    {
        R.Clear();
        Line($"# РУКИ В БЁДРАХ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        // ---------- коллайдеры рук ----------
        Line("");
        Line("=== КОЛЛАЙДЕРЫ РУК ===");
        foreach (var nm in new[] { "Left Arm", "Left Elbow", "Left Hand",
                                    "Right Arm", "Right Elbow", "Right Hand" })
        {
            var t = Find(root, nm);
            if (t == null) { Line($"  {nm}: НЕ НАЙДЕН"); continue; }
            var cols = t.GetComponents<Collider>();
            if (cols.Length == 0) { Line($"  {nm}: КОЛЛАЙДЕРОВ НЕТ"); continue; }
            foreach (var c in cols)
            {
                var b = c.bounds;
                Line($"  {nm,-12}: {c.GetType().Name,-16} enabled={c.enabled} " +
                     $"размер=({b.size.x:F3},{b.size.y:F3},{b.size.z:F3})");
            }
        }

        // ---------- старт: фиксатор ----------
        rig.SetFrozen(true);
        mus.PrepareForStance();
        Physics.SyncTransforms();

        Line("");
        Line("=== ЗАЗОР КИСТЬ-БЕДРО ===");
        Line("кадр | L кисть | L бедро | зазор L | R кисть | R бедро | зазор R | проникн.");

        var lh = Find(root, "Left Hand"); var lleg = Find(root, "Left leg");
        var rh = Find(root, "Right Hand"); var rleg = Find(root, "Right leg");

        Report(0, lh, lleg, rh, rleg, root, rig);

        // ---------- снять фиксатор и следить ----------
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        for (int i = 1; i <= 180; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i <= 10 || i % 10 == 0)
                Report(i, lh, lleg, rh, rleg, root, rig);
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Report(int frame, Transform lh, Transform lleg, Transform rh, Transform rleg,
                       GameObject root, RagdollRig rig)
    {
        Vector3 lhp = lh.position; lhp.y = 0f;
        Vector3 llp = lleg.position; llp.y = 0f;
        float gapL = Vector3.Distance(lhp, llp) * 100f;

        Vector3 rhp = rh.position; rhp.y = 0f;
        Vector3 rlp = rleg.position; rlp.y = 0f;
        float gapR = Vector3.Distance(rhp, rlp) * 100f;

        // ищем проникновение рука<->бедро
        float worst = 0f;
        string worstPair = "";
        var armCols = new List<Collider>();
        var legCols = new List<Collider>();
        foreach (var nm in new[] { "Left Arm", "Left Elbow", "Left Hand",
                                    "Right Arm", "Right Elbow", "Right Hand" })
        {
            var t = Find(root, nm);
            if (t == null) continue;
            foreach (var c in t.GetComponents<Collider>()) if (c.enabled) armCols.Add(c);
        }
        foreach (var nm in new[] { "Left leg", "Right leg", "Hips", "Spine" })
        {
            var t = Find(root, nm);
            if (t == null) continue;
            foreach (var c in t.GetComponents<Collider>()) if (c.enabled) legCols.Add(c);
        }
        foreach (var a in armCols)
            foreach (var b in legCols)
            {
                if (!Physics.ComputePenetration(a, a.transform.position, a.transform.rotation,
                                                b, b.transform.position, b.transform.rotation,
                                                out _, out float pn)) continue;
                if (pn > worst) { worst = pn; worstPair = $"{a.name}<->{b.name}"; }
            }

        string pen = worst > 0.005f ? $"{worst * 100:F1} см ({worstPair})" : "-";
        Line($"{frame,4} | {lhp.x,7:F3} | {llp.x,7:F3} | {gapL,7:F1} | " +
             $"{rhp.x,7:F3} | {rlp.x,7:F3} | {gapR,7:F1} | {pen}");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}