using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ТОЛКАЕТ КУКЛУ ВБОК.
///
/// Замер (drift_probe E): дрейф 220 см БЕЗ баланса — значит толкает физика,
/// а не регулятор. Руки висят по швам вплотную к бёдрам; их коллайдеры
/// давят друг на друга и расталкивают тело.
///
/// Проверяем: убрать руки в стороны / отключить их коллайдеры.
/// </summary>
public static class RoxyPushProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/push.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Что толкает вбок")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЧТО ТОЛКАЕТ ВБОК  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("вариант | дрейф X | таз% | наклон вбок");

        Try("A. как есть", (root, rig, mus, bal) => { });

        Try("B. коллайдеры рук ВЫКЛ", (root, rig, mus, bal) =>
        {
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                string n = rb.name;
                bool arm = n.Contains("Hand") || n.Contains("Elbow") || n.Contains("Arm") ||
                           n.Contains("Shoulder");
                if (!arm) continue;
                foreach (var c in rb.GetComponents<Collider>()) c.enabled = false;
            }
        });

        Try("C. руки отведены (локоть 25°)", (root, rig, mus, bal) =>
        {
            foreach (var nm in new[] { "Left Elbow", "Right Elbow" })
            {
                var t = Find(root, nm);
                if (t == null) continue;
                float sign = nm.StartsWith("Left") ? 1f : -1f;
                t.rotation = Quaternion.AngleAxis(25f * sign, Vector3.up) * t.rotation;
            }
            Physics.SyncTransforms();
        });

        Try("D. коллайдеры ВСЕХ рук и торса ВЫКЛ", (root, rig, mus, bal) =>
        {
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                string n = rb.name;
                bool arm = n.Contains("Hand") || n.Contains("Elbow") || n.Contains("Arm") ||
                           n.Contains("Shoulder") || n.Contains("Chest") || n.Contains("Spine");
                if (!arm) continue;
                foreach (var c in rb.GetComponents<Collider>()) c.enabled = false;
            }
        });

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Try(string label, Action<GameObject, RagdollRig, RoxyMuscles, RoxyBalance> setup)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        rig.SetFrozen(true);
        mus.PrepareForStance();
        setup(root, rig, mus, bal);
        // БАЛАНС ВЫКЛЮЧЕН — смотрим чистую физику
        bal.enabledBalance = false;
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        Vector3 p0 = hips.position;
        float h0 = p0.y;
        float maxSide = 0f;

        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            maxSide = Mathf.Max(maxSide, Mathf.Abs(bal.tiltSideDeg));
        }

        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        Line($"{label,-36} | {(hips.position.x - p0.x) * 100,7:F1} | {pct,4:F0} | {maxSide,10:F1}°");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}