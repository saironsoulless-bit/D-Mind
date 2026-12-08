using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДОХОДИТ ЛИ УГОЛ КЛИПА ДО ШАРНИРА.
///
/// ЗАМЕР (fall_trace): стопы почти не выносятся (Л Z 0.3 -> 4.1 см за 2 с).
/// Но клип даёт достаточный размах: бедро 12°, колено 55° — это 38 см
/// выноса по кинематике.
///
/// Значит угол клипа НЕ ДОХОДИТ до шарнира, или доходит но не даёт эффекта.
///
/// Проверяем ПРЯМО: подаём угол клипа для колена и смотрим, согнулось ли
/// колено физически. И то же для бедра.
/// </summary>
public static class RoxyClipReach
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/clip_reach.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Доходит ли клип до шарнира")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДОХОДИТ ЛИ КЛИП ДО ШАРНИРА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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
        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);

        var legT = RoxyEpisode.Find(root, "Left leg");
        var kneeT = RoxyEpisode.Find(root, "Left Knee");
        var footT = RoxyEpisode.Find(root, "Left Foot");
        var jl = legT.GetComponent<ConfigurableJoint>();
        var jk = kneeT.GetComponent<ConfigurableJoint>();

        Line($"ось бедра: ({jl.axis.x:F2},{jl.axis.y:F2},{jl.axis.z:F2}) " +
             $"пределы {jl.lowAngularXLimit.limit:F0}..{jl.highAngularXLimit.limit:F0}");
        Line($"ось колена: ({jk.axis.x:F2},{jk.axis.y:F2},{jk.axis.z:F2}) " +
             $"пределы {jk.lowAngularXLimit.limit:F0}..{jk.highAngularXLimit.limit:F0}");
        Line("");

        Quaternion restLeg = legT.localRotation;
        Quaternion restKnee = kneeT.localRotation;
        Vector3 foot0 = footT.position;

        Line("=== ПОДАЁМ УГОЛ КЛИПА НАПРЯМУЮ, СМОТРИМ ЭФФЕКТ ===");
        Line($"{"что подали",-28} | {"факт колена",12} | {"факт бедра",11} | {"стопа Z",9} | {"стопа Y",9}");
        Line("----------------------------|--------------|-------------|-----------|----------");

        foreach (var (label, kneeAng, legAng) in new[] {
            ("покой", 0f, 0f),
            ("колено -50 (из клипа)", -50f, 0f),
            ("колено -30", -30f, 0f),
            ("бедро secondary +20", 0f, 20f),
            ("бедро secondary -15", 0f, -15f),
            ("колено -50 + бедро -7", -50f, -7f),
            ("колено -50 + бедро +4", -50f, 4f) })
        {
            // сброс
            rig.SetFrozen(true);
            mus.PrepareForStance();
            rig.ResetPose();
            rig.SetFrozen(false);
            Physics.SyncTransforms();
            mus.RestoreAll();
            Physics.SyncTransforms();

            Quaternion rl = legT.localRotation;
            Quaternion rk = kneeT.localRotation;
            Vector3 f0 = footT.position;

            // БЕДРО ПОДАЁМ ПО SECONDARY ОСИ — там вынос вперёд.
            if (Mathf.Abs(kneeAng) > 0.01f) mus.SetTarget("Left Knee", kneeAng);
            if (Mathf.Abs(legAng) > 0.01f)
            {
                jl.targetRotation = Quaternion.AngleAxis(legAng, jl.secondaryAxis.normalized);
                var dl2 = jl.slerpDrive;
                dl2.positionSpring = RoxyMuscles.SpringFor("hip") * 0.6f;
                dl2.positionDamper = RoxyMuscles.DamperFor("hip");
                dl2.maximumForce = RoxyMuscles.ForceFor("hip") * 0.6f;
                jl.slerpDrive = dl2;
            }
            Physics.SyncTransforms();

            for (int i = 0; i < 90; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            // факт
            Quaternion dk = kneeT.localRotation * Quaternion.Inverse(rk);
            Vector3 ak = jk.axis.normalized;
            float fk = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(dk.x, dk.y, dk.z), ak), dk.w) * Mathf.Rad2Deg;
            if (fk > 180f) fk -= 360f;

            Quaternion dl = legT.localRotation * Quaternion.Inverse(rl);
            Vector3 al = jl.axis.normalized;
            float fl = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(dl.x, dl.y, dl.z), al), dl.w) * Mathf.Rad2Deg;
            if (fl > 180f) fl -= 360f;

            Vector3 d = footT.position - f0;
            Line($"{label,-28} | {fk,12:F1} | {fl,11:F1} | {d.z * 100,9:F1} | {d.y * 100,9:F1}");
        }

        Line("");
        Line("=== КАК ЧИТАТЬ ===");
        Line("  'факт колена' должен быть близок к поданному углу.");
        Line("  Если подали -50, а факт -5 — шарнир НЕ ОТРАБАТЫВАЕТ.");
        Line("  'стопа Z' показывает, вынеслась ли стопа вперёд (см).");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}