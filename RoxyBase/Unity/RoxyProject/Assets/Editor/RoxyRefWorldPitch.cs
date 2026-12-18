using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Считает МИРОВЫЕ (от гравитации) углы наклона Chest/Neck/Head по логам REF_A и REF_B.</summary>
public static class RoxyRefWorldPitch
{
    const string Scene = "Assets/Scenes/CloneIdleV2.unity";
    const string Out = @"C:\SAIRON\RoxyBase\Docs\ref_world_pitch.log";
    static readonly string[] Track = { "Chest", "Neck", "Head" };
    static readonly StringBuilder R = new StringBuilder();

    [MenuItem("Roxy/Мировые углы REF_A/REF_B")]
    public static void Run()
    {
        R.Clear();
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var clone = GameObject.Find("ROXY_CLONE_IDLE");
        var clip = clone.GetComponent<RoxyIdleClonePlayer>().idleClip;

        // REF_A: эталон из клипа? Нет: REF_A — из ref_pose.log (снят в ROXY_REF_POSE, то же тело).
        // Применяем локальные углы из лога к клону (тело то же) и читаем мировой наклон.
        R.AppendLine("# МИРОВЫЕ углы наклона корпуса (ось гравитации). X-сагитталь: atan2(up.z, |up.y|)");
        R.AppendLine("# получены применением локальных углов из Docs/ref_pose.log и Docs/ref_pose_B.log на тело Roxy");
        Measure(clone, @"C:\SAIRON\RoxyBase\Docs\ref_pose.log", "REF_A");
        Measure(clone, @"C:\SAIRON\RoxyBase\Docs\ref_pose_B.log", "REF_B");
        Directory.CreateDirectory(Path.GetDirectoryName(Out));
        File.WriteAllText(Out, R.ToString());
        Debug.Log("[REFPITCH] " + Out);
        EditorApplication.Exit(0);
    }

    static void Measure(GameObject clone, string log, string name)
    {
        // сброс к кадру покоя, потом применяем
        var clip = clone.GetComponent<RoxyIdleClonePlayer>().idleClip;
        clip.SampleAnimation(clone, 0f);
        var lines = File.ReadAllLines(log, Encoding.UTF8);
        var names = new[] { "Hips", "Spine", "Chest", "Neck", "Head",
            "Left Shoulder", "Right Shoulder", "Left Arm", "Right Arm", "Left Elbow", "Right Elbow", "Left Hand", "Right Hand" };
        foreach (var l in lines)
        {
            if (l.StartsWith("#") || !l.Contains(" parent=")) continue;
            string nm = null;
            foreach (var n in names) if (l.StartsWith(n + " ")) { nm = n; break; }
            if (nm == null) continue;
            var rest = l.Substring(nm.Length + 1).Split('|')[0].Trim().Split(' ');
            var t = Find(clone.transform, nm);
            if (t == null) continue;
            t.localRotation = Quaternion.Euler(
                float.Parse(rest[0], CultureInfo.InvariantCulture) * Mathf.Rad2Deg,
                float.Parse(rest[1], CultureInfo.InvariantCulture) * Mathf.Rad2Deg,
                float.Parse(rest[2], CultureInfo.InvariantCulture) * Mathf.Rad2Deg);
        }
        Physics.SyncTransforms();
        R.AppendLine("[" + name + "]");
        foreach (var j in Track)
        {
            var t = Find(clone.transform, j);
            if (t == null) continue;
            Vector3 up = t.up;
            float pitch = Mathf.Atan2(up.z, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
            float roll = Mathf.Atan2(up.x, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
            R.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0}: pitch_fwd={1:F2}° (ровно={2}) roll={3:F2}°", j, pitch, (j == "Chest" ? "0" : "как есть"), roll));
        }
    }
    static Transform Find(Transform root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
