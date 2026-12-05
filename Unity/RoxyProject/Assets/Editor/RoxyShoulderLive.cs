using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПЛЕЧО: ПРОВЕРКА НА ЖИВОЙ КУКЛЕ.
///
/// Прошлые тесты замораживали тела — это ломало контакты и давало ложные
/// результаты. Здесь кукла полностью динамическая (как в игре), и мы
/// просто подаём цели в плечо, а потом смотрим, какой угол достигнут.
/// </summary>
public static class RoxyShoulderLive
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/shoulder_live.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Плечо на живой кукле")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПЛЕЧО НА ЖИВОЙ КУКЛЕ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("spring | maxForce | цель | достигнуто | вердикт");

        foreach (var (sp, mf) in new[] {
            (1500f, 120f), (4000f, 300f), (8000f, 600f),
            (12000f, 1000f), (20000f, 1800f) })
        {
            foreach (float target in new[] { -85f, 85f })
            {
                float got = RunOne(sp, mf, target);
                string verdict = got > 60f ? "ПОЛНЫЙ" : (got > 30f ? "частично" : "НЕТ");
                Line($"{sp,6:F0} | {mf,8:F0} | {target,5:F0}° | {got,9:F1}° | {verdict}");
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float RunOne(float sp, float mf, float target)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // поставить в стойку, как в игре
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        RoxyMuscles.Muscle? tgt = null;
        foreach (var m in mus.All) if (m.bone == "Left Arm") { tgt = m; break; }
        if (tgt == null) return 0f;

        var mm = tgt.Value;
        var j = mm.joint;
        var t = j.transform;

        var d = j.slerpDrive;
        d.positionSpring = sp;
        d.positionDamper = sp * 0.1f;
        d.maximumForce = mf;
        j.slerpDrive = d;
        j.rotationDriveMode = RotationDriveMode.Slerp;

        var rest = t.localRotation;
        j.targetRotation = Quaternion.AngleAxis(target, mm.axisLocal);

        // полная физика, никаких заморозок
        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        float a = Quaternion.Angle(t.localRotation, rest);
        j.targetRotation = Quaternion.identity;
        return a;
    }
}