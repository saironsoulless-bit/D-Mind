using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyGroundProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/ground_tilt.log";

    [MenuItem("Roxy/Наклон опоры")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); bal.EnsureInit();

        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");

        Line($"# НАКЛОН ОПОРЫ  {DateTime.Now:HH:mm:ss}");
        Line("");
        Line($"стопа L: pos=({lf.position.x:F3},{lf.position.y:F3},{lf.position.z:F3})");
        Line($"стопа R: pos=({rf.position.x:F3},{rf.position.y:F3},{rf.position.z:F3})");

        // что попадает в рейкаст
        foreach (var f in new[] { lf, rf })
        {
            Line("");
            Line($"=== рейкаст из {f.name} ===");
            var origin = f.position + Vector3.up * 0.5f;
            var hits = Physics.RaycastAll(origin, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore);
            Line($"  попаданий: {hits.Length}");
            foreach (var h in hits)
                Line($"    {h.collider.name}: dist={h.distance:F4} normal={h.normal} " +
                     $"point=({h.point.x:F3},{h.point.y:F3},{h.point.z:F3})");
        }

        // что вернёт MeasureGroundTilt
        bal.MeasureGroundTilt();
        Line("");
        Line($"MeasureGroundTilt: вперёд={bal.groundTiltFwd:F2}° вбок={bal.groundTiltSide:F2}°");
        Line("  (на ровном полу должно быть 0/0)");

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