using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЕСТЬ ЛИ РАБОТАЮЩИЙ УЧИТЕЛЬ СТОЙКИ (подбор усилений PD) НА ТЕКУЩЕЙ ФИЗИКЕ.
///
/// ЗАЧЕМ. Все прежние подборы усилений делались до исправлений (жёсткость x5,
/// ось лодыжки, тонус, мягкий торс). Сейчас другое окружение — и если PD может
/// держать стойку, это (а) докажет, что физика позволяет, (б) даст учителя для
/// имитации, который затем снимается.
///
/// Перебираем усиления и время до падения; печатаем лучшие и пишем их в
/// файл, чтобы потом использовать в имитации.
/// </summary>
public static class RoxyPdTeacherProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\pd_teacher.log";
    const string BestFile = @"C:\SAIRON\RoxyBase\Docs\pd_teacher_best.txt";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[PDT] " + s); }

    [MenuItem("Roxy/Есть ли учитель стойки (подбор PD)")]
    public static void Run()
    {
        R.Clear();
        L($"# ПОДБОР PD-УЧИТЕЛЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        L($"таблица: hip {RoxyMuscles.ForceFor("hip")} knee {RoxyMuscles.ForceFor("knee")} ankle {RoxyMuscles.ForceFor("ankle")}");
        L($"жёсткости: hip {RoxyMuscles.SpringFor("hip")} knee {RoxyMuscles.SpringFor("knee")} ankle {RoxyMuscles.SpringFor("ankle")}");

        float best = 0f; string bestCfg = "нет";
        foreach (float kp in new[] { 60f, 150f, 300f })
            foreach (float kd in new[] { 15f, 40f, 90f })
                foreach (float tg in new[] { 120f, 300f, 600f })
                    foreach (float ag in new[] { 2f, 6f, 12f })
                    {
                        bal.kp = kp; bal.kd = kd; bal.tiltGain = tg; bal.ankleGain = ag;
                        float tt = RunOnce(root, rig, mus, bal, hips, chest);
                        if (tt > best)
                        {
                            best = tt;
                            bestCfg = $"kp={kp:F0} kd={kd:F0} tiltGain={tg:F0} ankleGain={ag:F0}";
                        }
                    }

        L("");
        L($"ЛУЧШЕЕ ВРЕМЯ: {best:F2} с при {bestCfg}");
        if (best >= 8f) L("ВЫВОД: PD может держать стойку — учитель есть, физика позволяет.");
        else L("ВЫВОД: PD не держит стойку даже с подобранными усилениями — учителя нет.");

        File.WriteAllText(BestFile, bestCfg + "\n" + best.ToString("F2") + "s\n", Encoding.UTF8);
        Finish();
    }

    static float RunOnce(GameObject root, RagdollRig rig, RoxyMuscles mus, RoxyBalance bal, Transform hips, Transform chest)
    {
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.25f);
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
        for (int k = 0; k < 6; k++) mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], 0f, 0f);
        bal.enabledBalance = true;

        float t = 0f, dt = 1f / 60f, y0 = hips != null ? hips.position.y : 0f;
        for (int i = 0; i < 15 * 60; i++)
        {
            bal.Step(dt);
            Physics.Simulate(dt);
            Physics.SyncTransforms();
            t += dt;
            float hy = hips != null ? hips.position.y : 0f;
            if (hy < y0 - 0.3f) break;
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
