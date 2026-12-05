using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СКОЛЬКО СИЛЫ НУЖНО, ЧТОБЫ СТОЯТЬ.
///
/// Проблема: обучение застряло. Лучший в поколении 0.21-0.37, хотя одна
/// случайная особь дала рекорд 0.914. Значит сигнал шумный.
///
/// Ключевая гипотеза: сила мышц при активации 0.5 НЕ достаточна, чтобы
/// держать стойку. Тогда сеть должна попасть в узкий коридор высоких
/// активаций, и случайный поиск почти всегда промахивается.
///
/// Замер: перебираем активацию 0..1 с шагом 0.1, держим цель = поза покоя,
/// и смотрим, какая высота таза получается через 10 секунд.
/// </summary>
public static class RoxyActivationProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/activation.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Сколько силы нужно чтобы стоять")]
    public static void Run()
    {
        R.Clear();
        Line($"# СИЛА МЫШЦ ДЛЯ СТОЙКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("актив | высота таза | ЦМ ошибка | наклон | стопы | вердикт");
        Line("------|-------------|-----------|--------|-------|--------");

        foreach (float act in new[] { 0f, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f,
                                      0.6f, 0.7f, 0.8f, 0.9f, 1.0f })
        {
            var (h, com, tilt, feet) = RunOne(act);
            string verdict = h > 85f ? "СТОИТ" : (h > 50f ? "просела" : "упала");
            Line($"{act,5:F1} | {h,10:F0}% | {com,8:F1} см | {tilt,5:F1}° | {feet,4:F1} см | {verdict}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static (float heightPct, float comErr, float tilt, float footLift) RunOne(float activation)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // поставить в стойку
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        body.ResetState();

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        float fl0 = lf != null ? lf.position.y : 0f;
        float fr0 = rf != null ? rf.position.y : 0f;

        float comSum = 0f, tiltSum = 0f, footMax = 0f;
        float minH = h0;

        for (int i = 0; i < 600; i++)
        {
            // ВСЕ мышцы: цель = поза покоя, сила = activation
            foreach (var m in mus.All) ApplyHold(m, activation);

            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            comSum += body.comError;
            tiltSum += Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg);
            minH = Mathf.Min(minH, hips.position.y);

            if (lf != null) footMax = Mathf.Max(footMax, Mathf.Abs(lf.position.y - fl0));
            if (rf != null) footMax = Mathf.Max(footMax, Mathf.Abs(rf.position.y - fr0));
        }

        return (100f * minH / h0, comSum / 600f * 100f, tiltSum / 600f, footMax * 100f);
    }

    /// <summary>Держать позу покоя с заданной силой.</summary>
    static void ApplyHold(RoxyMuscles.Muscle m, float activation)
    {
        var j = m.joint;
        if (j == null) return;
        j.rotationDriveMode = RotationDriveMode.Slerp;

        var d = j.slerpDrive;
        d.positionSpring = RoxyMuscles.SpringFor(m.group) * activation;
        d.positionDamper = RoxyMuscles.DamperFor(m.group) * Mathf.Max(0.15f, activation);
        d.maximumForce = RoxyMuscles.ForceFor(m.group) * activation;
        j.slerpDrive = d;

        j.targetRotation = Quaternion.identity;   // поза покоя
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}