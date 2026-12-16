using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА ПО ЗАМЕЧАНИЯМ ЗАКАЗЧИКА.
///
/// 1. «Верхняя часть тела расслаблена и болтается, она ловит весь ЦМ тазом».
///    → меряем МАССУ каждой части и пределы Spine/Chest/Neck/Head.
///
/// 2. «Она не переставляет ноги, не выносит ни вперёд ни назад, всегда
///    держит их на одной линии под тазом — проверь, может что-то душит
///    их перемещение и вынос».
///    → меряем, СКОЛЬКО ГРАДУСОВ бедро может уйти вперёд и назад.
///      Человек: сгибание 120°, разгибание 20°. Если у неё ±25° —
///      она физически НЕ МОЖЕТ вынести ногу, и это не ошибка обучения.
///
/// 3. «Вижу изгиб только в 1 колене».
///    → меряем предел и достижимость для ЛЕВОГО и ПРАВОГО колена отдельно.
///
/// 4. «Слабая способность искать стабильность, падает при малейшем смещении».
///    → меряем, какая масса выше таза и сколько надо компенсировать.
/// </summary>
public static class RoxyBodyDiag
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/body_diag.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Диагностика тела")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА ТЕЛА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // прогрев процесса
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        // ================= 1. МАССА ЧАСТЕЙ =================
        Line("=== 1. МАССА ЧАСТЕЙ ТЕЛА ===");
        float totalMass = 0f, massAboveHips = 0f;
        Vector3 comAbove = Vector3.zero;
        float hipsY = rig.pelvis != null ? rig.pelvis.position.y : 0f;

        var rows = new List<(string name, float mass, float y)>();
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            totalMass += rb.mass;
            rows.Add((rb.name, rb.mass, rb.position.y));
            if (rb.position.y > hipsY + 0.05f)
            {
                massAboveHips += rb.mass;
                comAbove += rb.position * rb.mass;
            }
        }
        rows.Sort((a, b) => b.mass.CompareTo(a.mass));

        Line($"{"часть",-16} | {"масса, кг",10} | {"высота, м",10}");
        Line("-----------------|------------|-----------");
        foreach (var r in rows)
            if (r.mass > 0.5f)
                Line($"{r.name,-16} | {r.mass,10:F2} | {r.y,10:F3}");

        Line("");
        Line($"ВСЕГО масса: {totalMass:F1} кг");
        Line($"ВЫШЕ ТАЗА:   {massAboveHips:F1} кг ({100f * massAboveHips / Mathf.Max(0.01f, totalMass):F0}%)");
        if (massAboveHips > 0.01f)
        {
            comAbove /= massAboveHips;
            Line($"ЦМ верхней части: высота {comAbove.y:F3} м (таз {hipsY:F3}) — рычаг {comAbove.y - hipsY:F3} м");
        }

        // ================= 2. ПРЕДЕЛЫ СУСТАВОВ =================
        Line("");
        Line("=== 2. ПРЕДЕЛЫ СУСТАВОВ (что физически можно) ===");
        Line($"{"сустав",-16} | {"ось",-22} | {"X предел",-16} | {"Y",-8} | {"Z",-8} | группа");
        Line("-----------------|------------------------|------------------|----------|----------|--------");

        foreach (var nm in new[] { "Hips", "Spine", "Chest", "Neck", "Head",
                                   "Left leg", "Right leg", "Left Knee", "Right Knee",
                                   "Left Foot", "Right Foot",
                                   "Left Shoulder", "Right Shoulder", "Left Elbow", "Right Elbow" })
        {
            var t = Find(root, nm);
            if (t == null) { Line($"{nm,-16} | НЕ НАЙДЕН"); continue; }
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) { Line($"{nm,-16} | нет шарнира"); continue; }

            string grp = "-";
            foreach (var m in mus.All) if (m.bone == nm) { grp = m.group; break; }

            Line($"{nm,-16} | ({j.axis.x,5:F2},{j.axis.y,5:F2},{j.axis.z,5:F2}) | " +
                 $"{j.lowAngularXLimit.limit,6:F0}..{j.highAngularXLimit.limit,-6:F0} | " +
                 $"+{j.angularYLimit.limit,-7:F0} | +{j.angularZLimit.limit,-7:F0} | {grp}");
        }

        // ================= 3. ЧТО РЕАЛЬНО ДОСТИЖИМО =================
        Line("");
        Line("=== 3. СКОЛЬКО РЕАЛЬНО ДОСТИГАЕТСЯ (подаём полный предел) ===");
        Line($"{"сустав",-16} | {"вперёд",10} | {"назад",10} | итог");
        Line("-----------------|------------|------------|--------");

        foreach (var nm in new[] { "Left leg", "Right leg", "Left Knee", "Right Knee",
                                   "Left Foot", "Right Foot", "Spine", "Chest", "Neck", "Head" })
        {
            var t = Find(root, nm);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;

            float lo = j.lowAngularXLimit.limit;
            float hi = j.highAngularXLimit.limit;

            float fwd = MeasureReach(root, rig, mus, nm, hi);
            float back = MeasureReach(root, rig, mus, nm, lo);

            string verdict = (Mathf.Abs(fwd) + Mathf.Abs(back)) < 10f
                ? "НЕ ДВИГАЕТСЯ" : ((Mathf.Abs(fwd) > 30f || Mathf.Abs(back) > 30f) ? "есть размах" : "малый размах");
            Line($"{nm,-16} | {fwd,10:F1}° | {back,10:F1}° | {verdict}");
        }

        // ================= 4. ВЕРДИКТ =================
        Line("");
        Line("=== ВЕРДИКТ ПО ЗАМЕЧАНИЯМ ===");

        var lh = Find(root, "Left leg"); var rh = Find(root, "Right leg");
        if (lh != null && rh != null)
        {
            var jl = lh.GetComponent<ConfigurableJoint>();
            var jr = rh.GetComponent<ConfigurableJoint>();
            if (jl != null && jr != null)
            {
                float spanL = jl.highAngularXLimit.limit - jl.lowAngularXLimit.limit;
                float spanR = jr.highAngularXLimit.limit - jr.lowAngularXLimit.limit;
                Line($"бедро: полный размах Л {spanL:F0}°, П {spanR:F0}° " +
                     $"(у человека ~140°: сгибание 120 + разгибание 20)");
                if (spanL < 60f)
                {
                    Line("");
                    Line("!!! ПРИЧИНА НАЙДЕНА: бедро НЕ МОЖЕТ вынести ногу вперёд.");
                    Line("    Заказчик прав: «не выносит ни вперёд ни назад, держит");
                    Line("    под тазом». Это НЕ ошибка обучения — это ПРЕДЕЛ ШАРНИРА.");
                }
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    /// <summary>Подать целевой угол и замерить, насколько кость реально повернулась.</summary>
    static float MeasureReach(GameObject root, RagdollRig rig, RoxyMuscles mus,
                              string bone, float targetDeg)
    {
        var t = Find(root, bone);
        if (t == null) return 0f;
        var j = t.GetComponent<ConfigurableJoint>();
        if (j == null) return 0f;

        // сброс позы
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();

        Quaternion rest = t.localRotation;
        mus.SetTarget(bone, targetDeg);
        Physics.SyncTransforms();

        for (int i = 0; i < 90; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        Quaternion delta = t.localRotation * Quaternion.Inverse(rest);
        Vector3 ax = j.axis.normalized;
        float a = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), ax), delta.w);
        return a * Mathf.Rad2Deg;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}