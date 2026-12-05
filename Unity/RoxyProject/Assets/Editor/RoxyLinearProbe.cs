using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЛИНЕЙНЫЕ СТЕПЕНИ СВОБОДЫ ШАРНИРОВ.
///
/// Гипотеза: positionDrive нигде не задаётся, а linearMotion может быть Free.
/// Тогда тела могут РАЗЪЕЗЖАТЬСЯ вдоль сустава — кукла «расползается»,
/// и никакая мышца не удержит стойку. Это объяснило бы бистабильность:
/// иногда кости сцепляются, иногда разъезжаются.
///
/// Проверяем и, если нужно, блокируем линейные движения.
/// </summary>
public static class RoxyLinearProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/linear.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Линейные степени свободы")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЛИНЕЙНЫЕ СТЕПЕНИ СВОБОДЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line($"{"кость",-16} | {"X",-8} | {"Y",-8} | {"Z",-8} | positionDrive spring");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        int freeCount = 0, limitedCount = 0, total = 0;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            var j = rb.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            total++;

            string x = j.xMotion.ToString(), y = j.yMotion.ToString(), z = j.zMotion.ToString();
            if (j.xMotion == ConfigurableJointMotion.Free ||
                j.yMotion == ConfigurableJointMotion.Free ||
                j.zMotion == ConfigurableJointMotion.Free) freeCount++;
            else limitedCount++;

            var d = j.xDrive;
            if (rb.name == "Left Knee" || rb.name == "Left leg" || rb.name == "Spine" ||
                rb.name == "Left Foot" || rb.name == "Chest")
                Line($"{rb.name,-16} | {x,-8} | {y,-8} | {z,-8} | {d.positionSpring:F0}");
        }

        Line("");
        Line($"всего шарниров: {total}");
        Line($"с Free линейной осью: {freeCount}");
        Line($"все линейные заблокированы: {limitedCount}");
        Line("");
        Line(freeCount > 0
            ? "ПРОБЛЕМА: тела могут разъезжаться вдоль суставов!"
            : "линейные оси заблокированы — ок");

        // проверить: реально ли кости разъезжаются в симуляции
        Line("");
        Line("=== РАСХОЖДЕНИЕ КОСТЕЙ В СИМУЛЯЦИИ ===");
        var mus = root.GetComponent<RoxyMuscles>();
        mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();

        // запомнить расстояния между родителем и ребёнком
        var pairs = new (Transform child, Transform parent, float dist)[0];
        var list = new System.Collections.Generic.List<(Transform, Transform, float)>();
        foreach (var rb in rig.bodies)
        {
            if (rb == null || rb.transform.parent == null) continue;
            var parentRb = rb.transform.parent.GetComponent<Rigidbody>();
            if (parentRb == null) continue;
            list.Add((rb.transform, parentRb.transform,
                      Vector3.Distance(rb.position, parentRb.position)));
        }

        for (int i = 0; i < 180; i++)
        {
            foreach (var m in mus.All)
            {
                var j = m.joint;
                if (j == null) continue;
                j.rotationDriveMode = RotationDriveMode.Slerp;
                var d = j.slerpDrive;
                d.positionSpring = RoxyMuscles.SpringFor(m.group);
                d.positionDamper = RoxyMuscles.DamperFor(m.group);
                d.maximumForce = RoxyMuscles.ForceFor(m.group);
                j.slerpDrive = d;
                j.targetRotation = Quaternion.identity;
            }
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        float maxStretch = 0f; string worst = "-";
        foreach (var (child, parent, dist0) in list)
        {
            var crb = child.GetComponent<Rigidbody>();
            var prb = parent.GetComponent<Rigidbody>();
            if (crb == null || prb == null) continue;
            float d1 = Vector3.Distance(crb.position, prb.position);
            float stretch = d1 - dist0;
            if (stretch > maxStretch) { maxStretch = stretch; worst = child.name; }
        }
        Line($"макс растяжение сустава за 3 с: {maxStretch * 100:F1} см ({worst})");
        Line(maxStretch > 0.02f ? "КОСТИ РАЗЪЕЗЖАЮТСЯ — это ломает стойку" : "кости держатся — ок");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}