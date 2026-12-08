using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ МОБИЛЬНОСТЬ ДАЁТ НУЛИ — ПОШАГОВАЯ ПРОВЕРКА.
///
/// Замер mobility: ВСЕ суставы 0.0° при цели ±30-60°, даже с силой x1000.
/// Это не «слабые мышцы», это сломанный замер. Проверяем каждый шаг:
///   1. доходит ли SetTarget до joint.targetRotation
///   2. включается ли привод (RestoreAll)
///   3. двигается ли кость физически
///   4. меняются ли МИРОВЫЕ координаты стопы
/// </summary>
public static class RoxyMobilityDiag
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/mobility_diag.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Диагностика мобильности")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА МОБИЛЬНОСТИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        if (body != null) body.externalStep = true;
        rig.EnsureInit(); mus.EnsureInit();
        // РАЗМОРОЗИТЬ: в сцене фиксатор может быть включён.
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        var jt = Find(rig, "Left leg");
        var ft = Find(rig, "Left Foot");
        var j = jt.GetComponent<ConfigurableJoint>();
        var rb = jt.GetComponent<Rigidbody>();

        Line($"сустав: Left leg, кость: {jt.name}");
        Line($"  Rigidbody: {(rb != null ? $"масса {rb.mass:F2}, kinematic {rb.isKinematic}" : "НЕТ")}");
        Line($"  Joint: connectedBody = {(j.connectedBody != null ? j.connectedBody.name : "НЕТ (мир)")}");
        Line($"  Joint: rotationDriveMode = {j.rotationDriveMode}");
        Line($"  Joint: targetRotation = {j.targetRotation}");
        Line($"  Joint: slerpDrive spring={j.slerpDrive.positionSpring:F0} " +
             $"damper={j.slerpDrive.positionDamper:F0} force={j.slerpDrive.maximumForce:F0}");
        Line($"  Joint: axis = {j.axis}");
        Line($"  Joint: limits X {j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}");
        Line($"  Joint: angularXMotion = {j.angularXMotion}");
        Line("");

        // 1. ДОХОДИТ ЛИ SetTarget
        Line("=== 1. ДОХОДИТ ЛИ SetTarget ДО ШАРНИРА ===");
        mus.SetTarget("Left leg", 40f);
        Line($"  после SetTarget(40): targetRotation = {j.targetRotation}");
        Line($"  угол targetRotation: {j.targetRotation.eulerAngles}");
        Line("");

        // 2. ВКЛЮЧАЕТСЯ ЛИ ПРИВОД
        Line("=== 2. ВКЛЮЧАЕТСЯ ЛИ ПРИВОД ===");
        mus.RestoreAll();
        Line($"  после RestoreAll: spring={j.slerpDrive.positionSpring:F0} " +
             $"damper={j.slerpDrive.positionDamper:F0} force={j.slerpDrive.maximumForce:F0}");
        Line($"  rotationDriveMode = {j.rotationDriveMode}");
        Line("");

        // 3. ДВИГАЕТСЯ ЛИ КОСТЬ
        Line("=== 3. ДВИГАЕТСЯ ЛИ КОСТЬ ФИЗИЧЕСКИ ===");
        Quaternion q0 = jt.localRotation;
        Vector3 p0 = ft.position;
        for (int i = 0; i < 90; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Quaternion q1 = jt.localRotation;
        Vector3 p1 = ft.position;

        float ang = Quaternion.Angle(q0, q1);
        float moved = Vector3.Distance(p0, p1) * 100f;
        Line($"  кость повернулась на {ang:F2}°");
        Line($"  стопа сместилась на {moved:F2} см");
        Line($"  стопа была ({p0.x:F3},{p0.y:F3},{p0.z:F3})");
        Line($"  стопа стала ({p1.x:F3},{p1.y:F3},{p1.z:F3})");
        Line("");

        // 4. А ЕСЛИ ПОДВЕСИТЬ ТАЗ?
        Line("=== 4. С ПОДВЕШЕННЫМ ТАЗОМ ===");
        var prb = rig.pelvis.GetComponent<Rigidbody>();
        if (prb != null) { prb.isKinematic = true; Line("  таз заморожен"); }
        mus.RelaxAll();
        Physics.SyncTransforms();
        for (int i = 0; i < 20; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        mus.SetTarget("Left leg", 40f);
        mus.RestoreAll();
        Quaternion q2 = jt.localRotation;
        Vector3 p2 = ft.position;
        for (int i = 0; i < 90; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Quaternion q3 = jt.localRotation;
        Vector3 p3 = ft.position;
        Line($"  кость повернулась на {Quaternion.Angle(q2, q3):F2}°");
        Line($"  стопа сместилась на {Vector3.Distance(p2, p3) * 100f:F2} см");
        Line("");

        // 5. ПРЯМАЯ ЗАПИСЬ ВЕСА — работает ли физика вообще
        Line("=== 5. ПРЯМОЙ AddTorque (физика вообще живая?) ===");
        if (rb != null && !rb.isKinematic)
        {
            Vector3 before = ft.position;
            rb.AddTorque(Vector3.right * 500f, ForceMode.Force);
            for (int i = 0; i < 30; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            Line($"  стопа сместилась на {Vector3.Distance(before, ft.position) * 100f:F2} см");
        }
        else Line("  кость kinematic — момент не применить");

        Line("");
        Line("=== ЧТО ЭТО ЗНАЧИТ ===");
        Line("  Если шаг 1 даёт targetRotation != identity, но шаг 3 даёт 0° —");
        Line("  привод не тянет: проблема в drive/connectedBody/массе.");
        Line("  Если шаг 5 даёт смещение — физика живая, дело в приводе.");

        Finish();
    }

    static Transform Find(RagdollRig rig, string name)
    {
        foreach (var b in rig.bones) if (b != null && b.name == name) return b;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}