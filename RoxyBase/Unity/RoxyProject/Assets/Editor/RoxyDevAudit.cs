using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАМЕР ОТКЛОНЕНИЯ ТОЧНО КАК В ТРЕНЕРЕ (20 с, среднее).
///
/// РАСХОЖДЕНИЕ: тренер пишет «откл 0.32см», а pose_compare на 10-й
/// секунде показывает 1.83 см. Один из замеров врёт.
///
/// Разница может быть в длительности: тренер гоняет STEPS=1200 (20 с)
/// и усредняет по всем шагам, pose_compare смотрит 10 с по кадрам.
///
/// Здесь: 1200 шагов, среднее + конец + профиль по секундам.
/// Критерий заказчика: postureDeviation < 1.5 см.
/// </summary>
public static class RoxyDevAudit
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/dev_audit.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    static RagdollRig rig;

    [MenuItem("Roxy/Аудит отклонения груди")]
    public static void Run()
    {
        R.Clear();
        Line($"# АУДИТ ОТКЛОНЕНИЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        Line($"мозг: {cord.brain != null}  nIn={cord.SensorCount} nOut={cord.MotorCount}");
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
        cord.active = true;

        var pel = rig.pelvis;
        Transform sp = null, ch = null, nk = null, hd = null;
        foreach (var b in rig.bones)
        {
            if (b == null) continue;
            if (b.name == "Spine") sp = b;
            else if (b.name == "Chest") ch = b;
            else if (b.name == "Neck") nk = b;
            else if (b.name == "Head") hd = b;
        }

        const int STEPS = 1200;
        float devSum = 0f;
        float devMax = 0f;
        float h0 = pel.position.y;
        float minH = float.MaxValue;

        Line($"{"t,с",4} | {"ОТКЛ,см",8} | {"Z смещ",7} | {"высота",7}");
        Line("-----|----------|---------|--------");

        for (int i = 0; i < STEPS; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            float dev = Dev(pel, ch, hd);
            devSum += dev;
            devMax = Mathf.Max(devMax, dev);
            minH = Mathf.Min(minH, pel.position.y);

            if (i % 120 == 0 || i == STEPS - 1)
                Line($"{i / 60f,4:F0} | {dev,7:F2} | {(ch.position.z - pel.position.z) * 100,6:F1} | {100f * pel.position.y / h0,6:F0}%");
        }

        float avg = devSum / STEPS;
        Line("");
        Line("=== ИТОГ ===");
        Line($"  среднее отклонение:  {avg:F2} см");
        Line($"  максимум:            {devMax:F2} см");
        Line($"  в конце (20 с):      {Dev(pel, ch, hd):F2} см");
        Line($"  высота мин:          {100f * minH / h0:F0}%");
        Line($"  ЦМ:                  {body.comError * 100:F1} см");
        Line("");
        Line($"  критерий < 1.5 см:   {(avg < 1.5f ? "ДА (по среднему)" : "НЕТ")}");

        Finish();
    }

    static float Dev(Transform pel, Transform ch, Transform hd)
    {
        if (pel == null || ch == null || hd == null) return 0f;
        Vector3 lineV = hd.position - pel.position;
        Vector3 toCh = ch.position - pel.position;
        Vector3 lineF = new Vector3(lineV.x, 0f, lineV.z);
        Vector3 chF = new Vector3(toCh.x, 0f, toCh.z);
        if (lineF.sqrMagnitude > 1e-6f)
        {
            Vector3 dir = lineF.normalized;
            return (chF - dir * Vector3.Dot(chF, dir)).magnitude * 100f;
        }
        return chF.magnitude * 100f;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}