using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАДАНИЕ 1: снять REF_B из клона ROXY_CLONE_IDLE (клип R_Dwarf_Idle, loop 4.4 с).
/// Прогоняем клип, ищем кадр «естественного покоя» (ориентир t≈4 c): опора на
/// одну ногу, минимальная скорость изменения позы. Пишем Docs/ref_pose_B.log
/// тем же форматом, что REF_A (радианы, оси X/Y/Z), затем SetFrozen(true).
/// </summary>
public static class RoxyRefBCapture
{
    const string Scene = "Assets/Scenes/CloneIdleV2.unity";
    const string Out = @"C:\SAIRON\RoxyBase\Docs\ref_pose_B.log";
    static readonly string[] Body = { "Hips", "Spine", "Chest", "Neck", "Head" };
    static readonly string[] Arms = { "Left Shoulder", "Right Shoulder", "Left Arm", "Right Arm",
                                      "Left Elbow", "Right Elbow", "Left Hand", "Right Hand" };
    static readonly StringBuilder R = new StringBuilder();

    [MenuItem("Roxy/REF_B: снять из клона IDLE")]
    public static void Run()
    {
        R.Clear();
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var clone = GameObject.Find("ROXY_CLONE_IDLE");
        if (clone == null) { R.AppendLine("нет ROXY_CLONE_IDLE"); Finish(); return; }
        var player = clone.GetComponent<RoxyIdleClonePlayer>();
        var clip = player != null ? player.idleClip : null;
        if (clip == null) { R.AppendLine("нет клипа у RoxyIdleClonePlayer"); Finish(); return; }
        var root = clone.transform;
        R.AppendLine($"# клип: {clip.name}, длина {clip.length:F2} с");

        var lf = Find(root, "Left Foot"); var rf = Find(root, "Right Foot");
        var lt = Find(root, "Left Toe"); var rt = Find(root, "Right Toe");
        var hips = Find(root, "Hips");
        R.AppendLine("# t | LeftFootY RightFootY LeftToeY RightToeY | hipsY | speedDegPerSec | опора");

        float bestT = 4.0f, bestScore = float.MaxValue; string bestWhy = "";
        var sb = new StringBuilder();
        for (float t = 0.05f; t < clip.length; t += 0.1f)
        {
            clip.SampleAnimation(clone, t);
            float ly = lf != null ? lf.position.y : 0f;
            float ry = rf != null ? rf.position.y : 0f;
            float lty = lt != null ? lt.position.y : 0f;
            float rty = rt != null ? rt.position.y : 0f;
            float hy = hips != null ? hips.position.y : 0f;
            // скорость: максимальное изменение мирового поворота костей за 1/60 с
            float speedMax = 0f;
            if (t > 0.1f)
            {
                clip.SampleAnimation(clone, t - 1f / 60f);
                Snapshot(root);
                clip.SampleAnimation(clone, t);
                speedMax = MaxWorldRotSpeed(root);
            }
            else clip.SampleAnimation(clone, t);
            float groundL = Mathf.Min(ly, lty), groundR = Mathf.Min(ry, rty);
            // одна нога на полу, вторая поднята
            bool oneFoot = Mathf.Abs(groundL - groundR) > 0.02f;
            // стабильность: маленькая скорость
            float score = speedMax + (oneFoot ? 0f : 5f);
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0:F2} | {1:F3} {2:F3} {3:F3} {4:F3} | {5:F3} | {6:F1} | {7}",
                t, ly, ry, lty, rty, hy, speedMax, oneFoot ? "одна" : "две"));
            if (t >= 3.4f && score < bestScore) { bestScore = score; bestT = t; bestWhy = $"одна опора={oneFoot}, скорость={speedMax:F1}°/с"; }
        }
        R.Append(sb);

        // финальный кадр
        clip.SampleAnimation(clone, bestT);
        float gL = Mathf.Min(lf.position.y, lt.position.y), gR = Mathf.Min(rf.position.y, rt.position.y);
        R.AppendLine($"# ВЫБРАН КАДР t={bestT:F2} с ({bestWhy})");
        R.AppendLine($"# подошвы: левая {gL:F3} м, правая {gR:F3} м; разница {Mathf.Abs(gL - gR):F3} м");
        R.AppendLine("# формат: bone rotX_rad rotY_rad rotZ_rad | parent");
        R.AppendLine("# оси: X — САГИТТАЛЬ (кивок вперёд/назад), Y — вертикаль, Z — КРЕН ВБОК; локальные углы, радианы");
        Append(root, Body, "КОРПУС/ШЕЯ/ГОЛОВА");
        Append(root, Arms, "РУКИ");
        var chest = Find(root, "Chest");
        Vector3 up = (chest.position - hips.position).normalized;
        float tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
        R.AppendLine($"# контроль: наклон корпуса (Chest-Hips от вертикали) = {tilt:F2} град");
        R.AppendLine($"# таз высота = {hips.position.y:F3} м");
        R.AppendLine("# ИСТОЧНИК ИСТИНЫ для REF_B в обучении — только этот файл.");

        // заморозка после записи
        foreach (var rb in clone.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
        Physics.SyncTransforms();
        R.AppendLine("# после записи: SetFrozen(true)");

        Directory.CreateDirectory(Path.GetDirectoryName(Out));
        File.WriteAllText(Out, R.ToString());
        Debug.Log("[REF_B] записано " + Out + " t=" + bestT.ToString("F2"));
        EditorApplication.Exit(0);
    }

    static float MaxWorldRotSpeed(Transform root)
    {
        // сравниваем текущие мировые повороты с сохранёнными в статическом словаре
        float mx = 0f;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            Quaternion prev;
            if (_prev.TryGetValue(t, out prev))
            {
                float a = Quaternion.Angle(prev, t.rotation);
                if (a > mx) mx = a;
            }
        }
        return mx;
    }
    static readonly System.Collections.Generic.Dictionary<Transform, Quaternion> _prev = new System.Collections.Generic.Dictionary<Transform, Quaternion>();

    static void Snapshot(Transform root)
    {
        _prev.Clear();
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) _prev[t] = t.rotation;
    }

    static void Append(Transform root, string[] names, string header)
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
    static Transform Find(Transform root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Out));
        File.WriteAllText(Out, R.ToString());
        EditorApplication.Exit(0);
    }
}
