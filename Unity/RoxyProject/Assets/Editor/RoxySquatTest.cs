using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРИСЕД: полный цикл вниз и вверх, без падения на колени.
///
/// ЗАКАЗЧИК: «пусть сделает из положения стоя полный присед и вернётся
/// обратно, причём не упала на колени и встала, а именно полный спектр
/// работы мышц — держат и при движении вниз, и при движении вверх».
///
/// ЗАМЕР (knee_bend) подтвердил, что механика есть:
///   цель -80° -> колено 83°, таз опускается 0.877 -> 0.702
/// То есть присесть она МОЖЕТ физически. Вопрос — удержит ли равновесие.
///
/// Проверяем три фазы:
///   1. ВНИЗ: опускание таза до целевой глубины;
///   2. ДЕРЖАТЬ: удержание в нижней точке 1 секунду;
///   3. ВВЕРХ: возврат в стойку.
/// Критерии: таз опустился и вернулся, колени гнулись, кукла не упала,
/// стопы не отрывались.
/// </summary>
public static class RoxySquatTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    const string OutLog = "C:/SAIRON/Roxy/Docs/squat.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Тест приседа")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЕСТ ПРИСЕДА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Три фазы: вниз, удержание, вверх. Кукла не должна упасть.");
        Line("");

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
        cord.brainPath = BrainPath;
        cord.EnsureInit();
        cord.LoadBrain();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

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
        body.ResetState();
        cord.active = true;

        float h0 = rig.pelvis.position.y;
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        float lf0 = lf.position.y, rf0 = rf.position.y;

        Line($"исходно: таз {h0:F3} м, стопа L {lf0:F3}, R {rf0:F3}");
        Line("");
        Line($"{"фаза",-12} | {"таз Y",7} | {"таз %",6} | {"колено L",9} | {"колено R",9} | {"стопа L",8} | {"стопа R",8} | вердикт");
        Line("-------------|--------|-------|-----------|-----------|----------|----------|--------");

        float minH = h0, maxKneeL = 0f, maxKneeR = 0f, maxFootL = 0f, maxFootR = 0f;
        var lk = Find(root, "Left Knee");
        var rk = Find(root, "Right Knee");
        Quaternion lk0 = lk.localRotation, rk0 = rk.localRotation;

        // ---- ФАЗА 1: ВНИЗ (2 с) ----
        for (int i = 0; i < 120; i++)
        {
            float t = i / 120f;
            // плавно наращиваем сгиб колен и наклон
            mus.SetTarget("Left Knee", -80f * t);
            mus.SetTarget("Right Knee", -80f * t);
            cord.Think(1f / 60f);
            // возвращаем команду сети на колени — она должна удержать
            mus.SetTarget("Left Knee", -80f * t);
            mus.SetTarget("Right Knee", -80f * t);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, rig.pelvis.position.y);
            maxKneeL = Mathf.Max(maxKneeL, Quaternion.Angle(lk.localRotation, lk0));
            maxKneeR = Mathf.Max(maxKneeR, Quaternion.Angle(rk.localRotation, rk0));
            maxFootL = Mathf.Max(maxFootL, Mathf.Abs(lf.position.y - lf0));
            maxFootR = Mathf.Max(maxFootR, Mathf.Abs(rf.position.y - rf0));
        }
        Report(Line, "вниз", rig, h0, lk, rk, lk0, rk0, lf, rf, lf0, rf0);

        // ---- ФАЗА 2: ДЕРЖАТЬ (1 с) ----
        for (int i = 0; i < 60; i++)
        {
            mus.SetTarget("Left Knee", -80f);
            mus.SetTarget("Right Knee", -80f);
            cord.Think(1f / 60f);
            mus.SetTarget("Left Knee", -80f);
            mus.SetTarget("Right Knee", -80f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, rig.pelvis.position.y);
            maxFootL = Mathf.Max(maxFootL, Mathf.Abs(lf.position.y - lf0));
            maxFootR = Mathf.Max(maxFootR, Mathf.Abs(rf.position.y - rf0));
        }
        Report(Line, "держим", rig, h0, lk, rk, lk0, rk0, lf, rf, lf0, rf0);

        // ---- ФАЗА 3: ВВЕРХ (2 с) ----
        for (int i = 0; i < 120; i++)
        {
            float t = 1f - i / 120f;
            mus.SetTarget("Left Knee", -80f * t);
            mus.SetTarget("Right Knee", -80f * t);
            cord.Think(1f / 60f);
            mus.SetTarget("Left Knee", -80f * t);
            mus.SetTarget("Right Knee", -80f * t);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, rig.pelvis.position.y);
            maxFootL = Mathf.Max(maxFootL, Mathf.Abs(lf.position.y - lf0));
            maxFootR = Mathf.Max(maxFootR, Mathf.Abs(rf.position.y - rf0));
        }
        Report(Line, "вверх", rig, h0, lk, rk, lk0, rk0, lf, rf, lf0, rf0);

        float finalH = rig.pelvis.position.y;
        float minPct = 100f * minH / h0;
        float finalPct = 100f * finalH / h0;

        Line("");
        Line("=== ИТОГ ===");
        Line($"  минимальная высота таза: {minPct:F0}% (присел)");
        Line($"  конечная высота таза:    {finalPct:F0}% (встал)");
        Line($"  максимальный сгиб колена: L {maxKneeL:F0}°, R {maxKneeR:F0}°");
        Line($"  отрыв стоп: L {maxFootL * 100:F1} см, R {maxFootR * 100:F1} см");
        Line("");
        Line($"  ПРИСЕЛ:    {(minPct < 85f ? "ДА" : "НЕТ")} — таз опускался ниже 85%");
        Line($"  ВСТАЛ:     {(finalPct > 90f ? "ДА" : "НЕТ")} — вернулся выше 90%");
        Line($"  КОЛЕНИ:    {(maxKneeL > 40f && maxKneeR > 40f ? "ДА" : "НЕТ")} — гнулись больше 40°");
        Line($"  НЕ УПАЛ:   {(minPct > 55f ? "ДА" : "НЕТ")} — таз не провалился ниже 55%");
        Line($"  СТОПЫ:     {(maxFootL < 0.05f && maxFootR < 0.05f ? "ДА" : "НЕТ")} — не отрывались больше 5 см");

        bool pass = minPct < 85f && finalPct > 90f && maxKneeL > 40f && maxKneeR > 40f
                    && minPct > 55f && maxFootL < 0.05f && maxFootR < 0.05f;
        Line("");
        Line(pass ? "ТЕСТ ПРИСЕДА ПРОЙДЕН" : "ТЕСТ ПРИСЕДА НЕ ПРОЙДЕН");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void Report(Action<string> Line, string phase, RagdollRig rig, float h0,
                       Transform lk, Transform rk, Quaternion lk0, Quaternion rk0,
                       Transform lf, Transform rf, float lf0, float rf0)
    {
        float h = rig.pelvis.position.y;
        float kl = Quaternion.Angle(lk.localRotation, lk0);
        float kr = Quaternion.Angle(rk.localRotation, rk0);
        Line($"{phase,-12} | {h,7:F3} | {100f * h / h0,5:F0}% | {kl,9:F0} | {kr,9:F0} | " +
             $"{(lf.position.y - lf0) * 100,7:F1} | {(rf.position.y - rf0) * 100,7:F1} |");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}