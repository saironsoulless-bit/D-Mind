using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// КОЛЛАЙДЕР ПРОТИВ МЕША.
///
/// Для каждой кости считаем габарит её части меша и сравниваем с радиусом
/// коллайдера. Если меш больше коллайдера — эта часть тела провалится,
/// потому что физика держит коллайдер, а видно меш.
/// </summary>
public static class RoxyFitProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/fit_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Коллайдер против меша")]
    public static void Run()
    {
        R.Clear();
        Line($"# КОЛЛАЙДЕР ПРОТИВ МЕША  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();
        rig.SetFrozen(true);
        Physics.SyncTransforms();

        var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var bones = smr.bones;
        var mesh = smr.sharedMesh;
        var weights = mesh.boneWeights;
        var verts = mesh.vertices;

        // габарит меша по каждой кости (в мировых координатах позы стоя)
        var mn = new Dictionary<int, Vector3>();
        var mx = new Dictionary<int, Vector3>();
        int n = Mathf.Min(verts.Length, weights.Length);
        var m = smr.transform.localToWorldMatrix;
        for (int i = 0; i < n; i++)
        {
            var bw = weights[i];
            int best = bw.boneIndex0; float bv = bw.weight0;
            if (bw.weight1 > bv) { bv = bw.weight1; best = bw.boneIndex1; }
            if (bw.weight2 > bv) { bv = bw.weight2; best = bw.boneIndex2; }
            if (bw.weight3 > bv) { bv = bw.weight3; best = bw.boneIndex3; }
            Vector3 w = m.MultiplyPoint3x4(verts[i]);
            if (!mn.ContainsKey(best)) { mn[best] = w; mx[best] = w; }
            else { mn[best] = Vector3.Min(mn[best], w); mx[best] = Vector3.Max(mx[best], w); }
        }

        Line("");
        Line($"{"кость",-26} | {"верт",5} | {"габарит меша",22} | {"коллайдер",20} | вердикт");
        Line(new string('-', 100));

        var problems = new List<string>();
        for (int b = 0; b < bones.Length; b++)
        {
            if (bones[b] == null || !mn.ContainsKey(b)) continue;
            string bn = bones[b].name;
            Vector3 size = mx[b] - mn[b];

            // коллайдеры на этой кости
            var cols = bones[b].GetComponents<Collider>();
            if (cols.Length == 0) continue;   // декор — пропускаем

            // максимальный радиус среди коллайдеров
            float maxR = 0f;
            foreach (var c in cols)
            {
                var bb = c.bounds;
                float r = Mathf.Max(bb.size.x, Mathf.Max(bb.size.y, bb.size.z)) * 0.5f;
                if (r > maxR) maxR = r;
            }

            // половина наименьшего габарита меша — насколько он «толстый»
            float meshR = Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.5f;
            float meshMax = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * 0.5f;

            string verdict;
            if (maxR < meshR * 0.7f)
            {
                verdict = $"МАЛ ({maxR / Mathf.Max(1e-4f, meshR) * 100:F0}%)";
                problems.Add($"{bn}: коллайдер {maxR:F3} < меш {meshR:F3}");
            }
            else verdict = "ок";

            if (maxR < meshMax * 0.5f && size.magnitude > 0.15f) verdict = "МАЛ по длине";

            Line($"{bn,-26} | {CountVerts(weights, b),5} | " +
                 $"({size.x:F2},{size.y:F2},{size.z:F2})".PadRight(22) + " | " +
                 $"r={maxR:F3}".PadRight(20) + $" | {verdict}");
        }

        Line("");
        Line("=== ПРОБЛЕМЫ ===");
        foreach (var s in problems) Line("  " + s);

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static int CountVerts(BoneWeight[] w, int idx)
    {
        int c = 0;
        foreach (var bw in w)
            if (bw.boneIndex0 == idx || bw.boneIndex1 == idx ||
                bw.boneIndex2 == idx || bw.boneIndex3 == idx) c++;
        return c;
    }
}