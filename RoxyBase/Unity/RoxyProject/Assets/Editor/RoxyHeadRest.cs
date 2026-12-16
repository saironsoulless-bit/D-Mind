using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// НАКЛОН ГОЛОВЫ В ПОЗЕ ПОКОЯ — эталон для сравнения.
///
/// ЗАМЕР (spine_audit): при стойке голова отклонена от вертикали на 11-21°.
/// Заказчик видит это как «голова висит».
///
/// НО: если в ПОЗЕ ПОКОЯ (ResetPose, до всякой физики) голова уже наклонена
/// на 15°, то 11-21° при стойке — это НОРМА, а не «висит». Надо сравнить
/// с эталоном, а не с абсолютным нулём.
///
/// Меряем три состояния:
///   1. поза покоя (ResetPose) — как скелет собран изначально;
///   2. стойка с сетью — что получается;
///   3. идеал — вектор шея→голова строго вверх.
/// </summary>
public static class RoxyHeadRest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/head_rest.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    [MenuItem("Roxy/Наклон головы в покое")]
    public static void Run()
    {
        R.Clear();
        Line($"# НАКЛОН ГОЛОВЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        // 1. ПОЗА ПОКОЯ
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        Physics.SyncTransforms();

        var hd = Find(root, "Head");
        var nk = Find(root, "Neck");
        var ch = Find(root, "Chest");
        var pv = rig.pelvis;

        Vector3 hv0 = hd.position - nk.position;
        Vector3 bv0 = ch.position - pv.position;
        Vector3 chv0 = hd.position - pv.position;

        float headRest = Vector3.Angle(hv0, Vector3.up);
        float bodyRest = Vector3.Angle(bv0, Vector3.up);
        float chestHeadRest = Vector3.Angle(chv0, Vector3.up);

        Line("=== 1. ПОЗА ПОКОЯ (как скелет собран) ===");
        Line($"  голова от вертикали (шея->голова): {headRest:F1}°");
        Line($"  корпус от вертикали (таз->грудь):  {bodyRest:F1}°");
        Line($"  голова от вертикали (таз->голова): {chestHeadRest:F1}°");
        Line("");
        Line("  ЗНАЧЕНИЕ: если это 10-20°, то и при стойке 11-21° — НОРМА.");
        Line("  Скелет изначально собран с наклоном головы вперёд.");
        Line("");

        // 2. СТОЙКА С СЕТЬЮ
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int w = 0; w < 5; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = MotorJoints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit(); cord.LoadBrain();
        body.ResetState();
        cord.active = true;

        float sumHead = 0f, sumBody = 0f;
        int n = 0;
        for (int i = 0; i < 900; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
            if (i < 60) continue;
            sumHead += Vector3.Angle(hd.position - nk.position, Vector3.up);
            sumBody += Vector3.Angle(ch.position - pv.position, Vector3.up);
            n++;
        }

        Line("=== 2. СТОЙКА С СЕТЬЮ (среднее за 14 с) ===");
        Line($"  голова от вертикали: {sumHead / n:F1}°");
        Line($"  корпус от вертикали: {sumBody / n:F1}°");
        Line("");
        Line("=== 3. СРАВНЕНИЕ ===");
        float dHead = sumHead / n - headRest;
        Line($"  разница с позой покоя: {dHead:+0.0;-0.0;0.0}°");
        if (Mathf.Abs(dHead) < 5f)
            Line("  ГОЛОВА ДЕРЖИТСЯ ТАК ЖЕ, КАК В ПОКОЕ — это норма скелета, не слабость шеи");
        else if (dHead > 0)
            Line("  ГОЛОВА КЛЮЁТ НИЖЕ ПОКОЯ — шея действительно не держит");
        else
            Line("  ГОЛОВА ВЫШЕ ПОКОЯ — шея работает");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}