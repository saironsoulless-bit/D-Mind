using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ИЗОЛИРОВАННЫЙ ТЕСТ ПРИВОДА.
///
/// Проверяет самое базовое: если задать суставу целевой угол, повернётся ли он.
/// Кукла подвешивается без гравитации, чтобы никакие внешние силы не мешали.
/// </summary>
public static class RoxyDriveProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe.log";

    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода")]
    public static void Run()
    {
        R.Clear();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var mus = root != null ? root.GetComponent<RoxyMuscles>() : null;
        if (root == null || mus == null) { Line("нет сцены/мышц"); EditorApplication.Exit(1); return; }
        mus.EnsureInit();

        Line($"# ТЕСТ ПРИВОДА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"приводов: {mus.Count}");

        var prev = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        var prevG = Physics.gravity;
        Physics.gravity = Vector3.zero;      // без гравитации — чистая проверка привода

        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();
        rig.SetFrozen(false);
        mus.RestoreAll();

        // погасить все скорости
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        foreach (var bone in new[] { "Left Foot", "Left Knee", "Left leg", "Spine" })
        {
            var t = Find(root, bone);
            if (t == null) { Line($"  {bone}: нет кости"); continue; }
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) { Line($"  {bone}: нет шарнира"); continue; }

            var drive = j.slerpDrive;
            Line("");
            Line($"  === {bone} ===");
            Line($"    drive: spring={drive.positionSpring:F1} damper={drive.positionDamper:F1} " +
                 $"maxForce={drive.maximumForce:F1} mode={j.rotationDriveMode}");
            Line($"    axis={j.axis}  angularX={j.angularXMotion} Y={j.angularYMotion} Z={j.angularZMotion}");

            // запомнить исходную ориентацию
            Quaternion start = t.localRotation;
            Vector3 startWorld = t.position;

            // задать цель 20°
            mus.SetTarget(bone, 20f);
            Physics.SyncTransforms();
            Vector3 targetEuler = j.targetRotation.eulerAngles;

            float maxAng = 0f;
            for (int i = 0; i < 120; i++)     // 2 секунды
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                float a = Quaternion.Angle(start, t.localRotation);
                if (a > maxAng) maxAng = a;
            }

            float finalAng = Quaternion.Angle(start, t.localRotation);
            float moved = Vector3.Distance(startWorld, t.position);
            Line($"    targetRotation={targetEuler}");
            Line($"    ПОВЕРНУЛСЯ НА: макс {maxAng:F2}°, в конце {finalAng:F2}° (цель 20°)");
            Line($"    смещение кости: {moved:F4} м");
            if (maxAng > 2f) Line($"    -> привод РАБОТАЕТ");
            else Line($"    -> привод НЕ РАБОТАЕТ (угол почти ноль)");

            // вернуть
            mus.SetTarget(bone, 0f);
            t.localRotation = start;
            Physics.SyncTransforms();
        }

        // проверить, что maximumForce не ноль и масса разумна
        Line("");
        Line("=== параметры тел ===");
        foreach (var bone in new[] { "Left Foot", "Left Knee", "Left leg" })
        {
            var t = Find(root, bone);
            if (t == null) continue;
            var rb = t.GetComponent<Rigidbody>();
            Line($"  {bone}: mass={rb.mass:F3} kg, inertia=({rb.inertiaTensor.x:F4}," +
                 $"{rb.inertiaTensor.y:F4},{rb.inertiaTensor.z:F4})");
        }

        Physics.gravity = prevG;
        Physics.simulationMode = prev;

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