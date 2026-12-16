using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ГНЁТСЯ ЛИ КОЛЕНО — проверка гипотезы заказчика.
///
/// ЗАКАЗЧИК: «есть вероятность, что она не сгибает колено. Ноги одинаковой
/// длины, стоя по середине обе касаются пола, но когда она начинает
/// переносить вес — одна нога отрывается».
///
/// Логика: если колено не гнётся, то при переносе веса на одну ногу вторая
/// НЕ УКОРАЧИВАЕТСЯ, и её стопа отрывается от пола — кукла теряет опору
/// и падает. Именно это видно в замерах: перенос 83% ценой падения.
///
/// Проверяем напрямую:
///   1. Гнётся ли колено вообще (подаём цель на сгиб, меряем угол);
///   2. Поднимается ли стопа при сгибе колена (укорочение ноги);
///   3. Что происходит со стопой при переносе веса.
/// </summary>
public static class RoxyKneeBendProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    const string OutLog = "C:/SAIRON/Roxy/Docs/knee_bend.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Гнётся ли колено")]
    public static void Run()
    {
        R.Clear();
        Line($"# ГНЁТСЯ ЛИ КОЛЕНО  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Гипотеза заказчика: колено не гнётся, поэтому при переносе веса");
        Line("вторая нога не укорачивается, стопа отрывается — и кукла падает.");
        Line("");
        Line($"{"сгиб колена",-13} | {"угол L",8} | {"угол R",8} | {"стопа L Y",10} | {"стопа R Y",10} | {"таз Y",7}");
        Line("--------------|----------|----------|------------|------------|--------");

        foreach (float bend in new[] { 0f, -20f, -40f, -60f, -80f })
        {
            var m = Measure(bend);
            Line($"{"цель " + bend + "°",-13} | {m.angL,8:F1} | {m.angR,8:F1} | " +
                 $"{m.footLY,10:F3} | {m.footRY,10:F3} | {m.pelvisY,7:F3}");
        }

        Line("");
        Line("Если угол почти не меняется при цели -80°, колено НЕ ГНЁТСЯ.");
        Line("Если стопа поднимается при сгибе — нога укорачивается, это норма.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    struct M
    {
        public float angL, angR, footLY, footRY, pelvisY;
    }

    static M Measure(float bendDeg)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        var lk = Find(root, "Left Knee");
        var rk = Find(root, "Right Knee");
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");

        Quaternion lk0 = lk != null ? lk.localRotation : Quaternion.identity;
        Quaternion rk0 = rk != null ? rk.localRotation : Quaternion.identity;

        // подаём сгиб с ПОЛНОЙ силой напрямую через мышцы
        mus.RestoreAll();
        if (Mathf.Abs(bendDeg) > 0.01f)
        {
            mus.SetTarget("Left Knee", bendDeg);
            mus.SetTarget("Right Knee", bendDeg);
        }
        Physics.SyncTransforms();

        for (int i = 0; i < 45; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        return new M
        {
            angL = lk != null ? Quaternion.Angle(lk.localRotation, lk0) : 0f,
            angR = rk != null ? Quaternion.Angle(rk.localRotation, rk0) : 0f,
            footLY = lf != null ? lf.position.y : 0f,
            footRY = rf != null ? rf.position.y : 0f,
            pelvisY = rig.pelvis != null ? rig.pelvis.position.y : 0f,
        };
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}