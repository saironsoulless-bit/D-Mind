using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ МЫШЦЫ ЛОМАЮТ СТОЙКУ.
///
/// Замер (no_control): без мышц кукла стоит 98% за 10 с, с мышцами — 20%.
/// Значит приводы вносят энергию и раскачивают её.
///
/// Проверяем варианты цели и жёсткости, чтобы найти рабочую настройку.
/// </summary>
public static class RoxyMuscleTuneProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/muscle_tune.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Настройка мышц")]
    public static void Run()
    {
        R.Clear();
        Line($"# НАСТРОЙКА МЫШЦ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("вариант | таз % | наклон кон | макс наклон | ЦМ.err");

        // 1. без мышц — базовая линия
        Test("без мышц", (mus, bal) => mus.RelaxAll());

        // 2. цель = identity, штатная жёсткость
        Test("цель identity, spring 45000", (mus, bal) =>
        {
            mus.PrepareForStance();
        });

        // 3. цель = текущая поза
        Test("цель = текущая поза", (mus, bal) =>
        {
            mus.RestoreAll();
            foreach (var m in mus.All)
                m.joint.targetRotation = m.joint.transform.localRotation;
        });

        // 4. цель identity, слабая пружина
        Test("identity, spring 3000", (mus, bal) =>
        {
            mus.RestoreAll();
            foreach (var m in mus.All)
            {
                var j = m.joint;
                var d = j.slerpDrive;
                d.positionSpring = 3000f;
                d.positionDamper = 120f;
                d.maximumForce = 300f;
                j.slerpDrive = d;
                j.targetRotation = Quaternion.identity;
            }
        });

        // 5. цель identity, очень слабая
        Test("identity, spring 500", (mus, bal) =>
        {
            mus.RestoreAll();
            foreach (var m in mus.All)
            {
                var j = m.joint;
                var d = j.slerpDrive;
                d.positionSpring = 500f;
                d.positionDamper = 45f;
                d.maximumForce = 100f;
                j.slerpDrive = d;
                j.targetRotation = Quaternion.identity;
            }
        });

        // 6. цель = текущая поза, слабая
        Test("текущая поза, spring 3000", (mus, bal) =>
        {
            mus.RestoreAll();
            foreach (var m in mus.All)
            {
                var j = m.joint;
                var d = j.slerpDrive;
                d.positionSpring = 3000f;
                d.positionDamper = 120f;
                d.maximumForce = 300f;
                j.slerpDrive = d;
                j.targetRotation = j.transform.localRotation;
            }
        });

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Test(string label, Action<RoxyMuscles, RoxyBalance> setup)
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
        setup(mus, bal);
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        float maxTilt = 0f;
        for (int i = 0; i < 600; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            bal.Step(1f / 60f);
            maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
        }
        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        Line($"{label,-32} | {pct,5:F0} | {bal.tiltFwdDeg,10:F1}° | {maxTilt,10:F1}° | {bal.comError * 100,5:F1} см");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}