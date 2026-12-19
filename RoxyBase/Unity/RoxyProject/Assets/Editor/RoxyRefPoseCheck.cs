using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ШАГ 0 (числовая часть): применить IDLE-клип к ДВУМ ригам и сравнить наклон:
///   A) тело из тренировочной сцены (Stage15_Ragdoll, то, на чём учили),
///   B) клон из сцены плеера (CloneIdleV2, то, что видит заказчик).
/// Если на тренировочном теле наклон ~1°, а на клоне ~23° — баг в плеере (иерархия клона),
/// а не в конвертере клипа.
/// </summary>
public static class RoxyRefPoseCheck
{
    const string Out = @"C:\SAIRON\RoxyBase\Docs\ref_pose_check.log";
    static readonly string[] J13 = { "Hips", "Spine", "Chest", "Neck", "Head",
        "Left Shoulder", "Right Shoulder", "Left Arm", "Right Arm",
        "Left Elbow", "Right Elbow", "Left Hand", "Right Hand" };
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[RPC] " + s); }

    [MenuItem("Roxy/Проверка чистого референса на двух ригах")]
    public static void Run()
    {
        R.Clear();
        L("# ПРОВЕРКА РЕФЕРЕНСА (IDLE кадр 0) на двух ригах " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        L("");
        Check("A) тренировочное тело", "Assets/Scenes/Stage15_Ragdoll.unity", "ROXY_MASTER");
        Check("B) клон из плеера", "Assets/Scenes/CloneIdleV2.unity", "ROXY_CLONE_IDLE");
        Directory.CreateDirectory(Path.GetDirectoryName(Out));
        File.WriteAllText(Out, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Check(string label, string scene, string rootName)
    {
        EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
        var root = GameObject.Find(rootName);
        if (root == null) { L(label + ": НЕТ " + rootName); return; }
        var bones = new Transform[13];
        for (int i = 0; i < 13; i++) bones[i] = Find(root.transform, J13[i]);
        var frame = RoxyIdleClip.Frame(0);

        // запоминаем rest-локальные и ставим клип
        L($"=== {label} ({rootName}) ===");
        var arm = Find(root.transform, "Armature");
        if (arm != null) L("  Armature localRot euler=(" + E(arm.localRotation) + "), worldRot euler=(" + E(arm.rotation) + ")");
        for (int i = 0; i < 13; i++)
        {
            if (bones[i] == null) continue;
            bones[i].localRotation = Quaternion.Euler(frame[i][0] * Mathf.Rad2Deg,
                frame[i][1] * Mathf.Rad2Deg, frame[i][2] * Mathf.Rad2Deg);
        }
        Physics.SyncTransforms();
        var hips = bones[0]; var chest = bones[2];
        if (hips == null || chest == null) { L("  нет Hips/Chest"); return; }
        Vector3 up = (chest.position - hips.position).normalized;
        float tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
        // боковой крен корпуса (Z-ось мира)
        float side = Mathf.Atan2(up.x, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
        float fwd = Mathf.Atan2(up.z, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
        L(string.Format(CultureInfo.InvariantCulture,
            "  после клипа: таз=({0:F3},{1:F3},{2:F3}) наклон корпуса={3:F2}°, вперёд={4:F2}°, вбок={5:F2}°",
            hips.position.x, hips.position.y, hips.position.z, tilt, fwd, side));
        // мировые оси ключевых костей
        foreach (var nm in new[] { "Hips", "Chest", "Neck", "Head" })
        {
            var t = Find(root.transform, nm);
            if (t == null) continue;
            Vector3 u = t.up;
            L(string.Format(CultureInfo.InvariantCulture,
                "    {0,-6} world up=({1:F2},{2:F2},{3:F3})", nm, u.x, u.y, u.z));
        }
        L("");
    }

    static string E(Quaternion q) { var e = q.eulerAngles; return string.Format(CultureInfo.InvariantCulture, "{0:F2},{1:F2},{2:F2}", e.x, e.y, e.z); }
    static Transform Find(Transform root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
