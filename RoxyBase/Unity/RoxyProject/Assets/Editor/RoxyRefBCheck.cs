using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Проверка REF_B: применить углы из Docs/ref_pose_B.log на клон и сверить позу.</summary>
public static class RoxyRefBCheck
{
    const string Scene = "Assets/Scenes/CloneIdleV2.unity";
    const string Log = @"C:\SAIRON\RoxyBase\Docs\ref_pose_B.log";
    const string Out = @"C:\SAIRON\RoxyBase\Docs\ref_pose_B_check.log";
    static readonly StringBuilder R = new StringBuilder();
    static readonly string[] Names = { "Hips", "Spine", "Chest", "Neck", "Head",
        "Left Shoulder", "Right Shoulder", "Left Arm", "Right Arm", "Left Elbow", "Right Elbow", "Left Hand", "Right Hand" };

    [MenuItem("Roxy/Проверка REF_B: применить углы на клон")]
    public static void Run()
    {
        R.Clear();
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var clone = GameObject.Find("ROXY_CLONE_IDLE");
        var player = clone.GetComponent<RoxyIdleClonePlayer>();
        var clip = player.idleClip;

        // 1) эталон: кадр из клипа t=4.35
        clip.SampleAnimation(clone, 4.35f);
        var hips = Find(clone.transform, "Hips"); var chest = Find(clone.transform, "Chest");
        var lf = Find(clone.transform, "Left Foot"); var rf = Find(clone.transform, "Right Foot");
        var lt = Find(clone.transform, "Left Toe"); var rt = Find(clone.transform, "Right Toe");
        float tiltClip = Tilt(hips, chest);
        R.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "# эталон клипа t=4.35: наклон {0:F2}°, таз {1:F3}, подошвы L {2:F3} R {3:F3}",
            tiltClip, hips.position.y, Mathf.Min(lf.position.y, lt.position.y), Mathf.Min(rf.position.y, rt.position.y)));

        // 2) читаем лог и применяем локальные повороты (в порядке иерархии)
        var lines = File.ReadAllLines(Log, Encoding.UTF8);
        int applied = 0;
        foreach (var l in lines)
        {
            if (l.StartsWith("#") || !l.Contains(" parent=")) continue;
            // имена с пробелами (Left Shoulder) — определяем по префиксу
            string name = null;
            foreach (var n in Names) if (l.StartsWith(n + " ")) { name = n; break; }
            if (name == null) continue;
            var rest = l.Substring(name.Length + 1).Split('|')[0].Trim().Split(' ');
            var parts = new[] { name, rest[0], rest[1], rest[2] };
            float x = float.Parse(parts[1], CultureInfo.InvariantCulture);
            float y = float.Parse(parts[2], CultureInfo.InvariantCulture);
            float z = float.Parse(parts[3], CultureInfo.InvariantCulture);
            var t = Find(clone.transform, name);
            if (t == null) { R.AppendLine("нет кости " + name); continue; }
            t.localRotation = Quaternion.Euler(x * Mathf.Rad2Deg, y * Mathf.Rad2Deg, z * Mathf.Rad2Deg);
            applied++;
        }
        Physics.SyncTransforms();
        float tiltLog = Tilt(hips, chest);
        R.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "# применено углов: {0}; после применения: наклон {1:F2}°, таз {2:F3}, подошвы L {3:F3} R {4:F3}",
            applied, tiltLog, hips.position.y, Mathf.Min(lf.position.y, lt.position.y), Mathf.Min(rf.position.y, rt.position.y)));
        float dTilt = Mathf.Abs(tiltLog - tiltClip);
        float dHips = Mathf.Abs(hips.position.y - 0.865f);
        R.AppendLine($"# расхождение: наклон {dTilt:F2}°, таз {dHips:F3} м");
        R.AppendLine($"# ВЫВОД: {(dTilt < 0.5f && dHips < 0.01f ? "OK — поза читается без разрывов" : "ПЛОХО — поза расходится с кадром")}");
        Directory.CreateDirectory(Path.GetDirectoryName(Out));
        File.WriteAllText(Out, R.ToString());
        EditorApplication.Exit(0);
    }
    static float Tilt(Transform hips, Transform chest)
    {
        Vector3 up = (chest.position - hips.position).normalized;
        return Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
    }
    static Transform Find(Transform root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
