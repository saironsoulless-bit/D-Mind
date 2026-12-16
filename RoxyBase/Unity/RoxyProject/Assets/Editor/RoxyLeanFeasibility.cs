using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// МОЖЕТ ЛИ СЕТЬ ФИЗИЧЕСКИ УБРАТЬ КРЕН.
///
/// ЗАМЕР (posture): крен таз→грудь 17.0°, сдвиг головы 14.7 см.
/// Новая награда fUprightSide = exp(-(tiltSide/2)^2) при 17° даёт
/// exp(-72) = 0.000 — ГРАДИЕНТА НЕТ, сети некуда расти.
///
/// Проверяем три вещи:
///   1) есть ли крен БЕЗ сети (чистый рэгдолл на стартовой позе)?
///      Если да — причина в скелете/массах, а не в сети.
///   2) можно ли выпрямить ВРУЧНУЮ (задать целевые углы суставов)?
///      Если да — сеть МОЖЕТ это выучить, нужна лишь награда с градиентом.
///   3) какая группа мышц отвечает за боковой наклон.
/// </summary>
public static class RoxyLeanFeasibility
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/lean_feasibility.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    static RagdollRig rig;
    static RoxyMuscles mus;

    [MenuItem("Roxy/Может ли убрать крен")]
    public static void Run()
    {
        R.Clear();
        Line($"# ФИЗИЧЕСКАЯ ВОЗМОЖНОСТЬ УБРАТЬ КРЕН  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        body.externalStep = true;
        Physics.SyncTransforms();

        var pelvis = rig.pelvis;
        var chest = Find("Chest");
        var head = Find("Head");

        // ============ 1. БЕЗ СЕТИ ============
        Line("================ 1. КРЕН БЕЗ СЕТИ (чистый рэгдолл) ================");
        Line("");
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int w = 0; w < 5; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic)
            { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();

        float lean0 = Lean(pelvis, chest);
        Line($"  стартовая поза (все мышцы расслаблены): крен {lean0:F1}°");
        Line($"  голова X: {head.position.x:F4}  таз X: {pelvis.position.x:F4}");
        Line("");

        // ============ 2. ВРУЧНУЮ ВЫПРЯМИТЬ ============
        Line("================ 2. МОЖНО ЛИ ВЫПРЯМИТЬ ВРУЧНУЮ ================");
        Line("");

        // держим все мышцы в позе покоя (сила включена, цель = покой)
        mus.RestoreAll();
        Physics.SyncTransforms();
        for (int s = 0; s < 180; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        float leanHold = Lean(pelvis, chest);
        Line($"  все мышцы держат позу покоя (180 шагов): крен {leanHold:F1}°");

        // пробуем наклонить в противоположную сторону: голеностоп + бёдра
        Line("");
        Line("  пробуем компенсировать: командуем суставы в сторону, противоположную крену");
        Line($"  {"сустав",-14} | {"угол",6} | {"крен",7} | {"сдвиг головы",13}");
        Line("-----------------|--------|---------|---------------");

        foreach (var (name, ang) in new[] {
            ("Left Foot", 12f), ("Right Foot", -12f),
            ("Left leg", 10f), ("Right leg", -10f),
            ("Spine", -8f), ("Chest", -8f) })
        {
            ResetToHold();
            mus.SetTarget(name, ang);
            mus.RestoreAll();
            Physics.SyncTransforms();
            for (int s = 0; s < 180; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            float l = Lean(pelvis, chest);
            float hs = (head.position.x - pelvis.position.x) * 100f;
            Line($"  {name,-14} | {ang,5:F0}° | {l,6:F1}° | {hs,11:F1} см");
        }

        // ============ 3. ВСЕ ВМЕСТЕ ============
        Line("");
        Line("================ 3. КОМБИНАЦИЯ (все компенсации сразу) ================");
        ResetToHold();
        mus.SetTarget("Left Foot", 12f);
        mus.SetTarget("Right Foot", -12f);
        mus.SetTarget("Left leg", 10f);
        mus.SetTarget("Right leg", -10f);
        mus.SetTarget("Spine", -8f);
        mus.SetTarget("Chest", -8f);
        mus.RestoreAll();
        Physics.SyncTransforms();
        for (int s = 0; s < 240; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        float leanAll = Lean(pelvis, chest);
        float headAll = (head.position.x - pelvis.position.x) * 100f;
        Line($"  крен: {leanAll:F1}°   сдвиг головы: {headAll:F1} см");
        Line($"  БЫЛО: {leanHold:F1}°  СТАЛО: {leanAll:F1}°  изменение {leanAll - leanHold:+0.0;-0.0}°");
        Line("");

        // ============ ВЫВОД ============
        Line("================ ВЫВОД ================");
        Line("");
        Line($"  крен без сети:      {lean0:F1}°");
        Line($"  крен с удержанием:  {leanHold:F1}°");
        Line($"  крен с компенсацией:{leanAll:F1}°");
        Line("");
        if (Mathf.Abs(leanAll) < Mathf.Abs(leanHold) - 5f)
            Line("  ВЫПРЯМИТЬ ФИЗИЧЕСКИ МОЖНО — сеть способна выучить, нужна награда с градиентом.");
        else
            Line("  ВЫПРЯМИТЬ НЕ ПОЛУЧИЛОСЬ — причина в скелете/массах, не в награде.");
        Line("");
        Line($"  ТЕКУЩАЯ НАГРАДА: exp(-(tiltSide/2)^2) при 17° = {Mathf.Exp(-Mathf.Pow(17f / 2f, 2f)):F6}");
        Line("  ЭТО НОЛЬ -> градиента нет -> сеть не может улучшаться.");

        Finish();
    }

    static void ResetToHold()
    {
        mus.RelaxAll();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int s = 0; s < 60; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        mus.RestoreAll();
        Physics.SyncTransforms();
    }

    static float Lean(Transform pelvis, Transform chest)
    {
        if (pelvis == null || chest == null) return 0f;
        Vector3 v = chest.position - pelvis.position;
        return Mathf.Atan2(v.x, Mathf.Abs(v.y) + 1e-6f) * Mathf.Rad2Deg;
    }

    static Transform Find(string name)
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