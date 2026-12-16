using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ШИРИНА СТОЙКИ КАК ЛЕЧЕНИЕ БИСТАБИЛЬНОСТИ.
///
/// Замер: при одинаковых условиях она даёт то 12%, то 100%. Это бистабильная
/// система — равновесие на острие ножа. Эволюция не может сойтись, потому
/// что фитнес зависит от того, в какую яму упал конкретный прогон.
///
/// Ширина стойки сейчас 0.17 м — очень узко для куклы 105 кг ростом 1.75 м.
/// Человек стоит с ногами примерно на ширине таза (0.25-0.30 м).
/// Широкая стойка даёт запас по ЦМ и убирает острие.
///
/// Замер: перебираем ширину и смотрим разброс.
/// </summary>
public static class RoxyStanceProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/stance.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Ширина стойки")]
    public static void Run()
    {
        R.Clear();
        Line($"# ШИРИНА СТОЙКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("ширина | попытки             | разброс | вердикт");
        Line("-------|---------------------|---------|--------");

        foreach (float w in new[] { 0.17f, 0.22f, 0.26f, 0.30f, 0.34f, 0.40f })
        {
            var res = new float[3];
            for (int k = 0; k < 3; k++) res[k] = RunOne(w);
            float sp = Mathf.Max(res[0], Mathf.Max(res[1], res[2]))
                     - Mathf.Min(res[0], Mathf.Min(res[1], res[2]));
            float avg = (res[0] + res[1] + res[2]) / 3f;
            string v = sp < 5f ? "СТАБИЛЬНО" : (avg > 80f ? "стоит, но шум" : "хаос");
            Line($"{w,6:F2} | {res[0],4:F0}% {res[1],4:F0}% {res[2],4:F0}% | {sp,6:F1}% | {v}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float RunOne(float width)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();

        // РАЗДВИНУТЬ СТОПЫ: это физическая настройка позы, не контроллер
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        var hips = Find(root, "Hips");
        if (lf != null && rf != null && hips != null)
        {
            float half = width * 0.5f;
            float cx = hips.position.x;
            var lp = lf.position; lp.x = cx - half; lf.position = lp;
            var rp = rf.position; rp.x = cx + half; rf.position = rp;
            Physics.SyncTransforms();
        }

        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        body.ResetState();

        var pelvis = rig.pelvis;
        float h0 = pelvis.position.y;
        float minH = h0;

        for (int i = 0; i < 600; i++)
        {
            foreach (var m in mus.All)
            {
                var j = m.joint;
                if (j == null) continue;
                j.rotationDriveMode = RotationDriveMode.Slerp;
                var d = j.slerpDrive;
                d.positionSpring = RoxyMuscles.SpringFor(m.group);
                d.positionDamper = RoxyMuscles.DamperFor(m.group);
                d.maximumForce = RoxyMuscles.ForceFor(m.group);
                j.slerpDrive = d;
                j.targetRotation = Quaternion.identity;
            }
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
            minH = Mathf.Min(minH, pelvis.position.y);
        }

        return 100f * minH / h0;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}