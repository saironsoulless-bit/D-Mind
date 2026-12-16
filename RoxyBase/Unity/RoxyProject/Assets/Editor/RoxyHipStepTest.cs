using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРОВЕРКА ПОСЛЕ ВЫРАВНИВАНИЯ ОСЕЙ БЁДЕР.
///
/// Оси теперь обе (1,0,0) в мире. Проверяем ГЛАВНОЕ: поворот на +25°
/// должен вынести стопу ВПЕРЁД на 15-20 см, и ОДИНАКОВО для обеих ног.
///
/// Если для левой 15, а для правой 5 — оси всё ещё разные.
/// Если обе дают ~0 по Z, но много по X — ось всё ещё не та.
/// </summary>
public static class RoxyHipStepTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hip_step.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест выноса ноги после осей")]
    public static void Run()
    {
        R.Clear();
        Line($"# ВЫНОС НОГИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        var prb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        if (prb != null) prb.isKinematic = true;

        Line($"{"нога",10} | {"цель",5} | {"факт",7} | {"стопа X",9} | {"стопа Z",9} | {"стопа Y",9} | вердикт");
        Line("-----------|-------|---------|-----------|-----------|-----------|---------");

        foreach (var (hip, foot) in new[] {
            ("Left leg", "Left Foot"), ("Right leg", "Right Foot") })
        {
            Transform ht = null, ft = null;
            foreach (var b in rig.bones)
            {
                if (b == null) continue;
                if (b.name == hip) ht = b;
                if (b.name == foot) ft = b;
            }
            if (ht == null || ft == null) { Line($"  {hip}: нет кости"); continue; }

            var j = ht.GetComponent<ConfigurableJoint>();

            foreach (float target in new[] { 25f, -25f })
            {
                // сброс
                mus.RelaxAll();
                rig.ResetPose();
                Physics.SyncTransforms();
                for (int i = 0; i < 10; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
                mus.RestoreAll();
                Physics.SyncTransforms();

                Quaternion rest = ht.localRotation;
                Vector3 f0 = ft.position;

                mus.SetTarget(hip, target);
                Physics.SyncTransforms();

                for (int i = 0; i < 120; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

                Quaternion d = ht.localRotation * Quaternion.Inverse(rest);
                Vector3 ax = j.axis.normalized;
                float got = 2f * Mathf.Atan2(
                    Vector3.Dot(new Vector3(d.x, d.y, d.z), ax), d.w) * Mathf.Rad2Deg;
                if (got > 180f) got -= 360f;
                if (got < -180f) got += 360f;

                Vector3 dd = ft.position - f0;
                float dx = dd.x * 100f, dz = dd.z * 100f, dy = dd.y * 100f;

                string verdict = Mathf.Abs(dz) >= 15f ? "ВЫНОС ВПЕРЁД (ок)"
                               : Mathf.Abs(dz) >= 8f ? "вынос мал"
                               : Mathf.Abs(dx) > Mathf.Abs(dz) * 1.5f ? "УХОДИТ В БОК"
                               : "почти не двигается";

                Line($"  {hip,-10} | {target,5:F0} | {got,7:F1} | {dx,9:F1} | {dz,9:F1} | {dy,9:F1} | {verdict}");
            }
        }

        Line("");
        Line("=== КРИТЕРИЙ ===");
        Line("  Обе ноги должны дать |стопа Z| >= 15 см при повороте на 25°.");
        Line("  Если одна даёт 15, а другая 5 — оси всё ещё разные.");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}