using System;
using Stopwatch = System.Diagnostics.Stopwatch;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРОФИЛИРОВАНИЕ ОЦЕНКИ: что занимает время в Evaluate().
/// </summary>
public static class RoxyTrainerProfile
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/trainer_profile.log";

    [MenuItem("Roxy/Профиль обучения")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        Line($"# ПРОФИЛЬ ОБУЧЕНИЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();
        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        const int N = 300;

        // --- только физика ---
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < N; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        sw.Stop();
        double tPhysics = sw.Elapsed.TotalMilliseconds / N;
        Line($"  физика:            {tPhysics:F2} мс/шаг");

        // --- физика + сенсоры баланса ---
        sw.Restart();
        for (int i = 0; i < N; i++)
        {
            body.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        sw.Stop();
        double tBalance = sw.Elapsed.TotalMilliseconds / N;
        Line($"  + сенсоры ЦМ:      {tBalance:F2} мс/шаг (дельта {tBalance - tPhysics:F2})");

        // --- физика + сенсоры + кожа ---
        sw.Restart();
        for (int i = 0; i < N; i++)
        {
            body.Step(1f / 60f);
            skin.Sense();
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        sw.Stop();
        double tSkin = sw.Elapsed.TotalMilliseconds / N;
        Line($"  + кожа:            {tSkin:F2} мс/шаг (дельта {tSkin - tBalance:F2})");

        Line("");
        Line($"  ИТОГО на 600 шагов: {tSkin * 600 / 1000:F2} с");
        Line($"  на 16000 оценок:    {tSkin * 600 * 16000 / 1000 / 3600:F1} часов");
        Line("");
        Line($"  доля кожи: {(tSkin - tBalance) / tSkin * 100:F0}%");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}