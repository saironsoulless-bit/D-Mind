using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗНАК УГЛА КОЛЕНА: совпадает ли то, что подаёт сеть, с тем, что меряет тренер.
///
/// ЗАМЕР (эталон H_Walking): Left Knee среднее -27°, то есть колено СОГНУТО.
/// Пределы в сцене: lowAngularXLimit = -131, highAngularXLimit = 0 —
/// значит гнуть надо в ОТРИЦАТЕЛЬНУЮ сторону.
///
/// НО: RoxySpinalCord.ReadLimits для колена ИНВЕРТИРУЕТ знак:
///   lo = -highAngularXLimit;  hi = -lowAngularXLimit;
/// то есть lo=0, hi=131. Спинной мозг считает, что колено гнётся В ПЛЮС.
///
/// А тренер меряет фактический угол через jj.axis БЕЗ инверсии.
/// Если знаки не совпадают, сравнение с эталоном бессмысленно: сеть гнёт
/// колено в плюс, эталон требует минус, и fGait всегда низкий.
///
/// Проверяем: подаём сети угол +30 и -30, смотрим, что покажет тренерский замер.
/// </summary>
public static class RoxyKneeSignProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/knee_sign.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder",
    };

    [MenuItem("Roxy/Знак угла колена")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЗНАК УГЛА КОЛЕНА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // ПРОГРЕВ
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
        cord.motorJoints = MotorJoints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_62_stand.json";
        cord.EnsureInit();
        cord.LoadBrain();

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
        cord.active = false;   // сеть не трогаем, подаём руками

        // пределы и ось
        var lk = Find(root, "Left Knee");
        var jj = lk.GetComponent<ConfigurableJoint>();
        Quaternion rest = lk.localRotation;

        Line($"Left Knee: ось ({jj.axis.x:F2},{jj.axis.y:F2},{jj.axis.z:F2}), " +
             $"пределы {jj.lowAngularXLimit.limit:F0}..{jj.highAngularXLimit.limit:F0}");
        Line("");
        Line($"{"подали",-10} | {"замер по jj.axis",18} | {"замер со знаком limits",24}");
        Line("-----------|----------------------|--------------------------");

        foreach (float target in new[] { -30f, -15f, 0f, 15f, 30f })
        {
            // сброс позы
            rig.SetFrozen(true);
            mus.PrepareForStance();
            rig.ResetPose();
            rig.SetFrozen(false);
            Physics.SyncTransforms();

            // подаём цель напрямую в шарнир
            mus.RestoreAll();
            mus.SetTarget("Left Knee", target);
            Physics.SyncTransforms();

            for (int i = 0; i < 60; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            // замер 1: как в тренере — по jj.axis
            Quaternion delta = lk.localRotation * Quaternion.Inverse(rest);
            Vector3 ax = jj.axis.normalized;
            float a1 = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), ax), delta.w);
            float deg1 = a1 * Mathf.Rad2Deg;

            // замер 2: со знаком limits (как в ReadLimits)
            float deg2 = deg1;
            if (jj.lowAngularXLimit.limit < 0f && jj.highAngularXLimit.limit <= 0f)
                deg2 = -deg1;

            Line($"{target,10:F0} | {deg1,18:F1} | {deg2,24:F1}");
        }

        Line("");
        Line("=== ВЕРДИКТ ===");
        Line("Если 'подали -30' даёт замер по jj.axis +30, знаки ПРОТИВОПОЛОЖНЫ:");
        Line("тренер сравнивает с эталоном не тот знак, и fGait всегда низкий.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}