using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЛЕЧЕНИЕ НЕДЕТЕРМИНИЗМА.
///
/// Замер determinism: один и тот же мозг давал 10%, 11% и 99.7% — разброс
/// 89.5%. Эволюция оптимизирует шум и не может сойтись.
///
/// Возможные причины и способы лечения:
///   1. Остаточные скорости тел от прошлого прогона → обнулять явно
///   2. Остаточная поза / накопленный сдвиг → RestoreLocalPose
///   3. Многопоточный решатель Unity → Physics.solverType / threading
///   4. Не сброшенные контакты → Physics.SyncTransforms + шаг покоя
///
/// Проверяем каждое лечение и меряем разброс.
/// </summary>
public static class RoxyDeterminismFix
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/determinism_fix.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Лечение недетерминизма")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЛЕЧЕНИЕ НЕДЕТЕРМИНИЗМА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        Line("");
        Line("=== НАСТРОЙКИ ФИЗИКИ ===");
        Line($"  simulationMode = {Physics.simulationMode}");
        Line($"  autoSyncTransforms = {Physics.autoSyncTransforms}");
        Line($"  invokeCollisionCallbacks = {Physics.invokeCollisionCallbacks}");
        Line($"  defaultSolverIterations = {Physics.defaultSolverIterations}");
        Line($"  defaultSolverVelocityIterations = {Physics.defaultSolverVelocityIterations}");
        Line($"  reuseCollisionCallbacks = {Physics.reuseCollisionCallbacks}");
        Line($"  processors = {SystemInfo.processorCount}");

        // варианты лечения
        Line("");
        Line("лечение | попытка 1 | попытка 2 | попытка 3 | разброс | вердикт");
        Line("--------|-----------|-----------|-----------|---------|--------");

        foreach (var mode in new[] { "как есть", "обнулить скорости", "обнулить + поза + покой" })
        {
            var res = new List<float>();
            for (int k = 0; k < 3; k++) res.Add(RunOne(0.5f, mode));
            float spread = Mathf.Max(res[0], Mathf.Max(res[1], res[2]))
                         - Mathf.Min(res[0], Mathf.Min(res[1], res[2]));
            string verdict = spread < 2f ? "ДЕТЕРМИНИРОВАНО" : "шум";
            Line($"{mode,-24} | {res[0],8:F1}% | {res[1],8:F1}% | {res[2],8:F1}% | {spread,5:F1}% | {verdict}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float RunOne(float activation, string mode)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();

        // ЛЕЧЕНИЕ
        if (mode.Contains("скорости") || mode.Contains("поза"))
        {
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.Sleep();      // сбросить накопленные импульсы
                rb.WakeUp();
            }
        }
        if (mode.Contains("поза"))
        {
            rig.ResetPose();
            Physics.SyncTransforms();
            // несколько шагов покоя, чтобы контакты устоялись
            for (int i = 0; i < 5; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();
        }

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        float minH = h0;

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
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            minH = Mathf.Min(minH, hips.position.y);
        }

        return 100f * minH / h0;
    }
}