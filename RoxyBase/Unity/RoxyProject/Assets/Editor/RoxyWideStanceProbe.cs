using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РАССТАВИТЬ СТОПЫ НА ШИРИНУ ПЛЕЧ — И ЗАМЕРИТЬ, ЧТО ПЕРЕНОС ПОШЁЛ.
///
/// ЗАКАЗЧИК: «для переноса нужно расставить ноги на ширине плеч и смотреть,
/// чтобы таз и спина, оставаясь в прямом положении, перемещались от одной
/// ноги к другой».
///
/// ЗАМЕР (stance_width): стопы 17.1 см, плечи 22.8 см — стойка УЖЕ плеч
/// в 1.3 раза. Проверяем гипотезу: разведём стопы отведением бёдер на
/// ±11.4 см (под плечи), и посмотрим, даёт ли это перенос веса БЕЗ наклона.
///
/// Меряем три вещи одновременно:
///   1. доля веса на левой/правой ноге (диапазон = амплитуда переноса);
///   2. наклон таза (должен оставаться малым — таз прямой);
///   3. наклон корпуса вперёд/вбок.
/// </summary>
public static class RoxyWideStanceProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    const string OutLog = "C:/SAIRON/Roxy/Docs/wide_stance.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Широкая стойка и перенос")]
    public static void Run()
    {
        R.Clear();
        Line($"# ШИРОКАЯ СТОЙКА И ПЕРЕНОС  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Стопы разводим отведением бёдер до ширины плеч, затем качаем");
        Line("вес в стороны и смотрим: идёт перенос, и остаётся ли таз прямым?");
        Line("");
        Line($"{"рисунок",-14} | {"ширина стоп",12} | {"вес L",-14} | {"амплитуда",9} | {"наклон таза",11}");
        Line("---------------|--------------|----------------|-----------|------------");

        // 1) как есть
        var a = Trial(0f);
        Line($"{"как есть",-14} | {a.feet * 100,10:F1}см | " +
             $"{a.minShare:F2}..{a.maxShare:F2} | {a.amp * 100,7:F0}% | {a.tilt,9:F1}°");

        // 2) разведены отведением бёдер
        var b = Trial(12f);
        Line($"{"отведены 12°",-14} | {b.feet * 100,10:F1}см | " +
             $"{b.minShare:F2}..{b.maxShare:F2} | {b.amp * 100,7:F0}% | {b.tilt,9:F1}°");

        var c = Trial(20f);
        Line($"{"отведены 20°",-14} | {c.feet * 100,10:F1}см | " +
             $"{c.minShare:F2}..{c.maxShare:F2} | {c.amp * 100,7:F0}% | {c.tilt,9:F1}°");

        Line("");
        Line("Амплитуда = размах доли веса. Наклон таза — средний за прогон.");
        Line("");
        if (c.amp > a.amp * 1.5f)
            Line("ВЫВОД: широкая стойка ДАЁТ больше переноса — гипотеза верна.");
        else
            Line("ВЫВОД: ширина стойки сама по себе перенос не даёт —");
        Line("значит нужна награда за перенос ПРИ УСЛОВИИ прямого таза,");
        Line("иначе сеть будет наклоняться вместо переноса.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    struct StanceResult
    {
        public float feet, minShare, maxShare, amp, tilt;
    }

    static StanceResult Trial(float abductDeg)
    {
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
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();

        // РАЗВЕСТИ БЁДРА: отведение через боковую ось (SetTarget2D)
        if (abductDeg > 0f)
        {
            mus.RestoreAll();
            mus.SetTarget2D("Left leg", 0f, abductDeg);
            mus.SetTarget2D("Right leg", 0f, -abductDeg);
            for (int i = 0; i < 40; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        }

        for (int w = 0; w < 5; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();
        cord.active = true;

        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        float feet = (lf != null && rf != null) ? rf.position.x - lf.position.x : 0f;

        float minS = 1f, maxS = 0f, tiltSum = 0f;
        int n = 0;

        for (int i = 0; i < 900; i++)
        {
            // качаем вес в стороны вручную — проверяем МЕХАНИЧЕСКУЮ возможность
            float ab = abductDeg > 0f
                ? Mathf.Sin(i * (1f / 60f) * 2f * Mathf.PI * 0.2f) * abductDeg
                : 0f;
            if (abductDeg > 0f)
            {
                mus.SetTarget2D("Left leg", 0f, abductDeg + ab);
                mus.SetTarget2D("Right leg", 0f, -abductDeg + ab);
            }

            cord.Think(1f / 60f);
            if (abductDeg > 0f)
            {
                mus.SetTarget2D("Left leg", 0f, abductDeg + ab);
                mus.SetTarget2D("Right leg", 0f, -abductDeg + ab);
            }
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            if (i > 60)
            {
                float wl = skin.weightLeft, wr = skin.weightRight;
                if (wl + wr > 1f)
                {
                    float s = wl / (wl + wr);
                    if (s < minS) minS = s;
                    if (s > maxS) maxS = s;
                }
                tiltSum += Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg);
                n++;
            }
        }

        return new StanceResult
        {
            feet = feet,
            minShare = minS,
            maxShare = maxS,
            amp = maxS - minS,
            tilt = n > 0 ? tiltSum / n : 0f,
        };
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}