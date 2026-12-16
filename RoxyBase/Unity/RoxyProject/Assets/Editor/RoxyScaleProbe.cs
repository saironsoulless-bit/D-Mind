using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyScaleProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/scale_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Проверка масштаба")]
    public static void Run()
    {
        R.Clear();
        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var foot = Find(root, "Left Foot");
        var arm = Find(root, "Armature");

        Line($"root.lossyScale = {root.transform.lossyScale}");
        Line($"Armature.lossyScale = {(arm != null ? arm.lossyScale.ToString() : "?")}");
        Line($"Left Foot.lossyScale = {foot.lossyScale}");

        var sphs = foot.GetComponents<SphereCollider>();
        Line($"сфер на Left Foot: {sphs.Length}");
        if (sphs.Length > 0)
        {
            var s0 = sphs[0];
            Line($"  первая: radius={s0.radius} center={s0.center}");
            Line($"  bounds: {s0.bounds.size} (мир)");
            Line($"  radius * lossyScale.y = {s0.radius * foot.lossyScale.y:F5} м");
            Line($"  bounds.size.y/2 = {s0.bounds.size.y * 0.5f:F5} м");
        }

        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (var s in sphs)
        {
            minY = Mathf.Min(minY, s.bounds.min.y);
            maxY = Mathf.Max(maxY, s.bounds.max.y);
        }
        Line($"  все сферы по Y: {minY:F4} .. {maxY:F4}");
        Line($"  подошва должна быть на Y=0.0886 (позиция кости)");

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