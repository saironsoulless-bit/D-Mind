using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРОВЕРКА ПАЛЬЦЕВ ПОСЛЕ ВСЕХ ИСПРАВЛЕНИЙ.
/// </summary>
public static class RoxyFingerVerify
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/finger_verify.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static bool IsFinger(string n) =>
        n.Contains("Index") || n.Contains("Middle") || n.Contains("Ring") ||
        n.Contains("Pinky") || n.Contains("Thumb");

    [MenuItem("Roxy/Проверка пальцев")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПРОВЕРКА ПАЛЬЦЕВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Line("");
        Line("=== 1. КОЛЛАЙДЕРЫ ВКЛЮЧЕНЫ ===");
        int total = 0, enabled = 0;
        foreach (var rb in rig.bodies)
        {
            if (rb == null || !IsFinger(rb.name)) continue;
            foreach (var c in rb.GetComponents<Collider>())
            {
                total++;
                if (c.enabled) enabled++;
            }
        }
        Line($"  коллайдеров: {total}, включено: {enabled}");

        Line("");
        Line("=== 2. МЫШЦЫ ПАЛЬЦЕВ ===");
        int driven = 0;
        float spring = 0f, force = 0f;
        foreach (var m in mus.All)
        {
            if (!IsFinger(m.bone)) continue;
            driven++;
            var d = m.joint.slerpDrive;
            spring = Mathf.Max(spring, d.positionSpring);
            force = Mathf.Max(force, d.maximumForce);
        }
        Line($"  мышц пальцев: {driven}, spring={spring:F0}, maxForce={force:F0}");

        Line("");
        Line("=== 3. ИГНОР ПАЛЕЦ-ПАЛЕЦ ===");
        var fingerCols = new List<Collider>();
        foreach (var rb in rig.bodies)
        {
            if (rb == null || !IsFinger(rb.name)) continue;
            foreach (var c in rb.GetComponents<Collider>())
                if (c.enabled) fingerCols.Add(c);
        }
        int ign = 0, act = 0;
        for (int i = 0; i < fingerCols.Count; i++)
            for (int j = i + 1; j < fingerCols.Count; j++)
            {
                if (rig.IsPairIgnored(fingerCols[i], fingerCols[j])) ign++;
                else act++;
            }
        Line($"  пар палец-палец: игнорируется {ign}, активно {act}");

        Line("");
        Line("=== 4. ДРОЖАНИЕ ПРИ НУЛЕВОЙ СИЛЕ (2 с) ===");
        rig.SetFrozen(true);
        mus.RestoreAll();
        Physics.SyncTransforms();

        var fingers = new List<Rigidbody>();
        foreach (var rb in rig.bodies)
            if (rb != null && IsFinger(rb.name)) fingers.Add(rb);

        var rest = new Dictionary<string, Quaternion>();
        foreach (var rb in fingers) rest[rb.name] = rb.transform.localRotation;

        rig.SetFrozen(false);
        mus.RelaxAll();      // СИЛА НУЛЕВАЯ
        Physics.SyncTransforms();

        float maxDrift = 0f; string worst = "-";
        float maxSpeed = 0f;
        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i < 20) continue;
            foreach (var rb in fingers)
            {
                float a = Quaternion.Angle(rb.transform.localRotation, rest[rb.name]);
                if (a > maxDrift) { maxDrift = a; worst = rb.name; }
                maxSpeed = Mathf.Max(maxSpeed, rb.angularVelocity.magnitude);
            }
        }
        Line($"  макс отклонение: {maxDrift:F1}° ({worst})");
        Line($"  макс угловая скорость: {maxSpeed:F1} рад/с");
        Line($"  {(maxDrift < 25f ? "ПАЛЬЦЫ СПОКОЙНЫ" : "ПАЛЬЦЫ ДРОЖАТ")}");

        Line("");
        Line("=== 5. СТОЛКНОВЕНИЕ ПАЛЬЦА С ТЕЛОМ ===");
        var hand = Find(root, "Left Hand");
        var chest = Find(root, "Chest");
        var indexCol = Find(root, "Left Index 1")?.GetComponent<Collider>();
        var chestCol = chest?.GetComponent<Collider>();
        if (indexCol != null && chestCol != null)
        {
            var idxT = Find(root, "Left Index 1");
            Vector3 saved = idxT.position;
            idxT.position = chestCol.bounds.center;
            Physics.SyncTransforms();
            bool pen = Physics.ComputePenetration(indexCol, idxT.position, idxT.rotation,
                                                  chestCol, chest.position, chest.rotation,
                                                  out _, out float dist);
            Line($"  палец в груди: проникновение={pen}, {dist * 100:F1} см");
            Line($"  IgnoreCollision = {rig.IsPairIgnored(indexCol, chestCol)}");
            idxT.position = saved;
        }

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