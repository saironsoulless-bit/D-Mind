using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТАДИЯ 17 — ПЕРЕДВИЖЕНИЯ.
///
/// Заказчик: «собери быстренький плеер, не ложи в ту же папку,
/// пусть будет следующая стадия — передвижения. Хочу глянуть,
/// что именно она делает ногами».
///
/// Отличие от 16: демо-режим показывает ХОДЬБУ (фаза походки подаётся
/// в сеть), а на экране — телеметрия по суставам, чтобы было видно,
/// какие ноги реально двигаются и насколько.
///
/// Плеер: C:\SAIRON\Roxy\Stage17_Motion\RoxyMotion17.exe
/// </summary>
public static class RoxyStage17
{
    const string SrcScene = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string DstScene = "Assets/Scenes/Stage17_Motion.unity";
    const string OutDir = @"C:\SAIRON\Roxy\Stage17_Motion";
    const string ExeName = "RoxyMotion17.exe";
    const string ReportPath = @"C:\SAIRON\Roxy\Docs\stage17_build.log";

    static readonly StringBuilder Log = new StringBuilder();
    static void L(string s) { Log.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Собрать стадию 17 — передвижения")]
    public static void Build()
    {
        int c = BuildInternal(true);
        if (Application.isBatchMode) EditorApplication.Exit(c);
    }

    public static void BuildSceneOnly()
    {
        int c = BuildInternal(false);
        if (Application.isBatchMode) EditorApplication.Exit(c);
    }

    public static int BuildInternal(bool buildPlayer)
    {
        Log.Clear();
        L($"# СТАДИЯ 17 — ПЕРЕДВИЖЕНИЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        if (!File.Exists(SrcScene))
        {
            Debug.LogError($"[S17] нет исходной сцены {SrcScene}");
            return 1;
        }

        var scene = EditorSceneManager.OpenScene(SrcScene, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Debug.LogError("[S17] ROXY_MASTER не найден"); return 1; }

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var balance = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>();
        if (cord == null) cord = root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); balance.EnsureInit();
        skin.rig = rig; skin.EnsureInit();

        cord.rig = rig; cord.muscles = mus; cord.body = balance; cord.skin = skin;
        cord.motorJoints = new[]
        {
            "Left leg", "Right leg", "Left Knee", "Right Knee",
            "Left Foot", "Right Foot", "Spine", "Chest",
            "Left Shoulder", "Right Shoulder",
            // ШЕЯ И ГОЛОВА В КОНТРОЛЕ — заказчик: «её верхняя часть тела
            // расслаблена и болтается, дай ей спину и шею в контроль».
            "Neck", "Head",
        };
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_trained.json";
        cord.EnsureInit();

        // ДРАЙВЕР ОТКЛЮЧЁН — ДЕМО САМО ВЕДЁТ ФИЗИКУ.
        //
        // ЗАМЕР (плеер 17): колено 129.8° — полный изгиб, таз 23%, падение
        // за 1 секунду. Причина: И RoxyDriver, И RoxyStage17Demo вызывали
        // cord.Think() + Physics.Simulate() — физика проходила ДВАЖДЫ
        // за кадр. У драйвера защита есть, но она проверяет только
        // Application.isBatchMode, а в плеере это false.
        //
        // Демо стадии 17 ведёт физику само (с телеметрией), поэтому драйвер
        // здесь лишний. Если он уже стоит в сцене — выключаем.
        var driver = root.GetComponent<RoxyDriver>();
        if (driver != null)
        {
            driver.enabled = false;
            L("[S17] RoxyDriver выключен (демо ведёт физику само)");
        }

        L($"[S17] сенсоров: {cord.SensorCount} -> {cord.hiddenNeurons} -> {cord.MotorCount}");
        L($"[S17] мышц: {mus.Count}");
        L($"[S17] мозг: {cord.brainPath} ({(File.Exists(cord.brainPath) ? "есть" : "нет")})");

        // ---- демо-режим 17: ХОДЬБА с телеметрией ----
        var demo = root.GetComponent<RoxyStage17Demo>();
        if (demo == null) demo = root.AddComponent<RoxyStage17Demo>();
        demo.rig = rig;
        demo.cord = cord;
        demo.muscles = mus;
        demo.balance = balance;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, DstScene);
        AssetDatabase.Refresh();
        L($"[S17] сцена сохранена: {DstScene}");

        Directory.CreateDirectory("C:/SAIRON/Roxy/Docs");
        File.WriteAllText(ReportPath, Log.ToString());

        if (!buildPlayer) return 0;

        Directory.CreateDirectory(OutDir);
        var opt = new BuildPlayerOptions
        {
            scenes = new[] { DstScene },
            locationPathName = Path.Combine(OutDir, ExeName),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };
        var rep = BuildPipeline.BuildPlayer(opt);
        L($"[S17] сборка: {rep.summary.result}, {rep.summary.totalSize / (1024 * 1024)} МБ");
        File.WriteAllText(ReportPath, Log.ToString());

        return rep.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1;
    }
}