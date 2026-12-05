using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 15: что тянет стопу вниз.
/// Пошагово отключает подозреваемых и смотрит, когда стопа перестаёт падать.
/// </summary>
public static class RoxyDriveProbe15
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe15.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 15")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 15 (что тянет стопу)  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();
        var lf = Find(root, "Left Foot");

        void LockAll()
        {
            foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
            {
                j.angularXMotion = ConfigurableJointMotion.Locked;
                j.angularYMotion = ConfigurableJointMotion.Locked;
                j.angularZMotion = ConfigurableJointMotion.Locked;
            }
        }

        float Probe(string label)
        {
            rig.SetFrozen(false);
            Physics.SyncTransforms();
            float y0 = lf.position.y;
            for (int i = 0; i < 60; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            float d = lf.position.y - y0;
            Line($"  {label,-48}: стопа {y0:F3} -> {lf.position.y:F3} (Δ {d * 100:F1} см)");
            return d;
        }

        LockAll();

        Line("");
        Line("=== ПОДОЗРЕВАЕМЫЕ ===");
        Probe("как есть (всё Locked)");

        // 1. отключить ВСЕ коллайдеры персонажа, кроме стоп
        var cols = root.GetComponentsInChildren<Collider>(true);
        int off = 0;
        foreach (var c in cols)
        {
            if (c.transform == lf) continue;
            c.enabled = false; off++;
        }
        Probe($"только коллайдер стопы (отключено {off})");
        foreach (var c in cols) c.enabled = true;

        // 2. отключить коллайдер стопы тоже
        var lfc = lf.GetComponent<Collider>();
        if (lfc != null) lfc.enabled = false;
        Probe("вообще без коллайдеров");
        if (lfc != null) lfc.enabled = true;

        // 3. убрать дочерние объекты стопы (Toe)
        var children = new System.Collections.Generic.List<GameObject>();
        foreach (Transform c in lf) children.Add(c.gameObject);
        foreach (var g in children) g.SetActive(false);
        Probe($"без дочерних объектов стопы ({children.Count})");
        foreach (var g in children) g.SetActive(true);

        // 4. отключить все шарниры КРОМЕ ног
        int removed = 0;
        foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
        {
            string n = j.gameObject.name;
            bool leg = n.Contains("Foot") || n.Contains("Knee") || n.Contains("leg");
            if (!leg) { UnityEngine.Object.DestroyImmediate(j); removed++; }
        }
        Probe($"только шарниры ног (удалено {removed})");

        // 5. полностью отвязать стопу
        Line("");
        Line("=== СТОПА БЕЗ ШАРНИРА (свободное падение) ===");
        var fj = lf.GetComponent<ConfigurableJoint>();
        if (fj != null) UnityEngine.Object.DestroyImmediate(fj);
        Probe("стопа без шарнира");

        // 6. проверить массу и центр масс стопы
        Line("");
        Line("=== ПАРАМЕТРЫ СТОПЫ ===");
        var frb = lf.GetComponent<Rigidbody>();
        Line($"  mass={frb.mass:F3} kg");
        Line($"  worldCenterOfMass={frb.worldCenterOfMass}");
        Line($"  position={lf.position}");
        Line($"  inertiaTensor={frb.inertiaTensor}");
        Line($"  коллайдеров: {lf.GetComponents<Collider>().Length}");
        foreach (var c in lf.GetComponents<Collider>())
            Line($"    {c.GetType().Name}: enabled={c.enabled} min.y={c.bounds.min.y:F4} " +
                 $"size={c.bounds.size}");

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