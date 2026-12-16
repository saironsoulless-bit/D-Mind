using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// МЕШ ПРОТИВ ПОЛА.
///
/// Раньше я мерил только коллайдеры — они могут быть на полу, а ВИДИМЫЙ МЕШ
/// при этом уходить под пол. Заказчик видит именно меш.
/// Здесь считаем реальные вершины меша ниже уровня пола.
/// </summary>
public static class RoxyMeshFloorProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/mesh_floor.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Меш против пола")]
    public static void Run()
    {
        R.Clear();
        Line($"# МЕШ ПРОТИВ ПОЛА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr == null) { Line("нет SkinnedMeshRenderer"); EditorApplication.Exit(1); return; }
        Line($"меш: {smr.name}, вершин {smr.sharedMesh.vertexCount}");

        void Report(string label)
        {
            smr.forceMatrixRecalculationPerRender = true;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var vs = baked.vertices;
            var m = smr.transform.localToWorldMatrix;

            int below = 0;
            float minY = float.MaxValue;
            Vector3 minV = Vector3.zero;
            for (int i = 0; i < vs.Length; i++)
            {
                Vector3 w = m.MultiplyPoint3x4(vs[i]);
                if (w.y < minY) { minY = w.y; minV = w; }
                if (w.y < -0.005f) below++;
            }
            UnityEngine.Object.DestroyImmediate(baked);

            Line($"  {label}: низ меша Y={minY:F4} ({minV.x:F2},{minV.z:F2}), " +
                 $"вершин под полом: {below} из {vs.Length}");
            if (below > 0) Line($"    <-- МЕШ ПОД ПОЛОМ на {(-minY) * 100:F1} см");
        }

        Line("");
        Line("=== СТОЯ (фиксатор) ===");
        rig.SetFrozen(true);
        Physics.SyncTransforms();
        Report("стоит");

        Line("");
        Line("=== ПАДЕНИЕ ===");
        rig.SetFrozen(false);
        mus.RelaxAll();
        for (int i = 0; i < 300; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Report("лежит 5 с");

        Line("");
        Line("=== ГДЕ ПЛИТЫ ===");
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.Contains("Plate")) continue;
            var c = t.GetComponent<Collider>();
            if (c == null) continue;
            Line($"  {t.name}: pos=({t.position.x:F3},{t.position.y:F3},{t.position.z:F3}) " +
                 $"minY={c.bounds.min.y:F4} maxY={c.bounds.max.y:F4} " +
                 $"size=({c.bounds.size.x:F3},{c.bounds.size.y:F3},{c.bounds.size.z:F3})");
            Line($"    локальный масштаб: {t.lossyScale}");
            Line($"    поворот в мире: up={t.up}, fwd={t.forward}");
        }

        Line("");
        Line("=== КОСТИ СТОП ===");
        foreach (var nm in new[] { "Left Foot", "Right Foot", "Left Toe", "Right Toe" })
        {
            var t = Find(root, nm);
            if (t == null) continue;
            Line($"  {nm}: pos=({t.position.x:F3},{t.position.y:F3},{t.position.z:F3}) " +
                 $"up={t.up}");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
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