using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОДБОР ПАРАМЕТРОВ ДЛЯ УДАРОВ.
///
/// Стойка держится, но средний удар (1 кг × 8 м/с) её роняет.
/// Нужен больший запас: предел голеностопа, момент и жёсткость.
/// </summary>
public static class RoxyImpactTuneProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/impact_tune.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Подбор под удары")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОДБОР ПОД УДАРЫ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("ankle° | maxTq | tiltGain | 0.5кг | 1кг | 2кг | 3кг");

        foreach (var (ankle, tq, tg) in new[] {
            (14f, 500f, 600f),      // текущие
            (25f, 800f, 600f),
            (35f, 1200f, 600f),
            (35f, 1200f, 1200f),
            (45f, 2000f, 1200f),
            (45f, 2000f, 2000f),
            (45f, 3000f, 3000f) })
        {
            var res = new float[4];
            for (int k = 0; k < 4; k++)
            {
                float mass = 0.5f + k * 0.8f;      // 0.5, 1.3, 2.1, 2.9
                res[k] = RunOne(mass, 8f, ankle, tq, tg);
            }
            Line($"{ankle,6:F0} | {tq,5:F0} | {tg,8:F0} | {res[0],5:F0} | {res[1],4:F0} | " +
                 $"{res[2],4:F0} | {res[3],4:F0}");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    /// <summary>Возвращает высоту таза после удара, % от стойки.</summary>
    static float RunOne(float mass, float speed, float ankleDeg, float maxTq, float tiltGain)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.maxAnkleDeg = ankleDeg;
        bal.maxTorque = maxTq;
        bal.tiltGain = tiltGain;
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        for (int i = 0; i < 60; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        float h0 = hips.position.y;

        var target = Find(root, "Chest");
        Vector3 from = target.position + new Vector3(0f, 0f, -1.2f);
        Vector3 dir = (target.position - from).normalized;
        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.transform.position = from;
        ball.transform.localScale = Vector3.one * Mathf.Max(0.15f, mass * 0.2f);
        var brb = ball.AddComponent<Rigidbody>();
        brb.mass = mass;
        brb.linearVelocity = dir * speed;
        brb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        for (int i = 0; i < 480; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        UnityEngine.Object.DestroyImmediate(ball);
        return pct;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}