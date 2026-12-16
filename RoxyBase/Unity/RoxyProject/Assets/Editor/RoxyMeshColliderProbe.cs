using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРОВЕРКА ВЫПУКЛЫХ МЕШЕЙ КОЛЛАЙДЕРОВ.
///
/// Кисть в центре груди не даёт проникновения, хотя слой работает и
/// IgnoreCollision = false. Значит MeshCollider кисти «пустой» —
/// оболочка вырождена (нулевой объём, все вершины в одной точке и т.п.).
/// </summary>
public static class RoxyMeshColliderProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/mesh_colliders.log";

    [MenuItem("Roxy/Проверка мешей коллайдеров")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        Line($"# МЕШИ КОЛЛАЙДЕРОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line($"{"кость",-24} | {"верш.",6} | {"треуг",6} | {"размер меша",22} | {"convex",7} | статус");

        int bad = 0, ok = 0;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            var mc = rb.GetComponent<MeshCollider>();
            if (mc == null) continue;

            string status = "ок";
            int vc = 0, tc = 0;
            Vector3 size = Vector3.zero;

            if (mc.sharedMesh == null)
            {
                status = "МЕШ НЕТ";
                bad++;
            }
            else
            {
                vc = mc.sharedMesh.vertexCount;
                tc = mc.sharedMesh.triangles.Length / 3;
                size = mc.sharedMesh.bounds.size;

                if (vc < 4) { status = "МАЛО ВЕРШИН"; bad++; }
                else if (tc < 4) { status = "МАЛО ТРЕУГОЛЬНИКОВ"; bad++; }
                else if (size.magnitude < 0.0001f) { status = "ВЫРОЖДЕН"; bad++; }
                else ok++;
            }

            if (status != "ок" || rb.name.Contains("Hand") || rb.name.Contains("Chest") ||
                rb.name.Contains("Arm") || rb.name.Contains("Hips"))
                Line($"{rb.name,-24} | {vc,6} | {tc,6} | " +
                     $"({size.x:F3},{size.y:F3},{size.z:F3})".PadRight(22) + " | " +
                     $"{(mc.convex ? "да" : "НЕТ"),7} | {status}");
        }

        Line("");
        Line($"ИТОГО: ок {ok}, плохих {bad}");

        // отдельно: проверить геометрию кисти
        Line("");
        Line("=== ГЕОМЕТРИЯ КИСТИ ===");
        var hand = Find(root, "Left Hand");
        if (hand != null)
        {
            var mc = hand.GetComponent<MeshCollider>();
            if (mc != null && mc.sharedMesh != null)
            {
                var m = mc.sharedMesh;
                Line($"  вершин: {m.vertexCount}");
                Line($"  треугольников: {m.triangles.Length / 3}");
                Line($"  bounds: center={m.bounds.center} size={m.bounds.size}");
                Line($"  convex: {mc.convex}");

                // первые 5 вершин
                var vs = m.vertices;
                Line("  первые вершины:");
                for (int i = 0; i < Mathf.Min(5, vs.Length); i++)
                    Line($"    [{i}] {vs[i]}");

                // проверить, есть ли объём
                if (vs.Length > 0)
                {
                    Vector3 mn = vs[0], mx = vs[0];
                    foreach (var v in vs) { mn = Vector3.Min(mn, v); mx = Vector3.Max(mx, v); }
                    Line($"  реальный габарит вершин: {mx - mn}");
                }
            }
        }

        // сравнить с рабочей костью
        Line("");
        Line("=== ДЛЯ СРАВНЕНИЯ: ГРУДЬ ===");
        var chest = Find(root, "Chest");
        if (chest != null)
        {
            var mc = chest.GetComponent<MeshCollider>();
            if (mc != null && mc.sharedMesh != null)
            {
                var m = mc.sharedMesh;
                Line($"  вершин: {m.vertexCount}, треугольников: {m.triangles.Length / 3}");
                Line($"  bounds size: {m.bounds.size}");
            }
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