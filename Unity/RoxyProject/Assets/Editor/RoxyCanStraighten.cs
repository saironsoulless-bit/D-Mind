using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПУНКТ 2 ДИАГНОСТИКИ: МОЖЕТ ЛИ СЕТЬ ВЫПРЯМИТЬСЯ.
///
/// ЗАМЕР: крен застрял на 13.5° при награде max(0,1-side/30)=0.55.
/// Награда ЕСТЬ, градиент ЕСТЬ, но сеть не улучшает.
///
/// Значит либо «не может» (физика), либо «не хочет» (другой компонент
/// награды компенсирует крен).
///
/// Здесь: принудительно выставляем таз/грудь вертикально ВРУЧНУЮ
/// (телепорт костей, не через сеть), даём 1 с, смотрим:
///   • крен уходит? -> она МОЖЕТ выпрямиться, но награда не велит
///   • крен возвращается? -> физика тянет обратно, она НЕ МОЖЕТ
///
/// Плюс раскладываем награду по компонентам при крене 0° и 13.5°.
/// </summary>
public static class RoxyCanStraighten
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/can_straighten.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    static RagdollRig rig;
    static RoxyMuscles mus;
    static RoxyBalance body;
    static RoxySpinalCord cord;

    [MenuItem("Roxy/Может ли выпрямиться")]
    public static void Run()
    {
        R.Clear();
        Line($"# МОЖЕТ ЛИ ВЫПРЯМИТЬСЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        body.externalStep = true;
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = Joints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit(); cord.LoadBrain();

        var pelvis = rig.pelvis;
        var chest = Find("Chest");
        var head = Find("Head");

        // ============ СТАРТ ============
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
        cord.active = true;

        // 10 секунд, чтобы сеть вышла на свой режим
        for (int i = 0; i < 600; i++) { cord.Think(1f / 60f); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); body.Step(1f / 60f); }

        float leanNet = Lean(pelvis, chest);
        Line($"================ 1. КРЕН С СЕТЬЮ (10 с) ================");
        Line($"  крен таз→грудь: {leanNet:F1}°");
        Line($"  голова X: {head.position.x:F4}  таз X: {pelvis.position.x:F4}  сдвиг {(head.position.x - pelvis.position.x) * 100:F1} см");
        Line("");

        // ============ ПРИНУДИТЕЛЬНО ВЫПРЯМИТЬ ============
        Line("================ 2. ПРИНУДИТЕЛЬНОЕ ВЫПРЯМЛЕНИЕ (телепорт) ================");
        Line("");

        // Телепортируем кости так, чтобы вектор таз→грудь стал вертикальным.
        // Двигаем ГРУДЬ и её потомков вбок, чтобы убрать наклон.
        Vector3 pPos = pelvis.position;
        Vector3 cPos = chest.position;
        float dx = cPos.x - pPos.x;
        Line($"  до: грудь X={cPos.x:F4} (сдвиг {dx * 100:F1} см)");
        Line("  телепорт: сдвигаем грудь и всё выше на -dx");
        Line("");

        // Собираем цепочку от груди вверх (Chest, Neck, Head, руки)
        var toMove = new List<Transform>();
        CollectUp(chest, toMove);
        foreach (var t in toMove)
        {
            var rb = t.GetComponent<Rigidbody>();
            if (rb != null) { rb.position -= new Vector3(dx, 0f, 0f); rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            else t.position -= new Vector3(dx, 0f, 0f);
        }
        Physics.SyncTransforms();

        float leanAfterTeleport = Lean(pelvis, chest);
        Line($"  сразу после телепорта: крен {leanAfterTeleport:F1}°  (сдвиг {(chest.position.x - pelvis.position.x) * 100:F1} см)");
        Line("");

        // ============ ДАЁМ 1 С СЕТИ ============
        Line("================ 3. ЧЕРЕЗ 1 СЕКУНДУ С СЕТЬЮ ================");
        Line("");
        Line($"{"t,с",4} | {"крен",7} | {"сдвиг головы",13}");
        Line("-----|---------|---------------");
        for (int i = 0; i < 60; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
            if (i % 10 == 0 || i == 59)
                Line($"{(i + 1) / 60f,4:F2} | {Lean(pelvis, chest),6:F1}° | {(head.position.x - pelvis.position.x) * 100,11:F1} см");
        }

        float leanAfter1s = Lean(pelvis, chest);
        Line("");
        Line($"  крен через 1 с: {leanAfter1s:F1}°");
        Line($"  БЫЛО (сеть): {leanNet:F1}°  ПОСЛЕ телепорта: {leanAfterTeleport:F1}°  ЧЕРЕЗ 1 с: {leanAfter1s:F1}°");
        Line("");

        // ============ ВЫВОД ============
        Line("================ 4. ВЫВОД ================");
        Line("");
        if (Mathf.Abs(leanAfterTeleport) < 3f && Mathf.Abs(leanAfter1s) < 5f)
            Line("  МОЖЕТ ВЫПРЯМИТЬСЯ: после телепорта крен не вернулся.");
        else if (Mathf.Abs(leanAfterTeleport) < 3f && Mathf.Abs(leanAfter1s) > 5f)
            Line($"  НЕ МОЖЕТ: телепорт выпрямил, но за 1 с сеть снова накренила на {leanAfter1s:F1}°.");
        else
            Line($"  НЕ МОЖЕТ: даже телепорт не держится (крен {leanAfter1s:F1}°).");

        Line("");
        Line("  Награда при крене 13.5°: max(0, 1 - 13.5/30) = 0.55 (градиент есть)");

        Finish();
    }

    static void CollectUp(Transform t, List<Transform> list)
    {
        if (t == null) return;
        list.Add(t);
        for (int i = 0; i < t.childCount; i++)
        {
            var c = t.GetChild(i);
            if (c.GetComponent<Rigidbody>() != null) CollectUp(c, list);
        }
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