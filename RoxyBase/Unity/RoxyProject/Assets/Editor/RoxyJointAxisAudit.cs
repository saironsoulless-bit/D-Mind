using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Аудит ОСЕЙ и ЛИМИТОВ суставов: какие степени свободы реально приводятся.</summary>
public static class RoxyJointAxisAudit
{
    const string Scene = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string Out = @"C:\SAIRON\RoxyBase\Docs\ran20_joint_axes.log";
    static readonly string[] Target = { "Hips", "Spine", "Chest", "Neck", "Head",
        "Left Shoulder", "Right Shoulder", "Left Arm", "Right Arm", "Left Elbow", "Right Elbow",
        "Left leg", "Right leg", "Left Knee", "Right Knee", "Left Foot", "Right Foot", "Left Toe", "Right Toe" };
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[AX] " + s); }

    [MenuItem("Roxy/Аудит осей суставов")]
    public static void Run()
    {
        R.Clear();
        L("# АУДИТ ОСЕЙ/ЛИМИТОВ СУСТАВОВ " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        L("сустав | axis | XMotion | YMotion | ZMotion | limits X | limits Y | limits Z | drive");
        foreach (var n in Target)
        {
            var t = Find(root, n);
            if (t == null) { L(n + " НЕТ"); continue; }
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) { L($"{n,-14} (нет ConfigurableJoint)"); continue; }
            var lx = j.lowAngularXLimit; var hx = j.highAngularXLimit;
            var ly = j.angularYLimit; var lz = j.angularZLimit;
            L(string.Format(CultureInfo.InvariantCulture,
                "{0,-14} axis=({1:F2},{2:F2},{3:F2}) X={4,-5} Y={5,-5} Z={6,-5} limX=[{7:F0},{8:F0}] limY={9:F0} limZ={10:F0} drive={11}",
                n, j.axis.x, j.axis.y, j.axis.z, j.angularXMotion, j.angularYMotion, j.angularZMotion,
                lx.limit, hx.limit, ly.limit, lz.limit, j.rotationDriveMode));
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Out));
        File.WriteAllText(Out, R.ToString());
        EditorApplication.Exit(0);
    }
    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
