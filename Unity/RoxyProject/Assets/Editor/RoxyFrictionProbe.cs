using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДЕРЖИТ ЛИ ТРЕНИЕ.
///
/// Замер: стопа уезжает на 76 см за 1 секунду — это скольжение, а не падение.
/// Проверяем, применяется ли материал трения и какое сцепление реально.
/// </summary>
public static class RoxyFrictionProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/friction_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Трение")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТРЕНИЕ  {DateTime.Now:HH:mm:ss}");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();
        rig.SetFrozen(true);
        Physics.SyncTransforms();

        // --- пол ---
        var floor = GameObject.Find("Floor");
        Line("");
        Line("=== ПОЛ ===");
        if (floor != null)
        {
            var c = floor.GetComponent<Collider>();
            Line($"  коллайдер: {(c != null ? c.GetType().Name : "НЕТ")}");
            if (c != null)
            {
                Line($"  материал: {(c.material != null ? c.material.name : "НЕТ (по умолчанию 0.6)")}");
                if (c.material != null)
                    Line($"    dynamic={c.material.dynamicFriction:F2} static={c.material.staticFriction:F2} " +
                         $"combine={c.material.frictionCombine}");
            }
        }

        // --- стопа ---
        Line("");
        Line("=== СТОПА ===");
        var lf = Find(root, "Left Foot");
        var cols = lf.GetComponents<Collider>();
        Line($"  коллайдеров: {cols.Length}");
        if (cols.Length > 0)
        {
            var m = cols[0].material;
            Line($"  материал: {(m != null ? m.name : "НЕТ")}");
            if (m != null)
                Line($"    dynamic={m.dynamicFriction:F2} static={m.staticFriction:F2} " +
                     $"combine={m.frictionCombine}");
        }

        // --- практический тест: толкнуть и посмотреть, проскользнёт ли ---
        Line("");
        Line("=== ПРАКТИЧЕСКИЙ ТЕСТ: толчок по горизонтали ===");
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        var lfrb = lf.GetComponent<Rigidbody>();
        var hips = Find(root, "Hips");
        float h0 = hips.position.y;
        float x0 = lf.position.x;

        for (int i = 0; i < 120; i++)
        {
            // тянем таз вбок — если трение держит, стопа останется
            hips.GetComponent<Rigidbody>().AddForce(Vector3.right * 300f, ForceMode.Force);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        Line($"  стопа L сместилась по X: {(lf.position.x - x0) * 100:F1} см");
        Line($"  таз опустился: {(h0 - hips.position.y) * 100:F1} см");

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