using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// МОЖЕТ ЛИ КУКЛА СТОЯТЬ ВООБЩЕ.
///
/// Все варианты заваливаются вбок на 56° — это выглядит как отсутствие
/// боковой опоры. Проверяем предельный случай: полностью заблокированные
/// суставы + ровная стойка. Если и это падает — дело в геометрии опоры.
/// </summary>
public static class RoxyCanStandProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/can_stand.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Может ли стоять")]
    public static void Run()
    {
        R.Clear();
        Line($"# МОЖЕТ ЛИ СТОЯТЬ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("вариант | таз% | дрейф X | наклон вбок | наклон вперёд");

        // A. всё заблокировано
        Try("A. все суставы Locked", (root, rig, mus, bal) =>
        {
            foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
            {
                j.angularXMotion = ConfigurableJointMotion.Locked;
                j.angularYMotion = ConfigurableJointMotion.Locked;
                j.angularZMotion = ConfigurableJointMotion.Locked;
            }
        });

        // B. всё заблокировано + стопы kinematic
        Try("B. Locked + стопы kinematic", (root, rig, mus, bal) =>
        {
            foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
            {
                j.angularXMotion = ConfigurableJointMotion.Locked;
                j.angularYMotion = ConfigurableJointMotion.Locked;
                j.angularZMotion = ConfigurableJointMotion.Locked;
            }
            foreach (var nm in new[] { "Left Foot", "Right Foot", "Left Toe", "Right Toe" })
            {
                var t = Find(root, nm);
                var rb = t != null ? t.GetComponent<Rigidbody>() : null;
                if (rb != null) rb.isKinematic = true;
            }
        });

        // C. стопы kinematic, остальное свободно
        Try("C. только стопы kinematic", (root, rig, mus, bal) =>
        {
            foreach (var nm in new[] { "Left Foot", "Right Foot", "Left Toe", "Right Toe" })
            {
                var t = Find(root, nm);
                var rb = t != null ? t.GetComponent<Rigidbody>() : null;
                if (rb != null) rb.isKinematic = true;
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
        bal.enabledBalance = false;
        setup(root, rig, mus, bal);
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        Vector3 p0 = hips.position;
        float h0 = p0.y;
        float maxSide = 0f, maxFwd = 0f;

        for (int i = 0; i < 600; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            maxSide = Mathf.Max(maxSide, Mathf.Abs(bal.tiltSideDeg));
            maxFwd = Mathf.Max(maxFwd, Mathf.Abs(bal.tiltFwdDeg));
        }

        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        Line($"{label,-30} | {pct,4:F0} | {(hips.position.x - p0.x) * 100,7:F1} | " +
             $"{maxSide,11:F1}° | {maxFwd,14:F1}°");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}