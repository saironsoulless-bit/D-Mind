using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТОЧНЫЙ ЗАМЕР: какие КОСТИ дают меш под полом.
/// Группируем вершины по доминирующей кости и считаем погружение.
/// </summary>
public static class RoxyBoneMeshProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/bone_mesh.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Меш по костям")]
    public static void Run()
    {
        R.Clear();
        Line($"# МЕШ ПО КОСТЯМ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var bones = smr.bones;
        var mesh = smr.sharedMesh;
        var weights = mesh.boneWeights;
        Line($"меш {smr.name}: вершин {mesh.vertexCount}, костей {bones.Length}");

        void Report(string label)
        {
            smr.forceMatrixRecalculationPerRender = true;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var vs = baked.vertices;
            var m = smr.transform.localToWorldMatrix;

            // по костям: минимальная Y и число вершин под полом
            var minY = new Dictionary<int, float>();
            var cnt = new Dictionary<int, int>();
            int totalBelow = 0;
            float globalMin = float.MaxValue;

            int n = Mathf.Min(vs.Length, weights.Length);
            for (int i = 0; i < n; i++)
            {
                Vector3 w = m.MultiplyPoint3x4(vs[i]);
                if (w.y < globalMin) globalMin = w.y;

                var bw = weights[i];
                int best = bw.boneIndex0; float bwv = bw.weight0;
                if (bw.weight1 > bwv) { bwv = bw.weight1; best = bw.boneIndex1; }
                if (bw.weight2 > bwv) { bwv = bw.weight2; best = bw.boneIndex2; }
                if (bw.weight3 > bwv) { bwv = bw.weight3; best = bw.boneIndex3; }

                if (!minY.ContainsKey(best) || w.y < minY[best]) minY[best] = w.y;
                if (w.y < -0.005f)
                {
                    totalBelow++;
                    cnt[best] = cnt.TryGetValue(best, out var c) ? c + 1 : 1;
                }
            }
            UnityEngine.Object.DestroyImmediate(baked);

            Line("");
            Line($"=== {label} ===");
            Line($"  низ меша Y={globalMin:F4}, вершин под полом {totalBelow} из {n}");

            if (totalBelow > 0)
            {
                Line($"  {"кость",-28} | {"верт.",6} | {"низ Y",8}");
                foreach (var kv in cnt.OrderByDescending(k => k.Value).Take(15))
                {
                    string bn = (kv.Key >= 0 && kv.Key < bones.Length && bones[kv.Key] != null)
                        ? bones[kv.Key].name : "?";
                    Line($"  {bn,-28} | {kv.Value,6} | {minY[kv.Key],8:F4}");
                }
            }
        }

        Line("");
        Line("--- СТОИТ (фиксатор) ---");
        rig.SetFrozen(true);
        Physics.SyncTransforms();
        Report("стоит");

        Line("");
        Line("--- ЛЕЖИТ 5 с (мышцы расслаблены) ---");
        rig.SetFrozen(false);
        mus.RelaxAll();
        for (int i = 0; i < 300; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Report("лежит");

        // плиты: реальные размеры
        Line("");
        Line("=== ПЛИТЫ: реальная геометрия ===");
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.Contains("Plate")) continue;
            var c = t.GetComponent<Collider>();
            if (c == null) continue;
            var b = c.bounds;
            Line($"  {t.name}:");
            Line($"    up={t.up}  (должно быть (0,1,0))");
            Line($"    наклон от вертикали: {Vector3.Angle(t.up, Vector3.up):F1}°");
            Line($"    размер в мире: ({b.size.x:F3}, {b.size.y:F3}, {b.size.z:F3})");
            Line($"    низ Y={b.min.y:F4}");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}