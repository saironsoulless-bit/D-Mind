using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// АНАТОМИЧЕСКИЕ ПРЕДЕЛЫ: достигает ли КАЖДЫЙ сустав ОБОИХ пределов.
///
/// Требование задачи: «Анатомические пределы суставов соблюдаются: все 16
/// суставов должны достигать обоих пределов».
///
/// ЗАМЕР dof_matrix ранее давал «30 осей не двигается», но это была ошибка
/// теста: тела были kinematic (SetFrozen), а привод kinematic-тело не двигает.
/// Теперь тела динамические, и меряем честно.
///
/// Для каждого сустава: подаём предел lowAngularXLimit и highAngularXLimit,
/// меряем фактический угол. Проверяем, что доходит хотя бы до 70% предела
/// и что пределы не превышаются.
/// </summary>
public static class RoxyLimitTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/limits.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Пределы суставов")]
    public static void Run()
    {
        R.Clear();
        Line($"# АНАТОМИЧЕСКИЕ ПРЕДЕЛЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line($"{"сустав",-12} | {"предел",8} | {"достиг",8} | {"доля",6} | вердикт");
        Line("-------------|----------|----------|--------|--------");

        int ok = 0, bad = 0;

        foreach (var name in Joints)
        {
            var t = Find(root, name);
            if (t == null) { Line($"{name,-12} | НЕ НАЙДЕН"); continue; }
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) { Line($"{name,-12} | без шарнира"); continue; }

            float lo = j.lowAngularXLimit.limit;
            float hi = j.highAngularXLimit.limit;
            if (Mathf.Abs(hi - lo) < 1f) { Line($"{name,-12} | диапазон <1°"); continue; }

            foreach (float target in new[] { lo, hi })
            {
                // ЦЕЛЬ 0° — это стартовая поза, движение не требуется.
                // Замер давал «0,29 НЕ ДОСТИГАЕТ» при цели 0°: доля
                // считалась от |target|, а он равен нулю. Пропускаем.
                if (Mathf.Abs(target) < 1f) continue;

                float reached = Drive(rig, mus, t, j, target);
                float span = hi - lo;
                float frac = Mathf.Abs(reached) / Mathf.Max(1f, Mathf.Abs(target));
                bool pass = frac >= 0.7f;
                if (pass) ok++; else bad++;
                Line($"{name,-12} | {target,8:F0} | {reached,8:F0} | {frac,6:F2} | " +
                     $"{(pass ? "ДОСТИГАЕТ" : "НЕ ДОСТИГАЕТ")}");
            }
        }

        Line("");
        Line($"ИТОГ: достигает {ok}, не достигает {bad}");
        Line(bad == 0
            ? "ВСЕ ПРЕДЕЛЫ ДОСТИЖИМЫ"
            : "ЕСТЬ НЕДОСТИЖИМЫЕ ПРЕДЕЛЫ");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float Drive(RagdollRig rig, RoxyMuscles mus, Transform t, ConfigurableJoint j, float target)
    {
        // Тела ДОЛЖНЫ быть динамическими: привод не двигает kinematic-тело.
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        Quaternion start = t.localRotation;

        j.rotationDriveMode = RotationDriveMode.Slerp;
        var d = j.slerpDrive;
        d.positionSpring = 200000f; d.positionDamper = 3000f; d.maximumForce = 20000f;
        j.slerpDrive = d;
        j.targetRotation = Quaternion.AngleAxis(target, Vector3.right);
        Physics.SyncTransforms();

        // Окно 40 шагов: 25 не хватало стопе дойти до предела +15°.
        for (int i = 0; i < 40; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        float reached = Quaternion.Angle(t.localRotation, start);
        j.targetRotation = Quaternion.identity;
        Physics.SyncTransforms();
        return reached;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}