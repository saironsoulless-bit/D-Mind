using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>ЗАДАНИЕ 1: снять REF_A на t=0.05 c (до оседания) и записать в Docs/ref_pose.log.</summary>
public static class RoxyRefACapture
{
    const string Scene = "Assets/Scenes/StageStance_Measure.unity";
    const string Out = @"C:\SAIRON\RoxyBase\Docs\ref_pose.log";
    static readonly string[] Body = { "Hips", "Spine", "Chest", "Neck", "Head" };
    static readonly string[] Arms = { "Left Shoulder", "Right Shoulder", "Left Arm", "Right Arm",
                                      "Left Elbow", "Right Elbow", "Left Hand", "Right Hand" };
    static readonly StringBuilder R = new StringBuilder();

    [MenuItem("Roxy/REF_A: снять углы на t=0.05 c")]
    public static void Run()
    {
        R.Clear();
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        foreach (var a in UnityEngine.Object.FindObjectsByType<RoxyStanceAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(a);
        foreach (var d in UnityEngine.Object.FindObjectsByType<Unity.MLAgents.DecisionRequester>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(d);
        foreach (var b in UnityEngine.Object.FindObjectsByType<Unity.MLAgents.Policies.BehaviorParameters>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(b);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.228f);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();

        // 0.05 с = 3 шага по 1/60
        float t = 0f;
        for (int i = 0; i < 3; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); t += 1f / 60f; }

        R.AppendLine("# REF_A — эталонная стойка, снято на t=" + t.ToString("F2", CultureInfo.InvariantCulture) +
                     " с, ДО ОСЕДАНИЯ (мышцы не держат позу с новой массой головы — принято)");
        R.AppendLine("# углы ЛОКАЛЬНЫЕ (localRotation.eulerAngles), РАДИАНЫ, оси подписаны: X — САГИТТАЛЬ (кивок вперёд/назад), Y — вертикаль, Z — КРЕН ВБОК");
        R.AppendLine("# ширина стойки: 0.228 м");
        Append(root, Body, "КОРПУС/ШЕЯ/ГОЛОВА");
        R.AppendLine();
        Append(root, Arms, "РУКИ");
        R.AppendLine();
        var hips = Find(root, "Hips"); var chest = Find(root, "Chest");
        Vector3 up = (chest.position - hips.position).normalized;
        float tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
        R.AppendLine("# контроль: наклон корпуса (Chest-Hips от вертикали) = " + tilt.ToString("F2", CultureInfo.InvariantCulture) + " град");
        R.AppendLine("# таз высота = " + hips.position.y.ToString("F3", CultureInfo.InvariantCulture) + " м");
        R.AppendLine("# ИСТОЧНИК ИСТИНЫ для REF_A в обучении — только этот файл.");
        Directory.CreateDirectory(Path.GetDirectoryName(Out));
        File.WriteAllText(Out, R.ToString());
        Debug.Log("[REF_A] записано " + Out);
        EditorApplication.Exit(0);
    }

    static void Append(GameObject root, string[] names, string header)
    {
        R.AppendLine("[" + header + "]");
        foreach (var n in names)
        {
            var t = Find(root, n);
            if (t == null) { R.AppendLine(n + " НЕТ"); continue; }
            Vector3 e = t.localRotation.eulerAngles;
            float x = e.x > 180f ? e.x - 360f : e.x;
            float y = e.y > 180f ? e.y - 360f : e.y;
            float z = e.z > 180f ? e.z - 360f : e.z;
            R.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0} {1:F4} {2:F4} {3:F4} | parent={4}",
                n, x * Mathf.Deg2Rad, y * Mathf.Deg2Rad, z * Mathf.Deg2Rad,
                t.parent != null ? t.parent.name : "—"));
        }
    }
    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
