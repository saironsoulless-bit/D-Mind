using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДОХОДИТ ЛИ СИЛА ДО ТОРСА — прямой замер в шарнирах.
///
/// СКРИНШОТ ЗАКАЗЧИКА показал:
///   Напряжение: Шея 0.0%   Голова 0.0%
///   Spine 24.1° (предел ±10° — ПРОБОЙ)
///   «не выглядит как управляемая спина»
///
/// Значит сеть выдаёт команды, но в шарнир торса сила не приходит,
/// ЛИБО приходит нулевая. Проверяем напрямую: после Think() читаем
/// slerpDrive.positionSpring и maximumForce у каждого сустава.
/// </summary>
public static class RoxyTorsoForceProbe
{
    const string ScenePath = "Assets/Scenes/Stage17_Motion.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/torso_force.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Доходит ли сила до торса")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДОХОДИТ ЛИ СИЛА ДО ТОРСА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // прогрев
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = new[]
        {
            "Left leg", "Right leg", "Left Knee", "Right Knee",
            "Left Foot", "Right Foot", "Spine", "Chest",
            "Left Shoulder", "Right Shoulder", "Neck", "Head",
        };
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit();
        cord.LoadBrain();

        Line($"сенсоров {cord.SensorCount}, выходов {cord.MotorCount}, " +
             $"мозг {(cord.brain != null ? cord.brain.nIn + "x" + cord.brain.nOut : "НЕТ")}");

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line("!!! МОЗГ НЕ СОВПАЛ ПО РАЗМЕРНОСТИ — будет случайный");
            Finish(); return;
        }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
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
        body.ResetState();
        cord.active = true;

        Line("");
        Line("=== ПОСЛЕ Think(): что реально в шарнирах ===");
        Line($"{"сустав",-14} | {"выход сети",11} | {"spring",8} | {"maxForce",9} | {"target°",8} | группа");
        Line("---------------|-------------|----------|-----------|----------|--------");

        for (int step = 0; step < 3; step++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
        }

        var motor = cord.lastMotor;
        var names = cord.motorJoints;

        for (int i = 0; i < names.Length; i++)
        {
            Transform t = null;
            foreach (var x in root.GetComponentsInChildren<Transform>(true))
                if (x.name == names[i]) { t = x; break; }
            if (t == null) { Line($"{names[i],-14} | НЕ НАЙДЕН"); continue; }
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) { Line($"{names[i],-14} | нет шарнира"); continue; }

            string grp = "-";
            foreach (var m in mus.All) if (m.bone == names[i]) { grp = m.group; break; }

            float forceOut = (motor != null && 2 * names.Length + i < motor.Length)
                ? motor[2 * names.Length + i] : float.NaN;

            var q = j.targetRotation;
            q.ToAngleAxis(out float ang, out Vector3 ax);
            if (ang > 180f) ang = 360f - ang;

            Line($"{names[i],-14} | {forceOut,11:F3} | {j.slerpDrive.positionSpring,8:F0} | " +
                 $"{j.slerpDrive.maximumForce,9:F0} | {ang,8:F1} | {grp}");
        }

        Line("");
        Line("=== ВЕРДИКТ ===");
        Line("Если у Spine/Chest/Neck/Head maximumForce = 0 — сила до них НЕ доходит,");
        Line("и «болтающаяся спина» именно от этого, а не от обучения.");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}