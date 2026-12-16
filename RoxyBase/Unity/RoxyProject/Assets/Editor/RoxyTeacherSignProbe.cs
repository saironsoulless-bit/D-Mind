using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОИСК РАБОЧЕГО УЧИТЕЛЯ: перебор ЗНАКОВ простого PD-балансировщика.
///
/// ЗАЧЕМ. Прежние учителя (RoxyBalance, RoxyTeacher) падали за ~2.9 с. Одна из
/// причин — перепутанные знаки: у сустава своя ось, и «плюс» команды не
/// везде означает «наклон вперёд». Здесь перебираем 4 знака (лодыжка/бедро ×
/// сагитталь/бок) и смотрим, какая комбинация держит стойку дольше всего.
/// Если найдётся ≥10 с — учитель готов, его можно имитировать и потом снять.
/// </summary>
public static class RoxyTeacherSignProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\teacher_signs.log";
    const string BestFile = @"C:\SAIRON\RoxyBase\Docs\teacher_best.txt";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[TSIGN] " + s); }

    [MenuItem("Roxy/Учитель: перебор знаков PD")]
    public static void Run()
    {
        R.Clear();
        L($"# ПЕРЕБОР ЗНАКОВ PD-УЧИТЕЛЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        var hips = Find(root, "Hips");
        var chest = Find(root, "Chest");

        float best = 0f; string bestSign = "нет";

        foreach (int sAnkle in new[] { -1, 1 })
            foreach (int sHip in new[] { -1, 1 })
                foreach (int sSide in new[] { -1, 1 })
                {
                    float tt = RunOnce(root, rig, mus, bal, hips, chest, sAnkle, sHip, sSide);
                    if (tt > best)
                    {
                        best = tt;
                        bestSign = $"ankle={sAnkle} hip={sHip} side={sSide}";
                    }
                }

        L($"ЛУЧШЕЕ ВРЕМЯ: {best:F2} с при {bestSign}");
        if (best >= 10f) L("УЧИТЕЛЬ НАЙДЕН — можно имитировать.");
        else L("УЧИТЕЛЬ НЕ НАЙДЕН среди этих знаков.");

        File.WriteAllText(BestFile, bestSign + "\n" + best.ToString("F2") + "s\n", Encoding.UTF8);
        Finish();
    }

    static float RunOnce(GameObject root, RagdollRig rig, RoxyMuscles mus, RoxyBalance bal,
                          Transform hips, Transform chest, int sAnkle, int sHip, int sSide)
    {
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.25f);
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);

        float t = 0f, dt = 1f / 60f, y0 = hips != null ? hips.position.y : 0f;

        for (int i = 0; i < 15 * 60; i++)
        {
            bal.Step(dt);   // обновляет com, comVelocity, supportCenter

            Vector3 com = bal.com, sup = bal.supportCenter;
            Vector3 v = bal.comVelocity;
            Vector3 up = (chest.position - hips.position).normalized;
            float tiltFwd = Mathf.Atan2(up.z, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;
            float tiltSide = Mathf.Atan2(up.x, Mathf.Abs(up.y) + 1e-6f) * Mathf.Rad2Deg;

            float eFwd = (com.z - sup.z);
            float eSide = (com.x - sup.x);

            // PD: лодыжка ловит ЦМ, бедро — наклон
            float ankleFwd = sAnkle * (120f * eFwd + 12f * v.z + 0.4f * tiltFwd);
            float ankleSide = sSide * (120f * eSide + 12f * v.x + 0.4f * tiltSide);
            float hipFwd = sHip * (80f * eFwd + 8f * v.z + 0.8f * tiltFwd);
            float hipSide = sSide * (80f * eSide + 8f * v.x + 0.8f * tiltSide);

            ankleFwd = Mathf.Clamp(ankleFwd, -10f, 10f);
            ankleSide = Mathf.Clamp(ankleSide, -8f, 8f);
            hipFwd = Mathf.Clamp(hipFwd, -15f, 15f);
            hipSide = Mathf.Clamp(hipSide, -10f, 10f);

            mus.SetTarget2D("Left leg", hipFwd, hipSide);
            mus.SetTarget2D("Right leg", hipFwd, -hipSide);
            mus.SetTarget2D("Left Foot", ankleFwd, ankleSide);
            mus.SetTarget2D("Right Foot", ankleFwd, -ankleSide);
            mus.SetTarget2D("Left Knee", 0f, 0f);
            mus.SetTarget2D("Right Knee", 0f, 0f);

            Physics.Simulate(dt);
            Physics.SyncTransforms();
            t += dt;

            float hy = hips != null ? hips.position.y : 0f;
            if (hy < y0 - 0.3f) break;
            float tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
            if (tilt > 65f) break;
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
