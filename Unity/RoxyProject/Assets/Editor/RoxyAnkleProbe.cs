using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 20: ankle strategy через момент К СТОПЕ.
///
/// Стопа — точка контакта. Момент к стопе вокруг горизонтальной оси
/// напрямую меняет центр давления — это и есть ankle strategy человека.
/// Проверяем отклик и ПД с логом по кадрам, чтобы увидеть колебания.
/// </summary>
public static class RoxyAnkleProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/ankle_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }
    static void Head(string s) { Line(""); Line("== " + s + " =="); }

    [MenuItem("Roxy/Тест голеностопа")]
    public static void Run()
    {
        R.Clear();
        Line($"# ANKLE STRATEGY  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        var hips = Find(root, "Hips");
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        var lfrb = lf.GetComponent<Rigidbody>();
        var rfrb = rf.GetComponent<Rigidbody>();
        var hrb = hips.GetComponent<Rigidbody>();

        void Prep()
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = false;
            foreach (var m in mus.All) mus.SetTarget(m.bone, 0f);
            Physics.SyncTransforms();
            for (int i = 0; i < 6; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            bal.Step(1f / 60f);
        }

        // ---------- A. отклик момента к стопе ----------
        Head("A. МОМЕНТ К СТОПЕ (world X), 0.3 с");
        Line("  момент | наклон Δ | ЦМ.z Δ | стопа Y");

        foreach (float tq in new[] { 0f, 30f, -30f, 100f, -100f })
        {
            Prep();
            float t0 = bal.tiltFwdDeg; Vector3 c0 = bal.com;
            for (int i = 0; i < 18; i++)
            {
                lfrb.WakeUp(); rfrb.WakeUp();
                lfrb.AddTorque(Vector3.right * tq, ForceMode.Force);
                rfrb.AddTorque(Vector3.right * tq, ForceMode.Force);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            bal.Step(1f / 60f);
            Line($"  {tq,6:F0} | {bal.tiltFwdDeg - t0,7:F2}° | {(bal.com.z - c0.z) * 100,6:F2} см | " +
                 $"{lf.position.y:F4}");
        }

        // ---------- B. ПД к стопе с логом ----------
        Head("B. ПД К СТОПЕ (лог по 0.5 с)");
        foreach (var (kp, kd) in new[] { (150f, 30f), (400f, 80f), (1000f, 200f) })
        {
            Prep();
            float h0 = hips.position.y;
            float prev = bal.tiltFwdDeg;
            Line($"  --- kp={kp} kd={kd} ---");
            for (int i = 0; i < 600; i++)
            {
                bal.Step(1f / 60f);
                float tilt = bal.tiltFwdDeg;
                float rate = (tilt - prev) * 60f;
                prev = tilt;

                // +момент уменьшает наклон вперёд (замер выше)
                float tq = kp * tilt * Mathf.Deg2Rad + kd * rate * Mathf.Deg2Rad;
                lfrb.WakeUp(); rfrb.WakeUp();
                lfrb.AddTorque(Vector3.right * tq, ForceMode.Force);
                rfrb.AddTorque(Vector3.right * tq, ForceMode.Force);

                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();

                if (i % 30 == 0 && i <= 300)
                    Line($"    t={i / 60f:F1} наклон={bal.tiltFwdDeg,7:F2}° " +
                         $"момент={tq,8:F1} таз={100f * hips.position.y / h0,4:F0}%");
            }
            Line($"    ИТОГ: таз={100f * hips.position.y / h0:F0}% наклон={bal.tiltFwdDeg:F1}°");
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