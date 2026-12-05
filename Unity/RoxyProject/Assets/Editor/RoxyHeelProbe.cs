using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ГЕОМЕТРИЯ ПЯТКИ И ПОДОШВЫ.
///
/// Кость стопы повёрнута (идёт вниз-вперёд к носку). BoxCollider выровнен
/// по ЛОКАЛЬНЫМ осям кости, значит плита НАКЛОНЕНА относительно пола:
/// один её край выше, другой ниже. Проверяем это числами.
/// </summary>
public static class RoxyHeelProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/heel_probe.log";

    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Геометрия пятки")]
    public static void Run()
    {
        R.Clear();
        Line($"# ГЕОМЕТРИЯ ПЯТКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RoxyRagdollHelper>() != null ? root : root;
        var rigComp = root.GetComponent<RagdollRig>();
        rigComp.EnsureInit();
        rigComp.SetFrozen(true);
        Physics.SyncTransforms();

        foreach (var side in new[] { "Left", "Right" })
        {
            var foot = Find(root, $"{side} Foot");
            if (foot == null) continue;

            Line("");
            Line($"=== {side} FOOT ===");
            Line($"  позиция: ({foot.position.x:F3}, {foot.position.y:F3}, {foot.position.z:F3})");
            Line($"  локальные оси в мире:");
            Line($"    up    = {foot.up}");
            Line($"    right = {foot.right}");
            Line($"    fwd   = {foot.forward}");

            // насколько локальная Y наклонена от мировой вертикали
            float tiltFromUp = Vector3.Angle(foot.up, Vector3.up);
            Line($"  НАКЛОН локальной Y от вертикали: {tiltFromUp:F1}°");

            // коллайдеры
            var cols = foot.GetComponentsInChildren<Collider>();
            Line($"  коллайдеров: {cols.Length}");
            foreach (var c in cols)
            {
                var b = c.bounds;
                Line($"    {c.GetType().Name}: min=({b.min.x:F3},{b.min.y:F4},{b.min.z:F3}) " +
                     $"max=({b.max.x:F3},{b.max.y:F4},{b.max.z:F3}) size=({b.size.x:F3},{b.size.y:F3},{b.size.z:F3})");

                if (c is BoxCollider bc)
                {
                    // углы коробки в мире
                    Vector3 half = bc.size * 0.5f;
                    Vector3 ctr = foot.TransformPoint(bc.center);
                    float minY = float.MaxValue, maxY = float.MinValue;
                    for (int ix = -1; ix <= 1; ix += 2)
                        for (int iy = -1; iy <= 1; iy += 2)
                            for (int iz = -1; iz <= 1; iz += 2)
                            {
                                Vector3 local = bc.center + Vector3.Scale(half, new Vector3(ix, iy, iz));
                                float wy = foot.TransformPoint(local).y;
                                minY = Mathf.Min(minY, wy);
                                maxY = Mathf.Max(maxY, wy);
                            }
                    Line($"      углы коробки по Y: {minY:F4} .. {maxY:F4} (разброс {(maxY - minY) * 100:F1} см)");
                    Line($"      => плита {(maxY - minY > 0.01f ? "НАКЛОНЕНА" : "ровная")}");
                }
            }

            // вершины стопы: пятка (позади лодыжки) и носок
            var toe = Find(root, $"{side} Toe");
            var verts = VertsBySkin(root, new HashSet<string> { foot.name, toe != null ? toe.name : foot.name });
            if (verts.Count > 0 && toe != null)
            {
                Vector3 fwd = (toe.position - foot.position); fwd.y = 0f; fwd.Normalize();
                var heel = new List<Vector3>();
                var front = new List<Vector3>();
                foreach (var v in verts)
                {
                    float d = Vector3.Dot(v - foot.position, fwd);
                    if (d < 0f) heel.Add(v); else front.Add(v);
                }
                if (heel.Count > 0)
                    Line($"  ПЯТКА: {heel.Count} вершин, низ Y={MinY(heel):F4}");
                if (front.Count > 0)
                    Line($"  НОСОК: {front.Count} вершин, низ Y={MinY(front):F4}");
                Line($"  вся стопа: низ Y={MinY(verts):F4}, верх Y={MaxY(verts):F4}");
            }
        }

        // ---------- после падения ----------
        Line("");
        Line("=== ПОСЛЕ ПАДЕНИЯ (10 с) ===");
        rigComp.SetFrozen(false);
        for (int i = 0; i < 600; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        foreach (var side in new[] { "Left", "Right" })
        {
            var foot = Find(root, $"{side} Foot");
            if (foot == null) continue;
            var c = foot.GetComponentInChildren<Collider>();
            Line($"  {side} Foot: коллайдер min.y={c?.bounds.min.y:F4}");
        }

        int below = 0;
        string worst = "-"; float worstY = 0f;
        foreach (var rb in rigComp.bodies)
        {
            if (rb == null) continue;
            var c = rb.GetComponent<Collider>();
            if (c == null || !c.enabled) continue;
            if (c.bounds.min.y < -0.01f)
            {
                below++;
                if (c.bounds.min.y < worstY) { worstY = c.bounds.min.y; worst = rb.name; }
            }
        }
        Line($"  костей под полом: {below}, хуже всех {worst} на {worstY:F4}");

        Physics.simulationMode = SimulationMode.FixedUpdate;

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float MinY(List<Vector3> v) { float m = float.MaxValue; foreach (var p in v) m = Mathf.Min(m, p.y); return m; }
    static float MaxY(List<Vector3> v) { float m = float.MinValue; foreach (var p in v) m = Mathf.Max(m, p.y); return m; }

    static List<Vector3> VertsBySkin(GameObject root, HashSet<string> names)
    {
        var result = new List<Vector3>();
        foreach (var sm in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (sm == null || !sm.enabled || sm.sharedMesh == null) continue;
            sm.forceMatrixRecalculationPerRender = true;
            var bones = sm.bones; var weights = sm.sharedMesh.boneWeights;
            if (bones == null || weights == null) continue;
            var wanted = new HashSet<int>();
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && names.Contains(bones[i].name)) wanted.Add(i);
            if (wanted.Count == 0) continue;
            var baked = new Mesh(); sm.BakeMesh(baked, true);
            var vs = baked.vertices; var m = sm.transform.localToWorldMatrix;
            int n = Mathf.Min(vs.Length, weights.Length);
            for (int i = 0; i < n; i++)
            {
                var bw = weights[i];
                int best = -1; float bestW = 0f;
                if (bw.weight0 > bestW) { bestW = bw.weight0; best = bw.boneIndex0; }
                if (bw.weight1 > bestW) { bestW = bw.weight1; best = bw.boneIndex1; }
                if (bw.weight2 > bestW) { bestW = bw.weight2; best = bw.boneIndex2; }
                if (bw.weight3 > bestW) { bestW = bw.weight3; best = bw.boneIndex3; }
                if (best >= 0 && wanted.Contains(best)) result.Add(m.MultiplyPoint3x4(vs[i]));
            }
            UnityEngine.Object.DestroyImmediate(baked);
        }
        return result;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}

/// <summary>Заглушка, чтобы не ломать компиляцию.</summary>
public class RoxyRagdollHelper : MonoBehaviour { }