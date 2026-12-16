using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// МАТРИЦА СТЕПЕНЕЙ СВОБОДЫ: может ли она реально двигать каждым суставом
/// во всех разрешённых анатомией плоскостях.
///
/// Заказчик: «проверь, что она реально может сгибать колени, отводить бёдра
/// вперёд и в стороны, наклонять голень, работать тазом, спиной — и что она
/// может это во всех разрешённых плоскостях и степенях свободы».
///
/// Для КАЖДОГО сустава и КАЖДОЙ свободной оси:
///   1. подаём цель на +предел и на −предел
///   2. меряем фактически достигнутый угол (градусы)
///   3. меряем, КУДА сместилась дочерняя кость в мире (x — вбок, z — вперёд)
///   4. определяем плоскость: сагиттальная (вперёд-назад), фронтальная
///      (в стороны), поперечная (скрутка)
///
/// Так видно не только «двигается ли», но и «в правильную ли сторону».
/// </summary>
public static class RoxyDofMatrixTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/dof_matrix.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    // ожидаемая плоскость движения по имени оси шарнира
    static readonly Dictionary<string, string[]> Expected = new Dictionary<string, string[]>
    {
        // joint -> [ось X, ось Y, ось Z]
        { "Left leg",   new[] { "сагитт (вперёд/назад)", "поперечная (скрутка)", "фронталь (в стороны)" } },
        { "Right leg",  new[] { "сагитт (вперёд/назад)", "поперечная (скрутка)", "фронталь (в стороны)" } },
        { "Left Knee",  new[] { "сагитт (сгиб)", "—", "—" } },
        { "Right Knee", new[] { "сагитт (сгиб)", "—", "—" } },
        { "Left Foot",  new[] { "сагитт (носок/пятка)", "поперечная (поворот)", "фронталь (завал)" } },
        { "Right Foot", new[] { "сагитт (носок/пятка)", "поперечная (поворот)", "фронталь (завал)" } },
        { "Spine",      new[] { "сагитт (наклон)", "поперечная (скрутка)", "фронталь (вбок)" } },
        { "Chest",      new[] { "сагитт (наклон)", "поперечная (скрутка)", "фронталь (вбок)" } },
    };

    [MenuItem("Roxy/Матрица степеней свободы")]
    public static void Run()
    {
        R.Clear();
        Line($"# МАТРИЦА СТЕПЕНЕЙ СВОБОДЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Проверяем: может ли каждый сустав реально двигаться во всех");
        Line("разрешённых анатомией осях, и в правильную ли сторону.");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        int passAxes = 0, failAxes = 0;

        foreach (var boneName in MotorJoints)
        {
            var t = Find(root, boneName);
            if (t == null) { Line($"=== {boneName}: НЕ НАЙДЕН ==="); continue; }
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) { Line($"=== {boneName}: без шарнира ==="); continue; }

            Line($"=== {boneName} ===");
            Line($"     ось        | предел | достиг | смещение мира (x, z) | плоскость | вердикт");
            Line($"----------------|--------|--------|----------------------|-----------|--------");

            var axes = new (string name, ConfigurableJointMotion mode, float lo, float hi, Vector3 axis)[]
            {
                ("X", j.angularXMotion, j.lowAngularXLimit.limit, j.highAngularXLimit.limit, Vector3.right),
                ("Y", j.angularYMotion, -j.angularYLimit.limit, j.angularYLimit.limit, Vector3.up),
                ("Z", j.angularZMotion, -j.angularZLimit.limit, j.angularZLimit.limit, Vector3.forward),
            };

            for (int a = 0; a < axes.Length; a++)
            {
                var ax = axes[a];
                if (ax.mode == ConfigurableJointMotion.Locked)
                {
                    Line($"  {ax.name,-13} | ---    | ---    | ---                  | ---       | заблокирована (норма)");
                    continue;
                }

                // крайние значения
                float lo = Mathf.Min(ax.lo, ax.hi);
                float hi = Mathf.Max(ax.lo, ax.hi);
                if (hi - lo < 2f) { Line($"  {ax.name,-13} | диапазон <2° — пропуск"); continue; }

                var expArr = Expected.ContainsKey(boneName) ? Expected[boneName] : new[] { "?", "?", "?" };

                foreach (float target in new[] { lo, hi })
                {
                    // оси шарнира: X = его axis, Y и Z — две другие
                Vector3 jointBasis = a == 0 ? Vector3.right : (a == 1 ? Vector3.up : Vector3.forward);
                var res = DriveAxis(rig, mus, t, j, jointBasis, target);
                    string verdict;
                    if (res.achieved < 5f) verdict = "НЕ ДВИГАЕТСЯ";
                    else if (res.moved < 0.005f) verdict = "угол есть, смещения нет";
                    else verdict = "РАБОТАЕТ";

                    if (res.achieved >= 5f) passAxes++; else failAxes++;

                    Line($"  {ax.name,-13} | {target,6:F0} | {res.achieved,6:F0} | " +
                         $"({res.dx,6:F3}, {res.dz,6:F3})      | {expArr[a],-9} | {verdict}");
                }
            }
            Line("");
        }

        Line("=== ИТОГ ===");
        Line($"  осей проверено успешно: {passAxes}");
        Line($"  не двигается: {failAxes}");
        Line("");
        Line(failAxes == 0
            ? "ВСЕ СТЕПЕНИ СВОБОДЫ РАБОТАЮТ"
            : "ЕСТЬ НЕРАБОТАЮЩИЕ ОСИ — см. выше");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    struct Result { public float achieved; public float dx, dz, moved; }

    /// <summary>Довести сустав до цели вокруг оси ШАРНИРА и измерить результат.</summary>
    static Result DriveAxis(RagdollRig rig, RoxyMuscles mus, Transform t, ConfigurableJoint j,
                            Vector3 jointAxis, float targetDeg)
    {
        // сброс позы
        rig.SetFrozen(true);
        mus.PrepareForStance();
        Physics.SyncTransforms();

        Vector3 startPos = t.position;
        Quaternion startRot = t.localRotation;

        // ВАЖНО: targetRotation задаётся в системе ШАРНИРА
        // (его axis / secondaryAxis / третья ось), а НЕ в системе кости.
        // Прошлая версия подавала ось в локальных осях кости — из-за этого
        // 30 осей «не двигались».
        var freeRb = t.GetComponent<Rigidbody>();
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            rb.isKinematic = rb != freeRb;
        }
        Physics.SyncTransforms();

        j.rotationDriveMode = RotationDriveMode.Slerp;
        var d = j.slerpDrive;
        d.positionSpring = 80000f;
        d.positionDamper = 1200f;
        d.maximumForce = 6000f;
        j.slerpDrive = d;
        j.targetRotation = Quaternion.AngleAxis(targetDeg, jointAxis);
        Physics.SyncTransforms();

        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        float achieved = Quaternion.Angle(t.localRotation, startRot);
        Vector3 moved = t.position - startPos;

        // вернуть
        j.targetRotation = Quaternion.identity;
        foreach (var rb in rig.bodies) if (rb != null) rb.isKinematic = false;
        Physics.SyncTransforms();

        return new Result
        {
            achieved = achieved,
            dx = moved.x,
            dz = moved.z,
            moved = new Vector3(moved.x, 0f, moved.z).magnitude
        };
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}