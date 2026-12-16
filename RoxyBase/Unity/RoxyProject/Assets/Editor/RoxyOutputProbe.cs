using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ВЫДАЁТ СЕТЬ: углы и СИЛА.
///
/// Замер muscle_audit: все 8 суставов имеют активацию РОВНО 50%.
/// Это значит выходы силы = 0 (activation = (0+1)/2 = 0.5), то есть сеть
/// НЕ управляет силой. Она стоит на равномерных 50% по всем 46 мышцам.
///
/// Проверяем сырые выходы сети: первая половина — углы, вторая — сила.
/// </summary>
public static class RoxyOutputProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/outputs.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Выходы сети")]
    public static void Run()
    {
        R.Clear();
        Line($"# ВЫХОДЫ СЕТИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>();
        if (cord == null) cord = root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = MotorJoints;
        cord.brainPath = BrainPath;
        cord.EnsureInit();
        cord.LoadBrain();

        physicsSetup();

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
        body.ResetState();
        cord.active = true;

        Line("");
        Line($"входов {cord.SensorCount}, выходов {cord.MotorCount}");
        Line("");
        Line("=== СЫРЫЕ ВЫХОДЫ ЧЕРЕЗ 3 С СТОЙКИ ===");

        for (int i = 0; i < 180; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
        }

        var m = cord.lastMotor;
        Line($"{"сустав",-12} | {"угол (сырой)",14} | {"сила (сырой)",13} | активация%");
        Line("-------------|----------------|---------------|----------");
        for (int i = 0; i < MotorJoints.Length; i++)
        {
            float angOut = m[i];
            float fOut = i + MotorJoints.Length < m.Length ? m[i + MotorJoints.Length] : 0f;
            float act = Mathf.Clamp01((fOut + 1f) * 0.5f) * 100f;
            Line($"{MotorJoints[i],-12} | {angOut,14:F3} | {fOut,13:F3} | {act,8:F0}");
        }

        float angMin = 999f, angMax = -999f, fMin = 999f, fMax = -999f;
        for (int i = 0; i < MotorJoints.Length; i++)
        {
            angMin = Mathf.Min(angMin, m[i]);
            angMax = Mathf.Max(angMax, m[i]);
            if (i + MotorJoints.Length < m.Length)
            {
                fMin = Mathf.Min(fMin, m[i + MotorJoints.Length]);
                fMax = Mathf.Max(fMax, m[i + MotorJoints.Length]);
            }
        }
        Line("");
        Line($"диапазон углов: {angMin:F3} .. {angMax:F3}  (размах {angMax - angMin:F3})");
        Line($"диапазон силы:  {fMin:F3} .. {fMax:F3}  (размах {fMax - fMin:F3})");
        Line("");
        if (Mathf.Abs(fMax - fMin) < 0.05f)
            Line("СЕТЬ НЕ УПРАВЛЯЕТ СИЛОЙ — все выходы одинаковые");
        if (Mathf.Abs(angMax - angMin) < 0.05f)
            Line("СЕТЬ НЕ УПРАВЛЯЕТ УГЛАМИ — все выходы одинаковые");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void physicsSetup()
    {
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
    }
}