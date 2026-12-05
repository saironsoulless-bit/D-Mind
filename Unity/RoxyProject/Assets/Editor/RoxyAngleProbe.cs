using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ЛОМАЕТ СТОЙКУ: УГЛЫ ИЛИ СИЛА.
///
/// Замер stand_test: с сетью 12%, а с сетью + толчок 99%. Значит сеть
/// иногда попадает в хорошую ветку, иногда в плохую — шум.
///
/// Замер activation: при ПОСТОЯННОЙ активации 0.6-1.0 и цели «поза покоя»
/// она стоит 99% стабильно. Значит сила достаточна.
///
/// Гипотеза: сеть ломает стойку тем, что задаёт БОЛЬШИЕ УГЛЫ. Для стояния
/// нужны малые коррекции, а не полный диапазон сустава.
///
/// Проверяем: постоянная сила 0.9 + углы, масштабированные на k.
/// </summary>
public static class RoxyAngleProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/angle_scale.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Масштаб углов")]
    public static void Run()
    {
        R.Clear();
        Line($"# МАСШТАБ УГЛОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("сила | масштаб угла | высота | ЦМ | вердикт");
        Line("-----|--------------|--------|-----|--------");

        foreach (float force in new[] { 0.7f, 0.9f, 1.0f })
        {
            foreach (float k in new[] { 0f, 0.05f, 0.1f, 0.2f, 0.4f, 1.0f })
            {
                var (h, com) = RunOne(force, k);
                string v = h > 85f ? "СТОИТ" : (h > 50f ? "просела" : "упала");
                Line($"{force,4:F1} | {k,12:F2} | {h,5:F0}% | {com,4:F1} см | {v}");
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static (float, float) RunOne(float force, float angleScale)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        body.ResetState();

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        float minH = h0;
        float comSum = 0f;

        // синусоидальный «угол» — имитация выхода сети, амплитуда по k
        for (int i = 0; i < 600; i++)
        {
            float t = i / 60f;
            int idx = 0;
            foreach (var m in mus.All)
            {
                var j = m.joint;
                if (j == null) { idx++; continue; }

                // псевдо-выход сети: медленная волна, разная для суставов
                float wave = Mathf.Sin(t * 2f + idx * 0.7f) * angleScale;

                j.rotationDriveMode = RotationDriveMode.Slerp;
                var d = j.slerpDrive;
                d.positionSpring = RoxyMuscles.SpringFor(m.group) * force;
                d.positionDamper = RoxyMuscles.DamperFor(m.group) * Mathf.Max(0.15f, force);
                d.maximumForce = RoxyMuscles.ForceFor(m.group) * force;
                j.slerpDrive = d;

                // диапазон сустава
                float lo = j.lowAngularXLimit.limit;
                float hi = j.highAngularXLimit.limit;
                if (m.bone.Contains("Knee") || m.bone.Contains("Elbow"))
                { float t2 = lo; lo = -hi; hi = -t2; }
                float ang = Mathf.Lerp(0f, wave >= 0 ? hi : lo, Mathf.Abs(wave));

                j.targetRotation = Mathf.Abs(ang) < 0.01f
                    ? Quaternion.identity
                    : Quaternion.AngleAxis(ang, m.axisLocal);
                idx++;
            }

            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
            minH = Mathf.Min(minH, hips.position.y);
            comSum += body.comError;
        }

        return (100f * minH / h0, comSum / 600f * 100f);
    }
}