using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЖЁСТКОСТЬ МЫШЦ ПРОТИВ РЕШАТЕЛЯ.
///
/// Замер (chain_probe): жёстко заблокированная цепочка стоит 100% при
/// solverIterations=50. С мышцами (пружина 45000) — падает.
/// Значит пружина слишком жёсткая: решатель не может её разрешить.
///
/// Перебираем жёсткость пружины и демпфер, ищем устойчивую стойку.
/// </summary>
public static class RoxySpringProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/spring_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Жёсткость мышц")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЖЁСТКОСТЬ МЫШЦ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("spring | damper | maxForce | п1 | п2 | п3 | сред");

        foreach (var (sp, dp, mf) in new[] {
            (45000f, 800f, 1500f),      // текущие
            (20000f, 600f, 1500f),
            (10000f, 400f, 1500f),
            (5000f, 300f, 1000f),
            (2000f, 200f, 500f),
            (1000f, 150f, 300f),
            (500f, 80f, 150f),
            (200f, 40f, 80f) })
        {
            var res = new float[3];
            for (int k = 0; k < 3; k++) res[k] = RunOnce(sp, dp, mf);
            float avg = (res[0] + res[1] + res[2]) / 3f;
            Line($"{sp,6:F0} | {dp,6:F0} | {mf,8:F0} | {res[0],3:F0} | {res[1],3:F0} | {res[2],3:F0} | {avg,4:F0}");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float RunOnce(float sp, float dp, float mf)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        rig.SetFrozen(true);
        bal.enabledBalance = false;
        bal.useDirectTorque = false;
        bal.ResetState();
        mus.PrepareForStance();

        // переопределить жёсткость
        foreach (var m in mus.All)
        {
            var j = m.joint;
            var d = j.slerpDrive;
            d.positionSpring = sp;
            d.positionDamper = dp;
            d.maximumForce = mf;
            j.slerpDrive = d;
            j.targetRotation = Quaternion.identity;
        }

        rig.SetFrozen(false);
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        for (int i = 0; i < 600; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            bal.Step(1f / 60f);
        }
        return 100f * hips.position.y / Mathf.Max(1e-4f, h0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}