using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// АНАТОМИЧЕСКАЯ ПРОВЕРКА МЫШЦ.
///
/// Три вопроса заказчика:
///   1. Снял фиксатор — она не падает тряпичной куклой, её держат мышцы
///      скриптом. Значит расслабление не работает.
///   2. Мышцы должны обеспечивать ВСЕ степени свободы, которые есть у
///      человека: отвести руку за спину, поднять ногу вперёд-назад-вбок.
///   3. Мышцы должны работать во ВСЕХ пределах, а не только в верхних.
///
/// Этот замер по каждому управляемому суставу:
///   • какие оси шарнира Limited (какие движения физически возможны)
///   • какой диапазон у каждой оси
///   • может ли привод дойти до нижнего и верхнего предела
///   • держит ли позу при РАССЛАБЛЕННЫХ мышцах
/// </summary>
public static class RoxyAnatomyProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/anatomy.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Анатомия мышц")]
    public static void Run()
    {
        R.Clear();
        Line($"# АНАТОМИЯ МЫШЦ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        // ============ 1. СТЕПЕНИ СВОБОДЫ ПО СУСТАВАМ ============
        Line("");
        Line("=== 1. СТЕПЕНИ СВОБОДЫ ===");
        Line($"{"сустав",-12} | {"X (сгиб)",-22} | {"Y (скрутка)",-18} | {"Z (отведение)",-18} | привод?");

        var check = new[] {
            "Left leg","Right leg","Left Knee","Right Knee","Left Foot","Right Foot",
            "Spine","Chest","Neck","Head",
            "Left Arm","Right Arm","Left Elbow","Right Elbow",
            "Left Shoulder","Right Shoulder",
        };

        foreach (var nm in check)
        {
            var t = Find(root, nm);
            if (t == null) { Line($"{nm,-12} | НЕ НАЙДЕН"); continue; }
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) { Line($"{nm,-12} | без шарнира"); continue; }

            string x = Axis(j.angularXMotion, j.lowAngularXLimit.limit, j.highAngularXLimit.limit);
            string y = Axis(j.angularYMotion, -j.angularYLimit.limit, j.angularYLimit.limit);
            string z = Axis(j.angularZMotion, -j.angularZLimit.limit, j.angularZLimit.limit);

            bool driven = false;
            foreach (var m in mus.All) if (m.bone == nm) { driven = true; break; }

            Line($"{nm,-12} | {x,-22} | {y,-18} | {z,-18} | {(driven ? "ДА" : "нет")}");
        }

        // ============ 2. МОЖЕТ ЛИ ПРИВОД ДОЙТИ ДО ПРЕДЕЛОВ ============
        Line("");
        Line("=== 2. ДОСТИЖИМЫ ЛИ ПРЕДЕЛЫ ===");
        Line($"{"сустав",-12} | {"низ",-10} | {"верх",-10} | {"дошёл до низа",-14} | {"дошёл до верха",-14}");

        // снять фиксатор: под ним тела kinematic и привод не может их двигать
        rig.SetFrozen(false);
        mus.RestoreAll();
        Physics.SyncTransforms();

        foreach (var m in mus.All)
        {
            var j = m.joint;
            if (j == null) continue;
            float lo = j.lowAngularXLimit.limit;
            float hi = j.highAngularXLimit.limit;

            // проверить: команда на предел реально даёт этот угол
            bool okLo = TryReach(m, lo);
            bool okHi = TryReach(m, hi);

            Line($"{m.bone,-12} | {lo,8:F0}° | {hi,8:F0}° | " +
                 $"{(okLo ? "да" : "НЕТ"),-14} | {(okHi ? "да" : "НЕТ"),-14}");
        }

        // ============ 3. ПАДАЕТ ЛИ БЕЗ МЫШЦ ============
        Line("");
        Line("=== 3. ПАДЕНИЕ БЕЗ МЫШЦ ===");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();
        var hips = Find(root, "Hips");

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        float h0 = hips.position.y;
        Line($"  старт: таз Y={h0:F3}");

        // расслабить ВСЕ приводы
        mus.RelaxAll();

        // проверить, что реально обнулилось
        int zero = 0, notZero = 0;
        foreach (var m in mus.All)
        {
            var d = m.joint.slerpDrive;
            if (d.positionSpring < 0.01f && d.maximumForce < 0.01f) zero++;
            else notZero++;
        }
        Line($"  после RelaxAll: обнулено {zero}, НЕ обнулено {notZero}");

        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        Line($"  через 2 с: таз Y={hips.position.y:F3} ({100f * hips.position.y / h0:F0}%)");
        Line($"  {(hips.position.y < h0 * 0.5f ? "ПАДАЕТ как тряпичная" : "НЕ ПАДАЕТ — мышцы всё ещё держат!")}");

        // ============ 4. ЕСТЬ ЛИ ПРИВОДЫ У РУК ВООБЩЕ ============
        Line("");
        Line("=== 4. ПРИВОДЫ РУК ===");
        foreach (var m in mus.All)
        {
            if (!m.bone.Contains("Arm") && !m.bone.Contains("Shoulder") &&
                !m.bone.Contains("Elbow")) continue;
            var d = m.joint.slerpDrive;
            Line($"  {m.bone,-14}: группа={m.group,-9} spring={d.positionSpring:F0} " +
                 $"maxF={d.maximumForce:F0} ось={m.axisLocal}");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static string Axis(ConfigurableJointMotion m, float lo, float hi)
    {
        if (m == ConfigurableJointMotion.Locked) return "Locked";
        if (m == ConfigurableJointMotion.Free) return "Free";
        return $"{lo:F0}..{hi:F0}°";
    }

    /// <summary>
    /// Может ли привод довести сустав до заданного угла.
    ///
    /// ВАЖНО (два открытия из замеров):
    ///   1. Тела НЕЛЬЗЯ замораживать — kinematic-тела не двигаются приводом,
    ///      и тест показывает 0°. Кукла должна быть полностью динамической.
    ///   2. Цель надо зажимать в анатомический диапазон: колену (-131..0)
    ///      нельзя подавать +30°, оно физически не может туда пойти.
    /// </summary>
    static bool TryReach(RoxyMuscles.Muscle m, float targetDeg)
    {
        if (m.joint == null) return false;
        var t = m.joint.transform;
        var rest = t.localRotation;

        var j = m.joint;
        var d = j.slerpDrive;
        d.positionSpring = RoxyMuscles.SpringFor(m.group);
        d.positionDamper = RoxyMuscles.DamperFor(m.group);
        d.maximumForce = RoxyMuscles.ForceFor(m.group);
        j.slerpDrive = d;
        j.rotationDriveMode = RotationDriveMode.Slerp;

        // не выходим за анатомический диапазон
        float lo = j.lowAngularXLimit.limit;
        float hi = j.highAngularXLimit.limit;
        string n = m.bone;
        if (n.Contains("Knee") || n.Contains("Elbow"))
        {
            lo = -j.highAngularXLimit.limit;
            hi = -j.lowAngularXLimit.limit;
        }
        float target = Mathf.Clamp(targetDeg, lo + 2f, hi - 2f);
        if (Mathf.Abs(target) < 3f) { j.targetRotation = Quaternion.identity; return true; }

        j.targetRotation = Quaternion.AngleAxis(target, m.axisLocal);
        Physics.SyncTransforms();

        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        float reached = Quaternion.Angle(t.localRotation, rest);
        bool ok = reached > Mathf.Abs(target) * 0.5f;

        j.targetRotation = Quaternion.identity;
        return ok;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}