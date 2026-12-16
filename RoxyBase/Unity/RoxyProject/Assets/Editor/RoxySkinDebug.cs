using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxySkinDebug
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/skin_debug.log";

    [MenuItem("Roxy/Отладка кожи")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        Line($"# ОТЛАДКА КОЖИ  {DateTime.Now:HH:mm:ss}");

        var lf = Find(root, "Left Foot");
        Line("");
        Line($"Left Foot: pos=({lf.position.x:F3},{lf.position.y:F3},{lf.position.z:F3})");
        Line($"  forward={lf.forward}");
        Line($"  up={lf.up}");

        // повторить логику SenseFeet вручную
        Vector3 fwd = lf.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 outward = Vector3.left;

        float[] fwdOff = { -0.09f, 0.09f, 0f, 0f };
        float[] sideOff = { 0f, 0f, -0.05f, 0.05f };
        string[] znames = { "пятка", "носок", "внутр", "наружн" };

        Line("");
        Line("=== ЛУЧИ ИЗ ЗОН СТОПЫ L ===");
        for (int z = 0; z < 4; z++)
        {
            Vector3 p = lf.position + fwd * fwdOff[z] + outward * sideOff[z] + Vector3.up * 0.02f;
            Line($"  {znames[z]}: origin=({p.x:F3},{p.y:F3},{p.z:F3})");

            var hits = Physics.RaycastAll(p, Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore);
            Line($"    попаданий: {hits.Length}");
            foreach (var h in hits)
                Line($"      {h.collider.name}: dist={h.distance:F4} " +
                     $"bounds.min.y={h.collider.bounds.min.y:F3} " +
                     $"point=({h.point.x:F3},{h.point.y:F3},{h.point.z:F3})");
        }

        // проверить, что пол вообще есть
        Line("");
        Line("=== ПОЛ ===");
        var floor = GameObject.Find("Floor");
        if (floor != null)
        {
            var fc = floor.GetComponent<Collider>();
            Line($"  Floor: {(fc != null ? fc.GetType().Name : "нет коллайдера")}");
            if (fc != null)
                Line($"  bounds: min.y={fc.bounds.min.y:F3} max.y={fc.bounds.max.y:F3}");
        }
        else Line("  Floor НЕ НАЙДЕН");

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