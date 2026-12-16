using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// КАКАЯ ОСЬ ДВИГАЕТ НОГУ ВПЕРЁД.
///
/// ЗАМЕР (body_diag): ось бедра = (-0.03, -1.00, 0.00), то есть ВЕРТИКАЛЬНАЯ.
/// Значит angularX (-25..25) крутит бедро ВОКРУГ ВЕРТИКАЛИ — нога
/// поворачивается носком внутрь/наружу, а не выносится вперёд.
/// angularY у бедра = 120° — вот где вынос.
///
/// Спинной мозг подаёт угол так:
///   qF = AngleAxis(fwdDeg, mm.axisLocal);   // ← это ось X шарнира
///   j.targetRotation = qS * qF;
/// Если mm.axisLocal — вертикаль, то «угол вперёд» на деле крутит ногу
/// вокруг вертикали. Отсюда «не выносит ни вперёд ни назад».
///
/// Проверяем ПРЯМО: подаём поворот вокруг X, вокруг Y, вокруг Z и смотрим,
/// куда реально уезжает СТОПА в мире (вперёд / вбок / вверх).
/// </summary>
public static class RoxyHipAxisProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hip_axis.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Какая ось двигает ногу")]
    public static void Run()
    {
        R.Clear();
        Line($"# КАКАЯ ОСЬ ДВИГАЕТ НОГУ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        var legT = Find(root, "Left leg");
        var footT = Find(root, "Left Foot");
        var j = legT.GetComponent<ConfigurableJoint>();

        Line($"бедро: ось ({j.axis.x:F2},{j.axis.y:F2},{j.axis.z:F2})");
        Line($"пределы X {j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}, " +
             $"Y ±{j.angularYLimit.limit:F0}, Z ±{j.angularZLimit.limit:F0}");
        Line("");
        Line("Подаём поворот вокруг каждой оси и смотрим, КУДА УЕХАЛА СТОПА");
        Line($"(в мире: вперёд = +Z, вбок = +X, вверх = +Y)");
        Line("");
        Line($"{"подали",-24} | {"стопа: вперёд",14} | {"вбок",10} | {"вверх",10} | куда");
        Line("-------------------------|----------------|------------|------------|--------");

        // базовая позиция стопы
        Vector3 foot0 = MeasureFoot(root, rig, mus, null, 0f);
        Line($"{"покой",-24} | {0,14:F1} | {0,10:F1} | {0,10:F1} | —");
        Line("");

        // вокруг мировых осей
        foreach (var (axName, axDir) in new[] {
            ("X (вправо)", Vector3.right),
            ("Y (вверх)", Vector3.up),
            ("Z (вперёд)", Vector3.forward) })
        {
            foreach (float deg in new[] { 30f, -30f })
            {
                Vector3 p = MeasureFoot(root, rig, mus, axDir, deg);
                Vector3 d = p - foot0;
                string where = Mathf.Abs(d.z) > Mathf.Abs(d.x)
                    ? (d.z > 0 ? "ВПЕРЁД" : "НАЗАД")
                    : (Mathf.Abs(d.x) > 0.005f ? (d.x > 0 ? "вбок вправо" : "вбок влево") : "на месте");
                Line($"{axName + " " + deg,-24} | {d.z * 100,14:F1} | {d.x * 100,10:F1} | {d.y * 100,10:F1} | {where}");
            }
        }

        // вокруг локальной оси шарнира
        Line("");
        Line("И вокруг ЛОКАЛЬНОЙ оси шарнира (как делает спинной мозг):");
        foreach (float deg in new[] { 25f, -25f })
        {
            Vector3 p = MeasureFootLocal(root, rig, mus, j, deg);
            Vector3 d = p - foot0;
            string where = Mathf.Abs(d.z) > Mathf.Abs(d.x)
                ? (d.z > 0 ? "ВПЕРЁД" : "НАЗАД")
                : (Mathf.Abs(d.x) > 0.005f ? (d.x > 0 ? "вбок вправо" : "вбок влево") : "на месте");
            Line($"{"локальная ось " + deg,-24} | {d.z * 100,14:F1} | {d.x * 100,10:F1} | {d.y * 100,10:F1} | {where}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    /// <summary>Повернуть бедро вокруг МИРОВОЙ оси и вернуть позицию стопы.</summary>
    static Vector3 MeasureFoot(GameObject root, RagdollRig rig, RoxyMuscles mus,
                               Vector3? worldAxis, float deg)
    {
        ResetPose(rig, mus);
        var legT = Find(root, "Left leg");
        var j = legT.GetComponent<ConfigurableJoint>();

        if (worldAxis.HasValue)
        {
            // targetRotation задаётся в локальных координатах шарнира,
            // поэтому переводим мировую ось в локальную
            Vector3 localAx = legT.InverseTransformDirection(worldAxis.Value).normalized;
            j.targetRotation = Quaternion.AngleAxis(deg, localAx);
            var d = j.slerpDrive;
            d.positionSpring = 3000f; d.positionDamper = 300f; d.maximumForce = 3000f;
            j.slerpDrive = d;
        }

        for (int i = 0; i < 60; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        return Find(root, "Left Foot").position;
    }

    static Vector3 MeasureFootLocal(GameObject root, RagdollRig rig, RoxyMuscles mus,
                                    ConfigurableJoint j, float deg)
    {
        ResetPose(rig, mus);
        j.targetRotation = Quaternion.AngleAxis(deg, j.axis.normalized);
        var d = j.slerpDrive;
        d.positionSpring = 3000f; d.positionDamper = 300f; d.maximumForce = 3000f;
        j.slerpDrive = d;
        for (int i = 0; i < 60; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        return Find(root, "Left Foot").position;
    }

    static void ResetPose(RagdollRig rig, RoxyMuscles mus)
    {
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int i = 0; i < 10; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}