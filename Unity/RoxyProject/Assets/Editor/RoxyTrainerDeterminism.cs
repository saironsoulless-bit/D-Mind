using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДЕТЕРМИНИЗМ В УСЛОВИЯХ ТРЕНЕРА.
///
/// Все прошлые замеры ПЕРЕЗАГРУЖАЛИ сцену на каждую попытку. Но тренер
/// так не делает: он один раз открывает сцену и гоняет особей подряд,
/// сбрасывая позу между ними.
///
/// Значит условия другие, и мерить надо так же: одна сцена, много попыток
/// подряд. Это и есть настоящая проверка — сойдётся ли эволюция.
///
/// Дополнительно проверяем усреднение по нескольким прогонам: если разброс
/// большой, фитнес надо считать как среднее, иначе отбор идёт по шуму.
/// </summary>
public static class RoxyTrainerDeterminism
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/trainer_determinism.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Детерминизм как в тренере")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДЕТЕРМИНИЗМ В УСЛОВИЯХ ТРЕНЕРА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        // ОДНА сцена на всё
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("=== РАЗБРОС ПО АКТИВАЦИЯМ (4 попытки каждая) ===");
        Line("актив | попытки                    | разброс | среднее | вердикт");
        Line("------|----------------------------|---------|---------|--------");

        foreach (float act in new[] { 0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1.0f })
        {
            var res = new List<float>();
            for (int k = 0; k < 4; k++) res.Add(RunOne(rig, mus, act));
            float sp = Max(res) - Min(res);
            float avg = (res[0] + res[1] + res[2] + res[3]) / 4f;
            string v = sp < 3f ? "ок" : (sp < 20f ? "слабый шум" : "ХАОС");
            string pts = string.Join(" ", res.ConvertAll(x => x.ToString("F0") + "%").ToArray());
            Line($"{act,5:F1} | {pts,-26} | {sp,6:F1}% | {avg,6:F1}% | {v}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float Max(List<float> l) { float m = l[0]; foreach (var v in l) if (v > m) m = v; return m; }
    static float Min(List<float> l) { float m = l[0]; foreach (var v in l) if (v < m) m = v; return m; }

    static float RunOne(RagdollRig rig, RoxyMuscles mus, float activation)
    {
        // ТОЧНО ТАКАЯ ЖЕ ПРОЦЕДУРА, КАК В ТРЕНЕРЕ
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int w = 0; w < 5; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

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