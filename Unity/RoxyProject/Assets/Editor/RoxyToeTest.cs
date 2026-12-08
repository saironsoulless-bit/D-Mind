using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РАБОТАЕТ ЛИ ПАЛЕЦ НОГИ ТЕПЕРЬ (мышца добавлена в группу toe).
///
/// Замер: в _map появилась группа toe (2 мышцы, spring 15000).
/// Теперь проверяем, что это даёт реальное движение: командуем угол —
/// палец должен повернуться и удержать позу.
///
/// Без этой мышцы палец болтался пассивно (spring=0) и переката не было.
/// </summary>
public static class RoxyToeTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/toe_test.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест мышцы пальцев")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЕСТ МЫШЦЫ ПАЛЬЦЕВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        // таз держим, чтобы тело не падало во время пробы
        var prb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        if (prb != null) prb.isKinematic = true;

        mus.RestoreAll();
        Physics.SyncTransforms();

        foreach (var name in new[] { "Left Toe", "Right Toe" })
        {
            Transform toe = null;
            foreach (var b in rig.bones) if (b != null && b.name == name) { toe = b; break; }
            if (toe == null) { Line($"  {name}: НЕТ КОСТИ"); continue; }

            var j = toe.GetComponent<ConfigurableJoint>();
            var rb = toe.GetComponent<Rigidbody>();

            Line($"=== {name} ===");
            Line($"  spring={j.slerpDrive.positionSpring:F0} damper={j.slerpDrive.positionDamper:F0} " +
                 $"force={j.slerpDrive.maximumForce:F0}");
            Line($"  масса={rb.mass:F3} кг, предел {j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}");
            Line($"  {"цель",5} | {"факт",7} | {"%",5} | вердикт");
            Line("--------|---------|-------|---------");

            foreach (float target in new[] { -30f, -15f, 4f })
            {
                // сброс в нейтраль
                mus.RelaxAll();
                rig.ResetPose();
                Physics.SyncTransforms();
                for (int i = 0; i < 10; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
                mus.RestoreAll();
                Physics.SyncTransforms();

                Quaternion rest = toe.localRotation;
                mus.SetTarget(name, target);
                Physics.SyncTransforms();

                for (int i = 0; i < 90; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

                Quaternion d = toe.localRotation * Quaternion.Inverse(rest);
                Vector3 ax = j.axis.normalized;
                float got = 2f * Mathf.Atan2(
                    Vector3.Dot(new Vector3(d.x, d.y, d.z), ax), d.w) * Mathf.Rad2Deg;
                if (got > 180f) got -= 360f;
                if (got < -180f) got += 360f;

                float pct = Mathf.Abs(target) > 0.1f ? 100f * Mathf.Abs(got) / Mathf.Abs(target) : 0f;
                string verdict = Mathf.Abs(got) < 1f ? "НЕ ДВИГАЕТСЯ"
                               : pct > 70f ? "РАБОТАЕТ"
                               : pct > 30f ? "слабо"
                               : "очень слабо";
                Line($"  {target,5:F0} | {got,7:F1} | {pct,4:F0}% | {verdict}");
            }
            Line("");
        }

        Line("=== ВЫВОД ===");
        Line("  Если палец поворачивается >70% цели — мышца работает,");
        Line("  перекат стопы физически возможен.");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}