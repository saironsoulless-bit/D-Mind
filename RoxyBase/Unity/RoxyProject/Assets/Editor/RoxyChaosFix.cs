using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЛЕЧЕНИЕ ХАОСА ПОДШАГАМИ.
///
/// Замер determinism_fix (после снятия артефакта фиксатора):
///   как есть                 разброс 2.3%
///   обнулить скорости        разброс 79.0%
///   обнулить + поза + покой  разброс 87.8%
/// Детерминизма НЕТ ни при каком лечении.
///
/// Причина: решатель Unity многопоточный (20 ядер), порядок контактов
/// меняется от прогона к прогону. Система стоит на грани устойчивости,
/// поэтому микроразница разрастается в 10% против 99%.
///
/// Классическое лечение хаоса в рэгдоллах — МЕНЬШИЙ ШАГ. Проверяем
/// подшаги 1/120, 1/240 и больше итераций решателя.
/// </summary>
public static class RoxyChaosFix
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/chaos_fix.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Лечение хаоса подшагами")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЛЕЧЕНИЕ ХАОСА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("подшагов | итераций | попытка 1 | попытка 2 | попытка 3 | разброс | вердикт");
        Line("---------|----------|-----------|-----------|-----------|---------|--------");

        foreach (var (sub, iter) in new[] {
            (1, 50), (2, 50), (4, 50), (4, 100), (8, 100) })
        {
            var res = new List<float>();
            for (int k = 0; k < 3; k++) res.Add(RunOne(0.5f, sub, iter));
            float spread = Mathf.Max(res[0], Mathf.Max(res[1], res[2]))
                         - Mathf.Min(res[0], Mathf.Min(res[1], res[2]));
            string verdict = spread < 3f ? "ДЕТЕРМИНИРОВАНО" : (spread < 20f ? "слабый шум" : "хаос");
            Line($"{sub,8} | {iter,8} | {res[0],8:F1}% | {res[1],8:F1}% | {res[2],8:F1}% | {spread,5:F1}% | {verdict}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float RunOne(float activation, int substeps, int iterations)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // применить итерации
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            rb.solverIterations = iterations;
            rb.solverVelocityIterations = iterations / 2;
        }

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();

        // сброс позы (теперь корректно снимает фиксатор)
        rig.ResetPose();
        Physics.SyncTransforms();
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        float minH = h0;

        float dt = 1f / 60f / substeps;

        for (int i = 0; i < 600; i++)
        {
            foreach (var m in mus.All)
            {
                var j = m.joint;
                if (j == null) continue;
                j.rotationDriveMode = RotationDriveMode.Slerp;
                var d = j.slerpDrive;
                d.positionSpring = RoxyMuscles.SpringFor(m.group) * activation;
                d.positionDamper = RoxyMuscles.DamperFor(m.group) * Mathf.Max(0.15f, activation);
                d.maximumForce = RoxyMuscles.ForceFor(m.group) * activation;
                j.slerpDrive = d;
                j.targetRotation = Quaternion.identity;
            }
            for (int s = 0; s < substeps; s++)
            {
                Physics.Simulate(dt);
                Physics.SyncTransforms();
            }
            minH = Mathf.Min(minH, hips.position.y);
        }

        return 100f * minH / h0;
    }
}