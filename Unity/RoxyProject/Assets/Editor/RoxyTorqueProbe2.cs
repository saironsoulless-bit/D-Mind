using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 19: держит ли ПД по моменту, если начать СРАЗУ
/// и с ПРАВИЛЬНЫМ знаком. Добавляем демпфирование по угловой скорости.
/// </summary>
public static class RoxyTorqueProbe2
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/torque_probe2.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }
    static void Head(string s) { Line(""); Line("== " + s + " =="); }

    [MenuItem("Roxy/Калибровка момента 2")]
    public static void Run()
    {
        R.Clear();
        Line($"# КАЛИБРОВКА МОМЕНТА 2  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        // начальный наклон
        rig.ResetPose();
        Physics.SyncTransforms();
        bal.Step(1f / 60f);
        Line($"стартовый наклон: вперёд={bal.tiltFwdDeg:F2}° вбок={bal.tiltSideDeg:F2}°");
        Line($"стартовый ЦМ: ({bal.com.x:F3},{bal.com.y:F3},{bal.com.z:F3})");
        Line($"опора: ({bal.supportCenter.x:F3},{bal.supportCenter.y:F3},{bal.supportCenter.z:F3})");

        Head("ПД ПО МОМЕНТУ (10 с), старт сразу");
        Line("  kp | kd | высота | наклон кон | макс | ЦМ.xz ошибка");

        foreach (var (kp, kd) in new[] {
            (300f, 60f), (800f, 150f), (2000f, 300f),
            (5000f, 600f), (5000f, 1500f), (10000f, 2000f) })
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = false;
            foreach (var m in mus.All) mus.SetTarget(m.bone, 0f);
            Physics.SyncTransforms();

            float h0 = hips.position.y;
            float maxTilt = 0f;
            float prevTilt = bal.tiltFwdDeg;
            var lkrb = lKnee.GetComponent<Rigidbody>();
            var rkrb = rKnee.GetComponent<Rigidbody>();
            var hrb = hips.GetComponent<Rigidbody>();

            for (int i = 0; i < 600; i++)
            {
                bal.Step(1f / 60f);

                float tilt = bal.tiltFwdDeg;
                float tiltRate = (tilt - prevTilt) * 60f;    // град/с
                prevTilt = tilt;

                // ПД: возвращаем к нулю. Знак: -50 Н·м даёт +12° =>
                // чтобы убрать положительный наклон, нужен ПОЛОЖИТЕЛЬНЫЙ момент.
                float tq = kp * (tilt * Mathf.Deg2Rad) + kd * (tiltRate * Mathf.Deg2Rad);

                if (lkrb != null) { lkrb.WakeUp(); lkrb.AddTorque(Vector3.right * tq, ForceMode.Force); }
                if (rkrb != null) { rkrb.WakeUp(); rkrb.AddTorque(Vector3.right * tq, ForceMode.Force); }
                if (hrb != null) { hrb.WakeUp(); hrb.AddTorque(Vector3.right * tq * 0.5f, ForceMode.Force); }

                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
            }
            Line($"  {kp,5:F0} | {kd,5:F0} | {100f * hips.position.y / h0,5:F0}% | " +
                 $"{bal.tiltFwdDeg,7:F1}° | {maxTilt,6:F1}° | {bal.comError * 100:F1} см");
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