using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ МЕШ ПОД ПОЛОМ, ХОТЯ КОЛЛАЙДЕРЫ НА ПОЛУ.
///
/// Проверяем: коллайдер каждой кости против её части меша В МОМЕНТ ЛЕЖАНИЯ.
/// Если коллайдер на полу, а меш ниже — значит коллайдер мал для этой позы.
/// </summary>
public static class RoxyWhyProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/why_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Почему меш под полом")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОЧЕМУ МЕШ ПОД ПОЛОМ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        rig.SetFrozen(false);
        mus.RelaxAll();
        for (int i = 0; i < 300; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var bones = smr.bones;
        var mesh = smr.sharedMesh;
        var weights = mesh.boneWeights;

        smr.forceMatrixRecalculationPerRender = true;
        var baked = new Mesh();
        smr.BakeMesh(baked, true);
        var vs = baked.vertices;
        var m = smr.transform.localToWorldMatrix;

        // по каждой кости: низ меша и низ коллайдера
        var meshMin = new Dictionary<int, float>();
        var meshCnt = new Dictionary<int, int>();
        int n = Mathf.Min(vs.Length, weights.Length);
        for (int i = 0; i < n; i++)
        {
            Vector3 w = m.MultiplyPoint3x4(vs[i]);
            var bw = weights[i];
            int best = bw.boneIndex0; float bv = bw.weight0;
            if (bw.weight1 > bv) { bv = bw.weight1; best = bw.boneIndex1; }
            if (bw.weight2 > bv) { bv = bw.weight2; best = bw.boneIndex2; }
            if (bw.weight3 > bv) { bv = bw.weight3; best = bw.boneIndex3; }

            if (!meshMin.ContainsKey(best) || w.y < meshMin[best]) meshMin[best] = w.y;
            if (w.y < -0.005f) meshCnt[best] = meshCnt.TryGetValue(best, out var c) ? c + 1 : 1;
        }
        UnityEngine.Object.DestroyImmediate(baked);

        Line("");
        Line($"{"кость",-24} | {"меш Y",8} | {"колл. Y",8} | {"разрыв",8} | {"верт",5} | проблема");

        foreach (var kv in meshMin.OrderBy(k => k.Value).Take(18))
        {
            int b = kv.Key;
            if (b < 0 || b >= bones.Length || bones[b] == null) continue;
            var bone = bones[b];

            // низ коллайдера
            float colMin = float.MaxValue;
            bool has = false;
            foreach (var c in bone.GetComponents<Collider>())
            {
                if (!c.enabled) continue;
                has = true;
                colMin = Mathf.Min(colMin, c.bounds.min.y);
            }
            if (!has) colMin = float.NaN;

            float gap = has ? (kv.Value - colMin) : float.NaN;
            int cnt = meshCnt.TryGetValue(b, out var cc2) ? cc2 : 0;

            string prob = "";
            if (!has) prob = "НЕТ КОЛЛАЙДЕРА";
            else if (gap < -0.02f) prob = $"меш ниже коллайдера на {-gap * 100:F1} см";

            Line($"{bone.name,-24} | {kv.Value,8:F4} | {colMin,8:F4} | {gap,8:F4} | {cnt,5} | {prob}");
        }

        // сводка
        Line("");
        int totalBelow = 0;
        foreach (var kv in meshCnt) totalBelow += kv.Value;
        Line($"всего вершин под полом: {totalBelow}");
        Line($"костей без коллайдера среди провалившихся: " +
             string.Join(", ", meshCnt.Keys.Where(b => b >= 0 && b < bones.Length && bones[b] != null &&
                 bones[b].GetComponents<Collider>().Length == 0)
                 .Select(b => bones[b].name)));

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