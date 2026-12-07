using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАМЕР ЧЕТЫРЁХ МЕТРИК, КАК ПРОСИЛ ЗАКАЗЧИК:
///   • амплитуда коленей
///   • comError (ошибка ЦМ)
///   • forward speed (скорость вперёд, м/с)
///   • phase (фаза походки и её прогресс)
///
/// ЗАКАЗЧИК: «я видел твои отчёты где что-то говорится про шаги, ни 1
/// я в плеере не увидел». Значит мои цифры не отражали реальность.
/// Здесь — четыре честных числа, по которым видно, есть шаг или нет.
///
/// ФАЗА ВАЖНА: если phase не проходит полный круг 0->1, значит мозг
/// вообще не знает, где он в цикле шага, и шага быть не может.
/// </summary>
public static class RoxyMetricsProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/metrics.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head", "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/Четыре метрики")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЧЕТЫРЕ МЕТРИКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // прогрев процесса
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = MotorJoints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_trained.json";
        cord.EnsureInit();
        cord.LoadBrain();

        Line($"сенсоров {cord.SensorCount}, выходов {cord.MotorCount}, " +
             $"мозг {(cord.brain != null ? cord.brain.nIn + "x" + cord.brain.nOut : "НЕТ")}");

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line("!!! РАЗМЕРНОСТЬ НЕ СОВПАЛА — мозг случайный");
            Finish(); return;
        }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // ТОЧНО КАК В ТЕСТЕ: прогрев физики 5 шагов ДО старта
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
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        // поза покоя для амплитуды
        var rest = new System.Collections.Generic.Dictionary<string, Quaternion>();
        foreach (var mn in MotorJoints)
        {
            var t = Find(root, mn);
            if (t != null) rest[mn] = t.localRotation;
        }

        float h0 = rig.pelvis.position.y;
        Vector3 startPos = rig.pelvis.position;

        body.ResetState();
        cord.active = true;

        var minAng = new System.Collections.Generic.Dictionary<string, float>();
        var maxAng = new System.Collections.Generic.Dictionary<string, float>();
        foreach (var mn in MotorJoints) { minAng[mn] = 999f; maxAng[mn] = -999f; }

        float gaitPhase = 0f;
        const float DT = 1f / 60f;
        const float GaitSlowdown = 3f;

        float minComErr = 0f, maxComErr = 0f, sumComErr = 0f;
        float minPhase = 999f, maxPhase = -999f;
        int phaseWraps = 0;
        float prevPhase = 0f;
        int n = 0;
        float fallTime = -1f;

        Line("");
        Line($"{"t",3} | {"таз%",5} | {"Лколено",8} | {"Пколено",8} | {"ЦМсм",6} | {"вперёд м/с",10} | {"phase",6}");
        Line("----|-------|----------|----------|--------|------------|-------");

        float prevFwd = 0f;
        for (int i = 0; i < 1200; i++)   // 20 секунд
        {
            // фаза — как в тренере
            gaitPhase += DT / GaitSlowdown;
            cord.gaitPhase = Mathf.Repeat(gaitPhase / 1f, 1f);
            float phase = cord.gaitPhase;

            if (phase < prevPhase - 0.5f) phaseWraps++;
            prevPhase = phase;
            minPhase = Mathf.Min(minPhase, phase);
            maxPhase = Mathf.Max(maxPhase, phase);

            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            // амплитуда коленей
            foreach (var mn in MotorJoints)
            {
                var t = Find(root, mn);
                if (t == null || !rest.ContainsKey(mn)) continue;
                var j = t.GetComponent<ConfigurableJoint>();
                Quaternion d = t.localRotation * Quaternion.Inverse(rest[mn]);
                Vector3 ax = j != null ? j.axis.normalized : Vector3.right;
                float a = 2f * Mathf.Atan2(
                    Vector3.Dot(new Vector3(d.x, d.y, d.z), ax), d.w) * Mathf.Rad2Deg;
                a = Mathf.Abs(a);
                if (a < minAng[mn]) minAng[mn] = a;
                if (a > maxAng[mn]) maxAng[mn] = a;
            }

            // ЦМ
            float comErr = body.comError;
            minComErr = n == 0 ? comErr : Mathf.Min(minComErr, comErr);
            maxComErr = Mathf.Max(maxComErr, comErr);
            sumComErr += comErr;

            // forward speed
            float fwd = Vector3.Dot(rig.pelvis.position - startPos, Vector3.forward);
            float speed = (fwd - prevFwd) / DT;
            prevFwd = fwd;

            if (fallTime < 0f && rig.pelvis.position.y < h0 * 0.70f)
                fallTime = i * DT;

            if (i % 60 == 0)
            {
                float pct = 100f * rig.pelvis.position.y / h0;
                float kL = maxAng["Left Knee"] - minAng["Left Knee"];
                float kR = maxAng["Right Knee"] - minAng["Right Knee"];
                Line($"{i * DT,3:F0} | {pct,5:F0} | {kL,8:F1} | {kR,8:F1} | " +
                     $"{comErr * 100,6:F2} | {speed,10:F3} | {phase,6:F2}");
            }
            n++;
        }

        float endPct = 100f * rig.pelvis.position.y / h0;
        float endFwd = Vector3.Dot(rig.pelvis.position - startPos, Vector3.forward);

        Line("");
        Line("=== ИТОГ ===");
        Line($"амплитуда ЛЕВОГО колена:  {maxAng["Left Knee"] - minAng["Left Knee"]:F1}°");
        Line($"амплитуда ПРАВОГО колена: {maxAng["Right Knee"] - minAng["Right Knee"]:F1}°");
        Line($"comError: мин {minComErr * 100:F2} см, макс {maxComErr * 100:F2} см, среднее {sumComErr / n * 100:F2} см");
        Line($"forward: {endFwd:F3} м за 20 с, средняя скорость {endFwd / 20f:F3} м/с");
        Line($"phase: прошла {minPhase:F2}..{maxPhase:F2}, полных кругов {phaseWraps}");
        Line($"высота: {endPct:F0}% от старта");
        Line($"падение: {(fallTime < 0 ? "не упала" : fallTime.ToString("F1") + " с")}");
        Line("");
        Line("=== ЧТО ЭТО ЗНАЧИТ ===");
        Line($"  phase кругов: {phaseWraps} — если 0, мозг не знает цикл шага");
        Line($"  скорость: {endFwd / 20f:F3} м/с — у человека 1.4 м/с");
        Line($"  колено: {maxAng["Left Knee"] - minAng["Left Knee"]:F0}° — у человека 60° в шаге");

        Finish();
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}