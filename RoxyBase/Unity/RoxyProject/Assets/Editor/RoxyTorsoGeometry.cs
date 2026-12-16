using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ГЕОМЕТРИЯ ТОРСА: ЧТО НА САМОМ ДЕЛЕ ПРОИСХОДИТ.
///
/// ЗАМЕР (can_straighten): телепорт груди на 2.7 см НЕ изменил «крен»
/// (−11.8° до и после). Это значит мой замер «крена» неверен ЛИБО
/// торс сложен, а не наклонён.
///
/// Из чисел: pelvis.x=0.0365, chest.x=0.0096, разница 2.7 см,
/// а угол 11.8° -> высота груди над тазом всего 2.7/tan(11.8) = 12.9 см.
/// Для нормальной стойки грудь должна быть на 30-40 см выше таза.
///
/// Значит торс СЛОЖЕН, а не наклонён. Проверяем все позиции.
/// </summary>
public static class RoxyTorsoGeometry
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/torso_geometry.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static RagdollRig rig;

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    [MenuItem("Roxy/Геометрия торса")]
    public static void Run()
    {
        R.Clear();
        Line($"# ГЕОМЕТРИЯ ТОРСА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        body.externalStep = true;
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = Joints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit(); cord.LoadBrain();

        // ---- ЭТАЛОН: поза покоя ДО сети ----
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        Line("================ 1. ПОЗА ПОКОЯ (до сети) ================");
        Line($"{"кость",-14} | {"X",8} | {"Y",8} | {"Z",8} | от таза (см)");
        Line("---------------|----------|----------|----------|-------------");
        var pel = rig.pelvis;
        foreach (var n in new[] { "Hips", "Spine", "Chest", "Neck", "Head" })
        {
            var t = Find(n);
            if (t == null) { Line($"  {n,-13} | НЕТ"); continue; }
            Vector3 d = t.position - pel.position;
            Line($"  {n,-13} | {t.position.x,8:F4} | {t.position.y,8:F4} | {t.position.z,8:F4} | " +
                 $"({d.x * 100,6:F1},{d.y * 100,6:F1},{d.z * 100,6:F1})");
        }
        Line("");

        // ---- ПОСЛЕ 10 с сети ----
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

        for (int i = 0; i < 600; i++) { cord.Think(1f / 60f); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); body.Step(1f / 60f); }

        Line("================ 2. ПОСЛЕ 10 с СЕТИ ================");
        Line($"{"кость",-14} | {"X",8} | {"Y",8} | {"Z",8} | от таза (см)");
        Line("---------------|----------|----------|----------|-------------");
        foreach (var n in new[] { "Hips", "Spine", "Chest", "Neck", "Head" })
        {
            var t = Find(n);
            if (t == null) continue;
            Vector3 d = t.position - pel.position;
            Line($"  {n,-13} | {t.position.x,8:F4} | {t.position.y,8:F4} | {t.position.z,8:F4} | " +
                 $"({d.x * 100,6:F1},{d.y * 100,6:F1},{d.z * 100,6:F1})");
        }
        Line("");

        // ---- ЧЕСТНЫЙ УГОЛ ПО КАЖДОМУ ЗВЕНУ ----
        Line("================ 3. УГОЛ КАЖДОГО ЗВЕНА ОТ ВЕРТИКАЛИ ================");
        Line($"{"звено",-22} | {"угол от Y",10} | {"вбок X",8} | {"вперёд Z",9} | знак");
        Line("-----------------------|------------|----------|-----------|------");

        void Seg(string label, Transform a, Transform b)
        {
            if (a == null || b == null) return;
            Vector3 v = b.position - a.position;
            float ang = Vector3.Angle(v, Vector3.up);
            float side = Mathf.Atan2(v.x, Mathf.Abs(v.y) + 1e-6f) * Mathf.Rad2Deg;
            Line($"  {label,-21} | {ang,9:F1}° | {v.x * 100,7:F1} | {v.z * 100,8:F1} | " +
                 $"{(Mathf.Abs(side) < 3f ? "ровно" : side > 0 ? "ВЛЕВО" : "вправо")}");
        }

        Seg("таз→спина", pel, Find("Spine"));
        Seg("спина→грудь", Find("Spine"), Find("Chest"));
        Seg("грудь→шея", Find("Chest"), Find("Neck"));
        Seg("шея→голова", Find("Neck"), Find("Head"));
        Seg("таз→голова", pel, Find("Head"));
        Line("");

        Line("================ 4. ВЫВОД ================");
        var chest = Find("Chest");
        var head = Find("Head");
        if (chest != null && head != null)
        {
            float chestAbove = (chest.position.y - pel.position.y) * 100f;
            float headAbove = (head.position.y - pel.position.y) * 100f;
            float headSide = (head.position.x - pel.position.x) * 100f;
            Line($"  грудь ВЫШЕ таза на: {chestAbove:F1} см");
            Line($"  голова ВЫШЕ таза на: {headAbove:F1} см");
            Line($"  голова ВБОК от таза: {headSide:F1} см");
            Line("");
            if (chestAbove < 15f)
                Line($"  ТОРС СЛОЖЕН: грудь всего {chestAbove:F1} см над тазом (норма 30-40).");
            else
                Line($"  торс не сложен ({chestAbove:F1} см)");
        }

        Finish();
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