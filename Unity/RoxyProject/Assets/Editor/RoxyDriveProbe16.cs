using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 16: куда именно заваливается кукла при Locked.
/// Траектория ЦМ и таза по осям.
/// </summary>
public static class RoxyDriveProbe16
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe16.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 16")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 16 (куда заваливается)  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
        {
            j.angularXMotion = ConfigurableJointMotion.Locked;
            j.angularYMotion = ConfigurableJointMotion.Locked;
            j.angularZMotion = ConfigurableJointMotion.Locked;
        }

        var hips = Find(root, "Hips");
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        var head = Find(root, "Head");
        var pelvis = hips;

        Line("");
        Line("=== ТРАЕКТОРИЯ (всё Locked) ===");
        Line("кадр | таз Y | таз X | таз Z | ЦМ X | ЦМ Z | наклон вперёд | наклон вбок");

        rig.SetFrozen(false);
        Physics.SyncTransforms();

        for (int i = 0; i <= 60; i++)
        {
            if (i > 0) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            if (i % 6 == 0)
            {
                Vector3 com = Vector3.zero; float m = 0f;
                foreach (var rb in rig.bodies) if (rb != null) { com += rb.worldCenterOfMass * rb.mass; m += rb.mass; }
                com /= m;

                float tf = Vector3.Dot(pelvis.up, Vector3.forward) * Mathf.Rad2Deg;
                float ts = Vector3.Dot(pelvis.up, Vector3.right) * Mathf.Rad2Deg;

                Line($"{i,4} | {hips.position.y:F3} | {hips.position.x:F3} | {hips.position.z:F3} | " +
                     $"{com.x:F3} | {com.z:F3} | {tf,6:F1}° | {ts,6:F1}°");
            }
        }

        Line("");
        Line("=== СТОПЫ ===");
        Line($"  L: ({lf.position.x:F3},{lf.position.y:F3},{lf.position.z:F3})");
        Line($"  R: ({rf.position.x:F3},{rf.position.y:F3},{rf.position.z:F3})");
        Line($"  голова: ({head.position.x:F3},{head.position.y:F3},{head.position.z:F3})");

        // проверить, есть ли перекос: таз уходит вбок или вперёд?
        Line("");
        Line("=== ГЕОМЕТРИЯ ===");
        Line($"  ось таза up={pelvis.up}");
        Line($"  ось таза right={pelvis.right}");
        Line($"  ось таза forward={pelvis.forward}");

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