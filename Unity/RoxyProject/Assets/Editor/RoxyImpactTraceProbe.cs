using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ БОЛЬШОЙ УДАР РОНЯЕТ.
///
/// Текущие параметры держат 0.5/1/2 кг, но 3 кг роняет.
/// Смотрим покадрово, что происходит: теряется контакт стопы? падает ЦМ?
/// не хватает момента?
/// </summary>
public static class RoxyImpactTraceProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/impact_trace.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Трассировка удара")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТРАССИРОВКА УДАРА  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Trace(1f, 8f, "ЛЁГКИЙ 1 кг");
        Trace(3f, 8f, "ТЯЖЁЛЫЙ 3 кг");

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Trace(float mass, float speed, string label)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");

        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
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
        float footL0 = lf.position.y, footR0 = rf.position.y;

        Line("");
        Line($"=== {label} ===");
        Line("кадр | таз% | ЦМ.err | накл | гол L | гол R | момент | стопаL подъём | стопаR подъём");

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

        for (int i = 0; i < 300; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();

            if (i % 15 == 0 || i < 20)
                Line($"{i,4} | {100f * hips.position.y / h0,4:F0} | {bal.comError * 100,6:F1} | " +
                     $"{bal.tiltFwdDeg,5:F1}° | {bal.ankleCmdL,5:F1}° | {bal.ankleCmdR,5:F1}° | " +
                     $"{bal.appliedTorque,6:F0} | {(lf.position.y - footL0) * 100,6:F1} см | " +
                     $"{(rf.position.y - footR0) * 100,6:F1} см");
        }
        UnityEngine.Object.DestroyImmediate(ball);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}