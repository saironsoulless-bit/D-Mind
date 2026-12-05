using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДЕРЖИТ ЛИ ЦЕПОЧКА СУСТАВОВ.
///
/// Ключевой замер: со ВСЕМИ суставами Locked кукла падала (31%). Значит
/// цепочка 160 тел не держит вес — ConfigurableJoint решается итеративно
/// и «проседает» под нагрузкой.
///
/// Проверяем: сколько итераций нужно, чтобы жёсткая цепочка стояла.
/// Если нисколько — менять конструкцию (меньше тел в опоре).
/// </summary>
public static class RoxyChainProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/chain_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Держит ли цепочка")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДЕРЖИТ ЛИ ЦЕПОЧКА  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("итер | вел | подшагов | таз % | просадка см | наклон | ЦМ.err");

        foreach (var (it, vit, sub) in new[] {
            (12, 4, 1),
            (50, 20, 1),
            (200, 50, 1),
            (50, 20, 4),
            (200, 50, 4),
            (200, 50, 10) })
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = GameObject.Find("ROXY_MASTER");
            var rig = root.GetComponent<RagdollRig>();
            var mus = root.GetComponent<RoxyMuscles>();
            var bal = root.GetComponent<RoxyBalance>();
            rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
            var hips = Find(root, "Hips");

            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                rb.solverIterations = it;
                rb.solverVelocityIterations = vit;
            }

            // ВСЕ суставы жёстко
            rig.SetFrozen(true);
            bal.enabledBalance = false;
            bal.useDirectTorque = false;
            bal.ResetState();
            foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
            {
                j.angularXMotion = ConfigurableJointMotion.Locked;
                j.angularYMotion = ConfigurableJointMotion.Locked;
                j.angularZMotion = ConfigurableJointMotion.Locked;
                j.xMotion = ConfigurableJointMotion.Locked;
                j.yMotion = ConfigurableJointMotion.Locked;
                j.zMotion = ConfigurableJointMotion.Locked;
            }
            rig.SetFrozen(false);
            Physics.SyncTransforms();

            float h0 = hips.position.y;
            for (int i = 0; i < 600; i++)
            {
                for (int s = 0; s < sub; s++)
                    Physics.Simulate(1f / 60f / sub);
                Physics.SyncTransforms();
                bal.Step(1f / 60f);
            }
            float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
            Line($"{it,4} | {vit,3} | {sub,7} | {pct,5:F0} | {(h0 - hips.position.y) * 100,10:F1} | " +
                 $"{bal.tiltFwdDeg,6:F1}° | {bal.comError * 100,5:F1} см");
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