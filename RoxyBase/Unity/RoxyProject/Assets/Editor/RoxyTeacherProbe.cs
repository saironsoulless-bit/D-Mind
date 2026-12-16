using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОДБОР УЧИТЕЛЯ: перебор усилений на «обеих стратегиях» и поиск
/// конфигурации, которая держит стойку 15 с. Результат пишется в файл,
/// чтобы агент мог включить именно его для имитации.
/// </summary>
public static class RoxyTeacherProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\teacher_probe.log";
    const string BestFile = @"C:\SAIRON\RoxyBase\Docs\teacher_best.txt";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[TPROBE] " + s); }

    [MenuItem("Roxy/Учитель: подбор усилений стойки")]
    public static void Run()
    {
        R.Clear();
        L($"# ПОДБОР УЧИТЕЛЯ СТОЙКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();

        var go = new GameObject("TeacherProbe");
        var teacher = go.AddComponent<RoxyTeacher>();
        teacher.rig = rig; teacher.muscles = mus; teacher.balance = bal;
        teacher.Init();

        var hips = Find(root, "Hips");
        var chest = Find(root, "Chest");

        float best = 0f; string bestCfg = "нет";

        // перебор: ошибка/скорость ЦМ и наклон
        foreach (float kpF in new[] { 2f, 6f, 12f, 20f })
            foreach (float kdF in new[] { 0.5f, 1.5f, 3f })
                foreach (float kpT in new[] { 0.5f, 1.5f, 3f })
                {
                    teacher.kpFwd = kpF; teacher.kdFwd = kdF; teacher.kpTilt = kpT;
                    teacher.kdTilt = 0.2f;
                    float tt = RunOnce(root, rig, mus, bal, teacher, hips, chest);
                    if (tt > best)
                    {
                        best = tt;
                        bestCfg = $"kpFwd={kpF} kdFwd={kdF} kpTilt={kpT}";
                    }
                    if (tt >= 15f) break;
                }

        L($"ЛУЧШЕЕ ВРЕМЯ: {best:F2} с при {bestCfg}");
        if (best >= 12f) L("УЧИТЕЛЬ ДЕРЖИТ СТОЙКУ — можно имитировать.");
        else L("УЧИТЕЛЬ НЕ ДЕРЖИТ СТОЙКУ — имитация бессмысленна.");

        File.WriteAllText(BestFile, bestCfg + "\n" + best.ToString("F2") + "s\n", Encoding.UTF8);
        Finish();
    }

    static float RunOnce(GameObject root, RagdollRig rig, RoxyMuscles mus, RoxyBalance bal,
                          RoxyTeacher teacher, Transform hips, Transform chest)
    {
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.25f);
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
        teacher.enabled = true;

        float t = 0f, dt = 1f / 60f, y0 = hips != null ? hips.position.y : 0f;
        var cmdBuf = new List<float[]>();
        for (int i = 0; i < 15 * 60; i++)
        {
            teacher.Step(dt, out float[] cmd);
            Physics.Simulate(dt);
            Physics.SyncTransforms();
            t += dt;
            float hy = hips != null ? hips.position.y : 0f;
            if (hy < y0 - 0.30f) break;
            if (hips != null && chest != null)
            {
                Vector3 up = (chest.position - hips.position).normalized;
                float tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
                if (tilt > 65f) break;
            }
        }
        return t;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
