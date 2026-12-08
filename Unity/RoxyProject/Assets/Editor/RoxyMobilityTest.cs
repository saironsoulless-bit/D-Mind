using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// МОБИЛЬНОСТЬ МУСКУЛАТУРЫ: СРАВНЕНИЕ «РЕАЛЬНАЯ» vs «ИДЕАЛЬНАЯ» МЫШЦА.
///
/// Заказчик: «ставим рядом 2 рокси: 1 наша, 2 с теста. С теста проигрывает
/// тест, а наша повторяет мышцами. Меряем по мировым координатам: может,
/// где-то она не может поднять ногу, может каких-то мышц вообще нет».
///
/// ПОЧЕМУ НЕЛЬЗЯ ПОСТАВИТЬ ПОЗУ РУКАМИ (проверено):
/// каждая кость — ОТДЕЛЬНЫЙ Rigidbody. Если повернуть localRotation
/// родителя, ребёнок-ригидбоди остаётся на месте — стопа не двигается
/// (замер: 60° бедра давали смещение стопы 1.3 см вместо ~20).
/// Поэтому «кинематический эталон» на этом скелете невозможен.
///
/// ЧТО ДЕЛАЕМ ВМЕСТО ЭТОГО — честнее и ровно по заданию:
///   РЕАЛЬНАЯ мышца  = штатные spring/damper/maxForce из RoxyMuscles
///   ИДЕАЛЬНАЯ мышца = тот же SetTarget, но сила ×1000 (заведомо хватает)
/// Обе команды идут ЧЕРЕЗ МЫШЦЫ, обе проходят одинаковую физику.
/// Разница между ними — ровно то, чего мышце НЕ ХВАТАЕТ.
///
/// Если ИДЕАЛЬНАЯ доводит конечность, а РЕАЛЬНАЯ нет — мышца СЛАБА.
/// Если не доводит даже ИДЕАЛЬНАЯ — сломан ШАРНИР или ОСЬ.
/// </summary>
public static class RoxyMobilityTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/mobility.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly (string joint, string effector)[] Pairs = {
        ("Left leg",     "Left Foot"),
        ("Right leg",    "Right Foot"),
        ("Left Knee",    "Left Foot"),
        ("Right Knee",   "Right Foot"),
        ("Left Foot",    "Left Toe"),
        ("Right Foot",   "Right Toe"),
        ("Left Toe",     "Left Toe"),
        ("Right Toe",    "Right Toe"),
        ("Spine",        "Chest"),
        ("Chest",        "Head"),
        ("Neck",         "Head"),
        ("Head",         "Head"),
        ("Left Shoulder","Left Hand"),
        ("Right Shoulder","Right Hand"),
        ("Left Arm",     "Left Hand"),
        ("Right Arm",    "Right Hand"),
        ("Left Elbow",   "Left Hand"),
        ("Right Elbow",  "Right Hand"),
    };

    const float IDEAL_MULT = 1000f;

    /// <summary>
    /// Цели В ПРЕДЕЛАХ СУСТАВА. Замер: бедро имеет предел -25..25, а я
    /// просил ±60 — сустав физически не мог, и это выглядело как
    /// «шарнир не тянет». Теперь берём доли от разрешённого диапазона.
    /// </summary>
    static float[] TargetsFor(ConfigurableJoint j)
    {
        float lo = j.lowAngularXLimit.limit, hi = j.highAngularXLimit.limit;
        var list = new System.Collections.Generic.List<float>();
        foreach (float frac in new[] { 0.4f, 0.8f })
        {
            float a = lo * frac, b = hi * frac;
            if (Mathf.Abs(a) > 2f) list.Add(a);
            if (Mathf.Abs(b) > 2f) list.Add(b);
        }
        return list.ToArray();
    }

    [MenuItem("Roxy/Мобильность: что может мускулатура")]
    public static void Run()
    {
        R.Clear();
        Line($"# МОБИЛЬНОСТЬ МУСКУЛАТУРЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("РЕАЛЬНАЯ мышца  = штатные spring/damper/maxForce");
        Line($"ИДЕАЛЬНАЯ мышца = те же цели, сила x{IDEAL_MULT:F0}");
        Line("Обе идут через мышцы и одинаковую физику. Меряем МИРОВЫЕ координаты.");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("НЕТ ROXY_MASTER"); Finish(); return; }
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        if (body != null) body.externalStep = true;
        rig.EnsureInit(); mus.EnsureInit(); if (body != null) body.EnsureInit();

        // РАЗМОРОЗИТЬ ОБЯЗАТЕЛЬНО.
        // ЗАМЕР (mobility_diag): в сцене фиксатор был ВКЛЮЧЁН, кость висела
        // kinematic=True, и ВСЕ суставы давали 0.0° при любой силе.
        // Это не слабые мышцы — это замороженное тело.
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        Line($"мышц: {mus.Count}, костей: {rig.bones.Length}, тел: {rig.bodies.Length}");
        Line("");

        // ПОДВЕСИТЬ ТЕЛО: иначе оно падает и все суставы дёргаются вместе.
        // ЗАМЕР (первая версия): без подвеса ВСЕ суставы дали 0.0 см —
        // не потому что мышцы слабые, а потому что кукла лежала на полу,
        // и поворот сустава ничего не менял в мировых координатах.
        //
        // Подвешиваем: таз держим кинематическим, остальное свободно.
        // Так конечность висит и её движение видно.
        var pelvisRb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        if (pelvisRb != null)
        {
            pelvisRb.isKinematic = true;
            Line($"таз подвешен на высоте {rig.pelvis.position.y:F3} м");
        }
        Line("");

        var weakList = new List<string>();
        var brokenList = new List<string>();

        foreach (var (jointName, effName) in Pairs)
        {
            var jt = Find(rig, jointName);
            var et = Find(rig, effName);
            if (jt == null || et == null) continue;
            var j = jt.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            mus.RestoreAll();   // чтобы привод был включён ДО чтения настроек

            Vector3 wP = jt.TransformDirection(j.axis.normalized);
            Line($"=== {jointName} -> {effName} ===");
            Line($"  primary мир: ({wP.x,6:F2},{wP.y,6:F2},{wP.z,6:F2})  " +
                 $"предел {j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}");
            Line($"  spring={j.slerpDrive.positionSpring:F0} damper={j.slerpDrive.positionDamper:F0} " +
                 $"maxForce={j.slerpDrive.maximumForce:F0}");
            Line("");
            Line($"  {"цель",5} | {"РЕАЛ",6} | {"ИДЕАЛ",6} | {"смещ.реал",10} | {"смещ.идеал",10} | {"потеря",7} | вердикт");
            Line("--------|--------|--------|------------|-------------|---------|---------");

            float worstLoss = 0f;
            bool anyBroken = false;

            foreach (float target in TargetsFor(j))
            {
                // --- РЕАЛЬНАЯ мышца ---
                RestoreNeutral(rig, mus);
                Vector3 e0 = et.position;
                mus.SetTarget(jointName, target);
                mus.RestoreAll();
                Physics.SyncTransforms();
                float aReal = SimulateAndAngle(rig, jt, j, body, e0, et, out Vector3 eReal);

                // --- ИДЕАЛЬНАЯ мышца ---
                RestoreNeutral(rig, mus);
                Vector3 e1 = et.position;
                mus.SetTarget(jointName, target);
                mus.RestoreAll();
                BoostJoint(j, IDEAL_MULT);
                Physics.SyncTransforms();
                float aIdeal = SimulateAndAngle(rig, jt, j, body, e1, et, out Vector3 eIdeal);

                float dReal = Vector3.Distance(e0, eReal) * 100f;
                float dIdeal = Vector3.Distance(e1, eIdeal) * 100f;
                float loss = dIdeal > 0.1f ? 100f * (1f - dReal / dIdeal) : 0f;

                string verdict;
                if (Mathf.Abs(aIdeal) < Mathf.Abs(target) * 0.5f)
                {
                    verdict = "ШАРНИР НЕ ТЯНЕТ";
                    anyBroken = true;
                    brokenList.Add($"{jointName} @ {target:F0}° (идеал {aIdeal:F1}°)");
                }
                else if (loss > 30f) { verdict = "МЫШЦА СЛАБА"; weakList.Add($"{jointName} @ {target:F0}° (потеря {loss:F0}%)"); }
                else if (loss > 12f) verdict = "чуть слабее";
                else verdict = "хватает";

                if (loss > worstLoss) worstLoss = loss;

                Line($"  {target,5:F0} | {aReal,6:F1} | {aIdeal,6:F1} | " +
                     $"{dReal,8:F1} см | {dIdeal,9:F1} см | {loss,6:F0}% | {verdict}");
            }

            Line($"  ИТОГ: худшая потеря силы {worstLoss:F0}%" +
                 (anyBroken ? "  |  ЕСТЬ НЕРАБОТАЮЩИЙ ШАРНИР" : ""));
            Line("");
        }

        if (weakList.Count > 0)
        {
            Line("=== МЫШЦА НЕ ДОВОДИТ (не хватает силы) ===");
            foreach (var x in weakList) Line("  " + x);
            Line("");
        }
        if (brokenList.Count > 0)
        {
            Line("=== ШАРНИР НЕ ТЯНЕТ ДАЖЕ С ИДЕАЛЬНОЙ СИЛОЙ ===");
            foreach (var x in brokenList) Line("  " + x);
            Line("");
        }
        if (weakList.Count == 0 && brokenList.Count == 0)
            Line("Все суставы доводят цель: мышц хватает.");

        Finish();
    }

    /// <summary>Умножить силу привода сустава (для «идеальной» мышцы).</summary>
    static void BoostJoint(ConfigurableJoint j, float mult)
    {
        var d = j.slerpDrive;
        d.positionSpring *= mult;
        d.positionDamper *= mult;
        d.maximumForce *= mult;
        j.slerpDrive = d;
        j.rotationDriveMode = RotationDriveMode.Slerp;
    }

    /// <summary>Крутить физику 1.5 с и вернуть достигнутый угол сустава.</summary>
    static float SimulateAndAngle(RagdollRig rig, Transform jt, ConfigurableJoint j,
                                  RoxyBalance body, Vector3 effStart, Transform effector,
                                  out Vector3 effEnd)
    {
        Quaternion rest = jt.localRotation;
        for (int i = 0; i < 90; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (body != null) body.Step(1f / 60f);
        }
        effEnd = effector != null ? effector.position : effStart;
        // пересчитываем конечность по имени не здесь — вернём угол
        Quaternion d = jt.localRotation * Quaternion.Inverse(rest);
        Vector3 ax = j.axis.normalized;
        float a = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(d.x, d.y, d.z), ax), d.w) * Mathf.Rad2Deg;
        if (a > 180f) a -= 360f;
        if (a < -180f) a += 360f;
        return a;
    }

    static void RestoreNeutral(RagdollRig rig, RoxyMuscles mus)
    {
        mus.RelaxAll();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int i = 0; i < 10; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
    }

    static Transform Find(RagdollRig rig, string name)
    {
        foreach (var b in rig.bones) if (b != null && b.name == name) return b;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}