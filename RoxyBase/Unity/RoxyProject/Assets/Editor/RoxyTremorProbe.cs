using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ИСТОЧНИК ДРОЖАНИЯ.
///
/// Замер push_test: сумма угловых скоростей 84 рад/с, максимум у одного
/// тела 104 рад/с. Это 4-й критерий теста 1 («тело не дёргается») — не выполнен.
///
/// Находим конкретные тела и их группы.
/// </summary>
public static class RoxyTremorProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/tremor.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Источник дрожания")]
    public static void Run()
    {
        R.Clear();
        Line($"# ИСТОЧНИК ДРОЖАНИЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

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

        rig.SetFrozen(true);
        mus.PrepareForStance();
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

        // накопить максимум скорости по каждому телу
        var maxSpeed = new Dictionary<string, float>();
        var maxLin = new Dictionary<string, float>();
        foreach (var rb in rig.bodies)
            if (rb != null) { maxSpeed[rb.name] = 0f; maxLin[rb.name] = 0f; }

        float hipsMin = rig.pelvis.position.y;
        float hips0 = hipsMin;

        for (int i = 0; i < 600; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            hipsMin = Mathf.Min(hipsMin, rig.pelvis.position.y);

            if (i > 120)
            {
                foreach (var rb in rig.bodies)
                {
                    if (rb == null) continue;
                    float w = rb.angularVelocity.magnitude;
                    if (w > maxSpeed[rb.name]) maxSpeed[rb.name] = w;
                    float v = rb.linearVelocity.magnitude;
                    if (v > maxLin[rb.name]) maxLin[rb.name] = v;
                }
            }
        }

        Line("");
        Line($"высота таза: {100f * hipsMin / hips0:F0}%");
        Line("");
        Line("=== ТОП-20 ПО УГЛОВОЙ СКОРОСТИ ===");
        Line($"{"кость",-26} | {"угл. макс",10} | {"лин. макс",10}");
        foreach (var kv in maxSpeed.OrderByDescending(k => k.Value).Take(20))
            Line($"{kv.Key,-26} | {kv.Value,10:F1} | {maxLin[kv.Key],10:F2}");

        float total = 0f;
        foreach (var kv in maxSpeed) total += kv.Value;
        Line("");
        Line($"СУММА угловых скоростей: {total:F1} рад/с");

        // по группам
        Line("");
        Line("=== ПО ГРУППАМ ===");
        var groups = new Dictionary<string, (float sum, int n)>();
        foreach (var kv in maxSpeed)
        {
            string g = GroupOf(kv.Key);
            var cur = groups.TryGetValue(g, out var x) ? x : (0f, 0);
            groups[g] = (cur.Item1 + kv.Value, cur.Item2 + 1);
        }
        foreach (var kv in groups.OrderByDescending(k => k.Value.sum))
            Line($"  {kv.Key,-14}: сумма {kv.Value.sum,8:F1}, тел {kv.Value.n,3}, " +
                 $"средняя {kv.Value.sum / Mathf.Max(1, kv.Value.n):F2}");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static string GroupOf(string n)
    {
        if (n.Contains("Index") || n.Contains("Middle") || n.Contains("Ring") ||
            n.Contains("Pinky") || n.Contains("Thumb")) return "пальцы";
        if (n.Contains("Hair") || n.Contains("Jiggle")) return "волосы";
        if (n.StartsWith("Tail")) return "хвост";
        if (n.Contains("Ear")) return "уши";
        if (n.Contains("Eye") || n.Contains("LID") || n.Contains("Jaw")) return "лицо";
        if (n.Contains("Foot") || n.Contains("Toe")) return "стопы";
        if (n.Contains("Knee")) return "голени";
        if (n == "Left leg" || n == "Right leg") return "бёдра";
        if (n == "Hips" || n == "Spine" || n == "Chest" || n == "Neck" || n == "Head") return "корпус";
        if (n.Contains("Arm") || n.Contains("Elbow") || n.Contains("Hand") ||
            n.Contains("Shoulder")) return "руки";
        return "прочее";
    }
}