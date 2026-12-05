using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// КАЛИБРОВКА МОМЕНТА.
///
/// Привод через targetRotation почти не влияет на наклон (замер: ~1°).
/// Причина: ось голеностопа Y — вертикальная (скрутка), а наклон тела
/// ловится осью X. Плюс targetRotation жёстко держит угол и не передаёт
/// момент вверх по цепочке.
///
/// Проверяем прямой путь: приложить МОМЕНТ (AddTorque) к голени и тазу,
/// как это делает мышца. Подбираем знак.
/// </summary>
public static class RoxyTorqueProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/torque_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }
    static void Head(string s) { Line(""); Line("== " + s + " =="); }

    [MenuItem("Roxy/Калибровка момента")]
    public static void Run()
    {
        R.Clear();
        Line($"# КАЛИБРОВКА МОМЕНТА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        var hips = Find(root, "Hips");
        var lKnee = Find(root, "Left Knee");
        var rKnee = Find(root, "Right Knee");

        // ---------- A. момент к голени: отклик наклона ----------
        Head("A. МОМЕНТ К ГОЛЕНИ (AddTorque, 0.4 с)");
        Line("  момент | наклон вперёд Δ | наклон вбок Δ | ЦМ.z Δ");

        foreach (float torque in new[] { 0f, 50f, -50f, 150f, -150f })
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = false;
            foreach (var m in mus.All) mus.SetTarget(m.bone, 0f);
            Physics.SyncTransforms();

            for (int i = 0; i < 12; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            bal.Step(1f / 60f);
            float t0 = bal.tiltFwdDeg, s0 = bal.tiltSideDeg;
            Vector3 c0 = bal.com;

            var lkrb = lKnee.GetComponent<Rigidbody>();
            var rkrb = rKnee.GetComponent<Rigidbody>();
            for (int i = 0; i < 24; i++)
            {
                if (lkrb != null) { lkrb.WakeUp(); lkrb.AddTorque(Vector3.right * torque, ForceMode.Force); }
                if (rkrb != null) { rkrb.WakeUp(); rkrb.AddTorque(Vector3.right * torque, ForceMode.Force); }
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            bal.Step(1f / 60f);

            Line($"  {torque,6:F0} | {bal.tiltFwdDeg - t0,14:F2}° | {bal.tiltSideDeg - s0,13:F2}° | " +
                 $"{(bal.com.z - c0.z) * 100,6:F2} см");
        }

        // ---------- B. момент к тазу ----------
        Head("B. МОМЕНТ К ТАЗУ (AddTorque, 0.4 с)");
        Line("  момент | наклон вперёд Δ | ЦМ.z Δ");
        foreach (float torque in new[] { 100f, -100f })
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = false;
            foreach (var m in mus.All) mus.SetTarget(m.bone, 0f);
            Physics.SyncTransforms();
            for (int i = 0; i < 12; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            bal.Step(1f / 60f);
            float t0 = bal.tiltFwdDeg; Vector3 c0 = bal.com;

            var hrb = hips.GetComponent<Rigidbody>();
            for (int i = 0; i < 24; i++)
            {
                if (hrb != null) { hrb.WakeUp(); hrb.AddTorque(Vector3.right * torque, ForceMode.Force); }
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            bal.Step(1f / 60f);
            Line($"  {torque,6:F0} | {bal.tiltFwdDeg - t0,14:F2}° | {(bal.com.z - c0.z) * 100,6:F2} см");
        }

        // ---------- C. ПРОПОРЦИОНАЛЬНОЕ УДЕРЖАНИЕ ----------
        Head("C. ПРОПОРЦИОНАЛЬНОЕ УДЕРЖАНИЕ (момент = -k * наклон)");
        Line("  kp | 10 с: высота таза | наклон в конце | макс наклон");

        foreach (float kp in new[] { 200f, 500f, 1000f, 2000f })
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = false;
            foreach (var m in mus.All) mus.SetTarget(m.bone, 0f);
            Physics.SyncTransforms();

            float h0 = hips.position.y;
            float maxTilt = 0f;
            var lkrb = lKnee.GetComponent<Rigidbody>();
            var rkrb = rKnee.GetComponent<Rigidbody>();

            for (int i = 0; i < 600; i++)
            {
                bal.Step(1f / 60f);
                float tiltRad = bal.tiltFwdDeg * Mathf.Deg2Rad;
                float tq = -kp * tiltRad;
                if (lkrb != null) { lkrb.WakeUp(); lkrb.AddTorque(Vector3.right * tq, ForceMode.Force); }
                if (rkrb != null) { rkrb.WakeUp(); rkrb.AddTorque(Vector3.right * tq, ForceMode.Force); }
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
            }
            Line($"  {kp,6:F0} | {100f * hips.position.y / h0,6:F0}% | " +
                 $"{bal.tiltFwdDeg,8:F1}° | {maxTilt,6:F1}°");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;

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