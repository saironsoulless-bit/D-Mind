using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОДБОР НАСТРОЕК РЕШАТЕРА.
///
/// Гипотеза: кисти и хвост проваливаются не потому, что у них нет коллайдеров,
/// а потому что решатель Unity не успевает разрешить контакты 160 тел.
/// Перебираем solverIterations / velocityIterations / contactOffset
/// и меряем ГЛУБИНУ ПРОНИКНОВЕНИЯ МЕША под пол.
/// </summary>
public static class RoxySolverProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/solver_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Подбор решателя")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОДБОР РЕШАТЕРА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("итер | вел.итер | contactOffset | maxDepen | верт.под полом | низ меша | стоп L");

        foreach (var (it, vit, co, mdv) in new[] {
            (12, 4, 0.008f, 10f),      // текущие
            (24, 8, 0.008f, 10f),
            (48, 16, 0.008f, 10f),
            (12, 4, 0.002f, 10f),
            (12, 4, 0.008f, 100f),
            (24, 8, 0.002f, 100f),
            (48, 16, 0.002f, 100f) })
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = GameObject.Find("ROXY_MASTER");
            var rig = root.GetComponent<RagdollRig>();
            var mus = root.GetComponent<RoxyMuscles>();
            rig.EnsureInit(); mus.EnsureInit();

            // применить настройки ко ВСЕМ телам
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                rb.solverIterations = it;
                rb.solverVelocityIterations = vit;
                rb.maxDepenetrationVelocity = mdv;
                foreach (var c in rb.GetComponents<Collider>())
                    c.contactOffset = co;
            }

            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var lf = Find(root, "Left Foot");

            rig.SetFrozen(false);
            mus.RelaxAll();
            for (int i = 0; i < 300; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            smr.forceMatrixRecalculationPerRender = true;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var vs = baked.vertices;
            var m = smr.transform.localToWorldMatrix;
            int below = 0; float minY = float.MaxValue;
            for (int i = 0; i < vs.Length; i++)
            {
                Vector3 w = m.MultiplyPoint3x4(vs[i]);
                if (w.y < minY) minY = w.y;
                if (w.y < -0.005f) below++;
            }
            UnityEngine.Object.DestroyImmediate(baked);

            Line($"{it,4} | {vit,7} | {co,12:F4} | {mdv,7:F0} | {below,14} | {minY,8:F4} | {lf.position.y:F4}");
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