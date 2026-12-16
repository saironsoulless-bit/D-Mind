using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РАСПРЕДЕЛЕНИЕ comError — КАЛИБРОВКА ЭКСПОНЕНТЫ.
///
/// Некролог предлагал награду 0.30 * exp(-15 * comError). Заказчик верно
/// предупредил: коэффициент 15 привязан к масштабу ошибки. Если он не тот,
/// экспонента либо схлопнется в 0 (нет градиента), либо будет всегда ~1
/// (перестанет различать).
///
/// Меряем реальное распределение comError на:
///   • текущем обученном мозге
///   • случайных мозгах (как в начале эволюции)
///   • падающей кукле (худший случай)
///
/// И подбираем k так, чтобы exp(-k*x) давал разброс 0.1..0.9 на рабочем
/// диапазоне.
/// </summary>
public static class RoxyComCalibration
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/com_calibration.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Калибровка награды ЦМ")]
    public static void Run()
    {
        R.Clear();
        Line($"# КАЛИБРОВКА НАГРАДЫ ЦМ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var trained = Collect("обученный мозг", false);
        var random = Collect("случайный мозг", true);

        Line("");
        Line("=== РАСПРЕДЕЛЕНИЕ comError (см) ===");
        Line($"{"случай",-18} | {"мин",7} | {"25%",7} | {"медиана",8} | {"75%",7} | {"95%",7} | {"макс",7}");
        Line("-------------------|---------|---------|----------|---------|---------|--------");
        Report("обученный", trained);
        Report("случайный", random);

        // подобрать k
        Line("");
        Line("=== ПОДБОР КОЭФФИЦИЕНТА k ДЛЯ exp(-k*x) ===");
        Line("k   | exp на 1 см | exp на 5 см | exp на 10 см | exp на 20 см | годится?");
        Line("----|-------------|-------------|--------------|--------------|---------");

        float bestK = 15f; float bestScore = -1f;
        foreach (float k in new[] { 3f, 5f, 8f, 10f, 15f, 20f, 30f, 50f })
        {
            float e1 = Mathf.Exp(-k * 0.01f);
            float e5 = Mathf.Exp(-k * 0.05f);
            float e10 = Mathf.Exp(-k * 0.10f);
            float e20 = Mathf.Exp(-k * 0.20f);

            // хороший k: на 1 см ещё высоко, на 20 см уже почти 0, рабочий
            // диапазон (2-10 см) даёт заметный разброс
            bool range = e1 > 0.7f && e20 < 0.2f && e5 > 0.15f && e5 < 0.85f;
            Line($"{k,3:F0} | {e1,11:F3} | {e5,11:F3} | {e10,12:F3} | {e20,12:F3} | {(range ? "да" : "")}");

            if (range && k > bestScore) { bestScore = k; bestK = k; }
        }

        Line("");
        Line($"ПОДОБРАННЫЙ k = {bestK:F0}");
        Line($"  на ошибке 2.7 см (наш замер стойки): exp = {Mathf.Exp(-bestK * 0.027f):F3}");
        Line($"  на ошибке 5 см: exp = {Mathf.Exp(-bestK * 0.05f):F3}");
        Line($"  на ошибке 10 см: exp = {Mathf.Exp(-bestK * 0.10f):F3}");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Report(string name, List<float> data)
    {
        if (data.Count == 0) { Line($"{name,-18} | нет данных"); return; }
        var s = data.OrderBy(v => v).ToList();
        float min = s[0], p25 = s[s.Count / 4], med = s[s.Count / 2];
        float p75 = s[s.Count * 3 / 4], p95 = s[Mathf.Min(s.Count - 1, (int)(s.Count * 0.95f))];
        float max = s[s.Count - 1];
        Line($"{name,-18} | {min * 100,7:F1} | {p25 * 100,7:F1} | {med * 100,8:F1} | " +
             $"{p75 * 100,7:F1} | {p95 * 100,7:F1} | {max * 100,7:F1}");
    }

    static List<float> Collect(string label, bool randomBrain)
    {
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

        if (randomBrain)
        {
            cord.brain = new RoxyBrain(cord.SensorCount, 32, cord.MotorCount);
            cord.brain.Randomize(new System.Random(777));
        }
        else cord.LoadBrain();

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

        var list = new List<float>();
        float minH = rig.pelvis.position.y;

        for (int i = 0; i < 600; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
            if (i > 30) list.Add(body.comError);
            minH = Mathf.Min(minH, rig.pelvis.position.y);
        }

        Line($"{label}: высота {100f * minH / 0.87f:F0}%, замеров {list.Count}");
        return list;
    }
}