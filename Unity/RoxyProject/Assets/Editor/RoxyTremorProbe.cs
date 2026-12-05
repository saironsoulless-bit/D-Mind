using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СУДОРОГИ ПАЛЬЦЕВ И РУКИ СКВОЗЬ ТЕЛО.
///
/// Замеряем:
///   1. дрожание пальцев (скорость кончиков) в стойке
///   2. какие пары коллайдеров НЕ игнорируются и при этом пересекаются
///      (рука — бедро и т.п.)
///   3. есть ли у пальцев приводы и какая у них жёсткость
/// </summary>
public static class RoxyTremorProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/tremor.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Судороги и проникновение")]
    public static void Run()
    {
        R.Clear();
        Line($"# СУДОРОГИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        // ---------- 1. приводы пальцев ----------
        Line("");
        Line("=== ПРИВОДЫ ===");
        var joints = root.GetComponentsInChildren<ConfigurableJoint>(true);
        Line($"  всего шарниров: {joints.Length}");

        int fingerJoints = 0, fingerDriven = 0;
        float maxFingerForce = 0f;
        foreach (var j in joints)
        {
            string n = j.name;
            bool isFinger = n.Contains("Index") || n.Contains("Middle") ||
                            n.Contains("Ring") || n.Contains("Pinky") ||
                            n.Contains("Thumb") || n.Contains("Toe");
            if (!isFinger) continue;
            fingerJoints++;
            var d = j.slerpDrive;
            if (d.positionSpring > 1f || d.maximumForce > 1f)
            {
                fingerDriven++;
                maxFingerForce = Mathf.Max(maxFingerForce, d.maximumForce);
            }
        }
        Line($"  шарниров пальцев: {fingerJoints}, из них с приводом: {fingerDriven}, " +
             $"макс сила {maxFingerForce:F0}");

        // сколько мышц в RoxyMuscles
        Line($"  мышц в контроллере: {mus.Count}");
        var groups = new Dictionary<string, int>();
        foreach (var m in mus.All) groups[m.group] = groups.TryGetValue(m.group, out var c) ? c + 1 : 1;
        Line("  группы: " + string.Join(", ", groups.Select(kv => $"{kv.Key}={kv.Value}")));

        // ---------- 2. коллайдеры: один на кость или много ----------
        Line("");
        Line("=== КОЛЛАЙДЕРЫ ===");
        int multi = 0, total = 0;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            int n = rb.GetComponents<Collider>().Length;
            total += n;
            if (n > 1) multi++;
        }
        Line($"  всего коллайдеров: {total}, костей с несколькими: {multi}");

        // ---------- 3. дрожание пальцев ----------
        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        for (int i = 0; i < 60; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        Line("");
        Line("=== ДРОЖАНИЕ В СТОЙКЕ (через 1 с) ===");
        float maxFingerSpeed = 0f;
        string worstFinger = "-";
        float maxBodySpeed = 0f;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            float sp = rb.angularVelocity.magnitude;
            bool isFinger = rb.name.Contains("Index") || rb.name.Contains("Middle") ||
                            rb.name.Contains("Ring") || rb.name.Contains("Pinky") ||
                            rb.name.Contains("Thumb");
            if (isFinger && sp > maxFingerSpeed) { maxFingerSpeed = sp; worstFinger = rb.name; }
            maxBodySpeed = Mathf.Max(maxBodySpeed, sp);
        }
        Line($"  макс угловая скорость пальца: {maxFingerSpeed:F2} рад/с ({worstFinger})");
        Line($"  макс угловая скорость тела:   {maxBodySpeed:F2} рад/с");

        // ---------- 4. пересечения без игнора ----------
        Line("");
        Line("=== ПЕРЕСЕЧЕНИЯ БЕЗ ИГНОРА (топ-15) ===");
        var cols = new List<(Collider c, string name)>();
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            foreach (var c in rb.GetComponents<Collider>())
                if (c != null && c.enabled) cols.Add((c, rb.name));
        }

        var hits = new List<(string a, string b, float pen)>();
        for (int i = 0; i < cols.Count; i++)
        {
            for (int j = i + 1; j < cols.Count; j++)
            {
                var (ca, na) = cols[i];
                var (cb, nb) = cols[j];
                // свои игнор-пары не трогаем
                if (rig.IsPairIgnored(ca, cb)) continue;
                if (Physics.ComputePenetration(ca, ca.transform.position, ca.transform.rotation,
                                               cb, cb.transform.position, cb.transform.rotation,
                                               out _, out float pen) && pen > 0.01f)
                    hits.Add((na, nb, pen));
            }
        }
        hits.Sort((x, y) => y.pen.CompareTo(x.pen));
        Line($"  пар с проникновением > 1 см: {hits.Count}");
        foreach (var h in hits.Take(15))
            Line($"    {h.a,-16} <-> {h.b,-16} {h.pen * 100:F1} см");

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