using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СГОРБЛЕННОСТЬ: насколько голова вынесена вперёд относительно таза.
///
/// Заказчик: «она всегда наклонена вперёд, мерь по положению головы —
/// она сгорбленная».
///
/// Мой прежний показатель наклона (up таза) этого НЕ видит: таз может
/// стоять вертикально, а спина и шея вынести голову вперёд — это и есть
/// сгорбленность. Человек стоит с головой НАД тазом.
///
/// Меряем: горизонтальное смещение головы от таза, вперёд и вбок.
/// Норма для прямой осанки: 0 ± 3 см. Сгорбленность: голова впереди.
/// </summary>
public static class RoxyHunchProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hunch.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Проверка сгорбленности")]
    public static void Run()
    {
        R.Clear();
        Line($"# СГОРБЛЕННОСТЬ: ГОЛОВА ОТНОСИТЕЛЬНО ТАЗА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>();
        if (cord == null) cord = root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = MotorJoints;
        cord.brainPath = BrainPath;
        cord.EnsureInit();
        cord.LoadBrain();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var head = Find(root, "Head");
        var chest = Find(root, "Chest");
        var spine = Find(root, "Spine");

        // ---- до симуляции: как выставлена поза ----
        rig.SetFrozen(true);
        mus.PrepareForStance();
        Physics.SyncTransforms();
        Line("=== ПОЗА ПОКОЯ (до симуляции) ===");
        Report(Line, rig, head, chest, spine);

        // ---- после 20 с стойки ----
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
        body.ResetState();
        cord.active = true;

        float maxFwd = -999f, sumFwd = 0f; int n = 0;
        for (int i = 0; i < 1200; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            if (i > 60 && head != null && rig.pelvis != null)
            {
                float fwd = Vector3.Dot(head.position - rig.pelvis.position, Vector3.forward);
                maxFwd = Mathf.Max(maxFwd, fwd);
                sumFwd += fwd; n++;
            }
        }

        Line("");
        Line("=== ПОСЛЕ 20 С СТОЙКИ ===");
        Report(Line, rig, head, chest, spine);

        float avgFwd = n > 0 ? sumFwd / n : 0f;
        Line("");
        Line("=== ИТОГ ===");
        Line($"  голова впереди таза: среднее {avgFwd * 100:F1} см, максимум {maxFwd * 100:F1} см");
        Line($"  {(avgFwd > 0.03f ? "СГОРБЛЕННАЯ — голова вынесена вперёд" : "осанка прямая")}");
        Line($"  норма: |смещение| < 3 см");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Report(Action<string> Line, RagdollRig rig, Transform head, Transform chest, Transform spine)
    {
        if (rig.pelvis == null) { Line("  таз не найден"); return; }
        Vector3 hip = rig.pelvis.position;

        void One(string name, Transform t)
        {
            if (t == null) return;
            Vector3 d = t.position - hip;
            float fwd = Vector3.Dot(d, Vector3.forward) * 100f;
            float side = Vector3.Dot(d, Vector3.right) * 100f;
            float up = d.y * 100f;
            Line($"  {name,-8}: вперёд {fwd,6:F1} см, вбок {side,6:F1} см, вверх {up,6:F1} см");
        }

        One("Spine", spine);
        One("Chest", chest);
        One("Head", head);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}