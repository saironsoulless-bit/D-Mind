using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ ФИТНЕС 0.000.
///
/// Все особи получают ровно 0 — значит ВСЕ компоненты фитнеса нулевые.
/// Это тупик эволюции: нет градиента, учиться не на чем.
///
/// Проверяем один прогон подробно: что с высотой, ЦМ, наклоном,
/// движением, стопами. И работает ли сеть вообще.
/// </summary>
public static class RoxyTrainDebug
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/train_debug.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Отладка обучения")]
    public static void Run()
    {
        R.Clear();
        Line($"# ОТЛАДКА ОБУЧЕНИЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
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
        cord.brainPath = "C:/SAIRON/Roxy/Brain/test_brain.json";
        cord.EnsureInit();

        int nIn = cord.SensorCount;
        int nOut = cord.MotorCount;
        Line($"сенсоров: {nIn}, моторных выходов: {nOut}");

        // три разных мозга: нулевой, случайный, и «все мышцы на 50%»
        TestBrain(cord, rig, mus, body, "нулевые веса", (b) => { /* всё 0 */ });
        TestBrain(cord, rig, mus, body, "случайные веса", (b) => b.Randomize(new System.Random(42)));
        TestBrain(cord, rig, mus, body, "сила 50% всегда", (b) =>
        {
            // вручную выставить: угол 0, сила 0.5
            for (int i = 0; i < b.b2.Length; i++) b.b2[i] = 0f;
            for (int i = 0; i < b.w2.Length; i++) b.w2[i] = 0f;
            // выходы силы (вторая половина) = 0 → activation = 0.5
        });

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void TestBrain(RoxySpinalCord cord, RagdollRig rig, RoxyMuscles mus,
                          RoxyBalance body, string label,
                          Action<RoxyBrain> setup)
    {
        Line("");
        Line($"=== {label} ===");

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig2 = root.GetComponent<RagdollRig>();
        var mus2 = root.GetComponent<RoxyMuscles>();
        var body2 = root.GetComponent<RoxyBalance>();
        var skin2 = root.GetComponent<RoxySkin>();
        if (skin2 == null) skin2 = root.AddComponent<RoxySkin>();
        var cord2 = root.GetComponent<RoxySpinalCord>();
        if (cord2 == null) cord2 = root.AddComponent<RoxySpinalCord>();

        rig2.EnsureInit(); mus2.EnsureInit(); body2.EnsureInit();
        skin2.rig = rig2; skin2.EnsureInit();
        cord2.rig = rig2; cord2.muscles = mus2; cord2.body = body2; cord2.skin = skin2;
        cord2.motorJoints = MotorJoints;
        cord2.brainPath = "C:/SAIRON/Roxy/Brain/test_brain.json";
        cord2.EnsureInit();

        cord2.brain = new RoxyBrain(cord2.SensorCount, 32, cord2.MotorCount);
        setup(cord2.brain);

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig2.SetFrozen(true);
        mus2.PrepareForStance();
        rig2.SetFrozen(false);
        Physics.SyncTransforms();
        mus2.RelaxAll();
        Physics.SyncTransforms();
        body2.ResetState();
        cord2.active = true;

        var hips = rig2.pelvis;
        float h0 = hips.position.y;
        Line($"  старт: таз Y={h0:F3}");

        float comErrSum = 0f, tiltSum = 0f, motionSum = 0f;
        float minH = h0, maxFootLift = 0f;
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        float fl0 = lf != null ? lf.position.y : 0f;
        float fr0 = rf != null ? rf.position.y : 0f;

        for (int i = 0; i < 600; i++)
        {
            cord2.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body2.Step(1f / 60f);

            comErrSum += body2.comError;
            tiltSum += Mathf.Abs(body2.tiltFwdDeg) + Mathf.Abs(body2.tiltSideDeg);
            minH = Mathf.Min(minH, hips.position.y);

            float mv = 0f;
            foreach (var rb in rig2.bodies) if (rb != null) mv += rb.linearVelocity.magnitude;
            motionSum += mv;

            if (lf != null) maxFootLift = Mathf.Max(maxFootLift, Mathf.Abs(lf.position.y - fl0));
            if (rf != null) maxFootLift = Mathf.Max(maxFootLift, Mathf.Abs(rf.position.y - fr0));

            if (i == 60 || i == 180 || i == 599)
                Line($"    t={i / 60f,4:F1}: таз={100f * hips.position.y / h0,4:F0}% " +
                     $"ЦМ={body2.comError * 100,5:F1} см накл={body2.tiltFwdDeg,6:F1}°");
        }
        cord2.active = false;

        float avgCom = comErrSum / 600f;
        float avgTilt = tiltSum / 600f;
        float avgMotion = motionSum / 600f;
        float heightPct = minH / h0;

        Line($"  ИТОГ: высота {heightPct * 100:F0}%, ЦМ {avgCom * 100:F1} см, " +
             $"наклон {avgTilt:F1}°, движение {avgMotion:F2}, стопы {maxFootLift * 100:F1} см");

        // компоненты фитнеса
        float fHeight = Mathf.Clamp01((heightPct - 0.5f) / 0.5f);
        float fCom = Mathf.Clamp01(1f - avgCom / 0.10f);
        float fTilt = Mathf.Clamp01(1f - avgTilt / 25f);
        float fStill = Mathf.Clamp01(1f - avgMotion / 3f);
        float fFeet = Mathf.Clamp01(1f - maxFootLift / 0.05f);
        float fit = 0.40f * fHeight + 0.25f * fCom + 0.15f * fTilt + 0.15f * fStill + 0.05f * fFeet;

        Line($"  компоненты: высота {fHeight:F2}, ЦМ {fCom:F2}, наклон {fTilt:F2}, " +
             $"неподвижность {fStill:F2}, стопы {fFeet:F2}");
        Line($"  ФИТНЕС: {fit:F3}");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}