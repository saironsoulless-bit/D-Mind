using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПУНКТ 1: СЕНСОР tiltSideDeg ПРОТИВ РЕАЛЬНОГО КРЕНА.
///
/// НАЙДЕННЫЙ БАГ (RoxyBalance L158-160):
///     Vector3 up = pelvis.up;
///     tiltFwd  = Dot(up, forward) * Rad2Deg;
///     tiltSide = Dot(up, right)   * Rad2Deg;
///
/// Dot(up, right) = sin(угол крена), а не сам угол.
/// Умножение на Rad2Deg даёт sin(θ)*57.3, что для малых углов
/// примерно равно θ*57.3/57.3 = θ... НЕТ: sin(θ) в радианах,
/// умножить на 57.3 = sin(θ°)*57.3. Для θ=13°: sin(13°)=0.225,
/// 0.225*57.3 = 12.9° — то есть почти верно для МАЛЫХ углов!
///
/// Но есть ВТОРАЯ проблема: pelvis.up у этого скелета ПЕРЕВЁРНУТ
/// (замер: Vector3.Angle(pv.up, up) = 180°). Тогда Dot даёт
/// ОТРИЦАТЕЛЬНЫЙ знак, и направление крена инвертируется.
///
/// Здесь меряем: сенсор vs реальный угол таз→грудь в плоскости XZ.
/// </summary>
public static class RoxyTiltSensorAudit
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/tilt_sensor.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    [MenuItem("Roxy/Пункт 1: аудит сенсора наклона")]
    public static void Run()
    {
        R.Clear();
        Line($"# АУДИТ СЕНСОРА НАКЛОНА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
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

        var pelvis = rig.pelvis;
        var chest = Find(rig, "Chest");
        var head = Find(rig, "Head");

        Line("=== ЧТО ТАКОЕ pelvis.up У ЭТОГО СКЕЛЕТА ===");
        Line($"  pelvis.up = ({pelvis.up.x:F3},{pelvis.up.y:F3},{pelvis.up.z:F3})");
        Line($"  угол pelvis.up от мировой вертикали: {Vector3.Angle(pelvis.up, Vector3.up):F1}°");
        Line($"  pelvis.forward = ({pelvis.forward.x:F3},{pelvis.forward.y:F3},{pelvis.forward.z:F3})");
        Line($"  pelvis.right = ({pelvis.right.x:F3},{pelvis.right.y:F3},{pelvis.right.z:F3})");
        Line("");

        Line($"{"t,с",4} | {"сенсор вбок",11} | {"сенсор вперёд",12} | {"РЕАЛЬНЫЙ вбок",13} | {"РЕАЛЬНЫЙ вперёд",14} | расхождение");
        Line("-----|-------------|--------------|---------------|----------------|-------------");

        const float DT = 1f / 60f;
        float maxDiff = 0f, sumDiff = 0f; int nDiff = 0;

        for (int i = 0; i < 600; i++)
        {
            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            if (i % 60 == 0 || i == 599)
            {
                // реальный крен: вектор таз→грудь, разложенный по осям
                Vector3 v = chest.position - pelvis.position;
                float realSide = Mathf.Atan2(v.x, Mathf.Abs(v.y) + 1e-6f) * Mathf.Rad2Deg;
                float realFwd = Mathf.Atan2(v.z, Mathf.Abs(v.y) + 1e-6f) * Mathf.Rad2Deg;

                float sensorSide = body.tiltSideDeg;
                float sensorFwd = body.tiltFwdDeg;
                float diff = Mathf.Abs(sensorSide - realSide);
                maxDiff = Mathf.Max(maxDiff, diff);
                sumDiff += diff; nDiff++;

                Line($"{i * DT,4:F0} | {sensorSide,10:F1}° | {sensorFwd,11:F1}° | " +
                     $"{realSide,12:F1}° | {realFwd,13:F1}° | {diff,6:F1}°");
            }
        }

        Line("");
        Line("=== ИТОГ ===");
        Line($"  максимальное расхождение вбок: {maxDiff:F1}°");
        Line($"  среднее расхождение вбок:      {sumDiff / Mathf.Max(1, nDiff):F1}°");
        Line($"  порог: < 2°");
        Line($"  СТАТУС: {(maxDiff < 2f ? "ОК" : "НЕ ОК — сенсор врёт")}");

        Finish();
    }

    static Transform Find(RagdollRig rig, string name)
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