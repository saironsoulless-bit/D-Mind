using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ГДЕ РЕАЛЬНО ПЛИТЫ: проверяем их мировые координаты и положение относительно пола.
/// </summary>
public static class RoxyPlateProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/plate_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Где плиты")]
    public static void Run()
    {
        R.Clear();
        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();
        rig.SetFrozen(true);
        Physics.SyncTransforms();

        Line($"# ГДЕ ПЛИТЫ  {DateTime.Now:HH:mm:ss}");
        Line($"пол верх Y=0");

        foreach (var side in new[] { "Left", "Right" })
        {
            var foot = Find(root, $"{side} Foot");
            var toe = Find(root, $"{side} Toe");
            Line("");
            Line($"=== {side} ===");
            Line($"  кость Foot: pos=({foot.position.x:F3},{foot.position.y:F3},{foot.position.z:F3})");
            if (toe != null)
                Line($"  кость Toe : pos=({toe.position.x:F3},{toe.position.y:F3},{toe.position.z:F3})");

            // искать держатели плит
            foreach (var nm in new[] { foot.name + "_HeelPlate", foot.name + "_ToePlate",
                                        foot.name + "_Sole" })
            {
                var h = root.transform.Find(nm);
                if (h == null) h = Find(root, nm);
                if (h == null) continue;
                var c = h.GetComponent<Collider>();
                if (c == null) continue;
                var b = c.bounds;
                Line($"  {nm}:");
                Line($"    позиция=({h.position.x:F3},{h.position.y:F3},{h.position.z:F3})");
                Line($"    bounds: X[{b.min.x:F3}..{b.max.x:F3}] Y[{b.min.y:F4}..{b.max.y:F4}] " +
                     $"Z[{b.min.z:F3}..{b.max.z:F3}]");
                Line($"    размер: {b.size.x:F3} x {b.size.y:F3} x {b.size.z:F3}");
                Line($"    низ над полом: {b.min.y * 100:F2} см {(b.min.y < -0.005f ? "<-- ПОД ПОЛОМ" : "")}");
            }

            // все коллайдеры на кости стопы
            var cols = foot.GetComponents<Collider>();
            Line($"  коллайдеров на кости Foot: {cols.Length}");
        }

        // все объекты с коллайдером в сцене
        Line("");
        Line("=== ВСЕ ОБЪЕКТЫ С КОЛЛАЙДЕРОМ (кроме персонажа) ===");
        foreach (var c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c.transform.IsChildOf(root.transform)) continue;
            Line($"  {c.name}: min.y={c.bounds.min.y:F3}");
        }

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