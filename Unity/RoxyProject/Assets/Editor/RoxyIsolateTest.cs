using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТОЧНЫЙ ТЕСТ: ОДИН прогон, копия логики RoxySensorDiff, но с замером
/// на 20 секунд. Если здесь 99% — значит RoxyStandTest делает что-то ещё,
/// чего нет в пробнике. Если 17% — значит разница в самом прогоне.
///
/// Этот скрипт НАМЕРЕННО повторяет RoxySensorDiff строчка в строчку,
/// чтобы изолировать причину.
/// </summary>
public static class RoxyIsolateTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/isolate.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder",
    };

    [MenuItem("Roxy/Изолирующий тест стойки")]
    public static void Run()
    {
        R.Clear();
        Line($"# ИЗОЛИРУЮЩИЙ ТЕСТ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // ПРОГРЕВ ПРОЦЕССА: первый OpenScene в batchmode не активирует
        // сцену полностью. ЗАМЕР: 1-й прогон 17%, 2-й и 3-й — 99%.
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);
        Line("  [прогрев процесса выполнен]");

        // === ТОЧНАЯ КОПИЯ RoxySensorDiff.Probe ===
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
        cord.motorJoints = MotorJoints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit();
        cord.LoadBrain();

        Line($"сенсоров {cord.SensorCount}, выходов {cord.MotorCount}, " +
             $"мозг {cord.brain?.nIn}x{cord.brain?.nOut}, суставов {MotorJoints.Length}");

        // ДИАГНОСТИКА ПЛЕЧ: что реально в их шарнирах
        foreach (var nm in new[] { "Left Shoulder", "Right Shoulder" })
        {
            Transform tt = null;
            foreach (var x in root.GetComponentsInChildren<Transform>(true))
                if (x.name == nm) { tt = x; break; }
            if (tt == null) { Line($"  {nm}: НЕ НАЙДЕН"); continue; }
            var jj = tt.GetComponent<ConfigurableJoint>();
            if (jj == null) { Line($"  {nm}: нет шарнира"); continue; }
            var q = jj.targetRotation;
            q.ToAngleAxis(out float aa, out Vector3 ax);
            Line($"  {nm}: target={aa:F1}° ось({ax.x:F2},{ax.y:F2},{ax.z:F2}) " +
                 $"spring={jj.slerpDrive.positionSpring:F0} maxF={jj.slerpDrive.maximumForce:F0}");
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

        float h0 = rig.pelvis.position.y;
        float minH = h0;

        Line("");
        Line($"{"t",3} | {"высота",8} | {"наклон",7}");
        Line("----|----------|--------");

        for (int i = 0; i < 1200; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, rig.pelvis.position.y);

            if (i % 120 == 0)
            {
                float pct = 100f * rig.pelvis.position.y / h0;
                float tilt = Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg);
                Line($"{i / 60f,3:F0} | {pct,6:F0}% | {tilt,5:F1}°");
            }
        }

        float endPct = 100f * rig.pelvis.position.y / h0;
        float minPct = 100f * minH / h0;
        Line("");
        Line($"ИТОГ: конечная {endPct:F0}%, минимальная {minPct:F0}%");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}