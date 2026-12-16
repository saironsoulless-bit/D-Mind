using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТАДИЯ 16 — РАБОТА С НЕЙРОСЕТЬЮ.
///
/// Разделение по просьбе заказчика:
///   • Stage 15 — чистый РЭГДОЛЛ: падает, физика, никакой сети.
///   • Stage 16 — НЕЙРОСЕТЬ: спинной мозг, мышцы, осязание, обучение.
///
/// Сцена 16 получается из 15 (та же геометрия и коллайдеры), но:
///   • RoxySpinalCord и RoxySkin гарантированно на месте,
///   • RoxyDriver связан с ними,
///   • демо-режим 16 показывает СТОЙКУ (сеть включена).
///
/// Плеер: C:\SAIRON\Roxy\Stage16_Neural\RoxyNeural16.exe
/// </summary>
public static class RoxyStage16
{
    const string SrcScene = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string DstScene = "Assets/Scenes/Stage16_Neural.unity";
    const string OutDir = @"C:\SAIRON\Roxy\Stage16_Neural";
    const string ExeName = "RoxyNeural16.exe";
    const string ReportPath = @"C:\SAIRON\Roxy\Docs\stage16_build.log";

    static readonly StringBuilder Log = new StringBuilder();
    static void L(string s) { Log.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Собрать стадию 16 — нейросеть")]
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
        L($"# СТАДИЯ 16 — НЕЙРОСЕТЬ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        if (!File.Exists(SrcScene))
        {
            Debug.LogError($"[S16] нет исходной сцены {SrcScene}");
            return 1;
        }

        var scene = EditorSceneManager.OpenScene(SrcScene, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Debug.LogError("[S16] ROXY_MASTER не найден"); return 1; }

        // ---- компоненты нейросети ----
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var balance = root.GetComponent<RoxyBalance>();
        if (rig == null || mus == null || balance == null)
        {
            Debug.LogError("[S16] нет RagdollRig / RoxyMuscles / RoxyBalance — сначала собери стадию 15");
            return 1;
        }

        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();

        var cord = root.GetComponent<RoxySpinalCord>();
        if (cord == null) cord = root.AddComponent<RoxySpinalCord>();

        var driver = root.GetComponent<RoxyDriver>();
        if (driver == null) driver = root.AddComponent<RoxyDriver>();

        rig.EnsureInit(); mus.EnsureInit(); balance.EnsureInit();
        skin.rig = rig; skin.EnsureInit();

        cord.rig = rig;
        cord.muscles = mus;
        cord.body = balance;
        cord.skin = skin;

        // 12 СУСТАВОВ = 66 СЕНСОРОВ = 36 ВЫХОДОВ.
        //
        // ЗАМЕР: сборка давала «сенсоров: 58 -> 32 -> 24», потому что
        // брался ДЕФОЛТ из RoxySpinalCord — 8 суставов. А обученный мозг
        // имеет 66 входов и 36 выходов (12 суставов).
        // При несовпадении размерности EnsureInit создаёт СЛУЧАЙНЫЙ мозг,
        // и кукла падает мгновенно — ровно то, что видел заказчик.
        //
        // 25 + 12*2 + 17(кожа) = 66 сенсоров, 12*3 = 36 выходов.
        cord.motorJoints = new[] {
            "Left leg", "Right leg",
            "Left Knee", "Right Knee",
            "Left Foot", "Right Foot",
            "Spine", "Chest",
            "Left Shoulder", "Right Shoulder",
            "Neck", "Head",
        };
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";

        cord.EnsureInit();

        driver.cord = cord;
        driver.balance = balance;

        L($"[S16] сенсоров: {cord.SensorCount} -> {cord.hiddenNeurons} -> {cord.MotorCount}");
        L($"[S16] мышц: {mus.Count}");
        L($"[S16] драйвер: cord={driver.cord != null} balance={driver.balance != null}");
        L($"[S16] мозг: {cord.brainPath} ({(File.Exists(cord.brainPath) ? "есть" : "нет")})");

        // ---- демо-режим 16: стойка с сетью ----
        var demo = root.GetComponent<RoxyStage16Demo>();
        if (demo == null) demo = root.AddComponent<RoxyStage16Demo>();
        demo.rig = rig;
        demo.cord = cord;
        demo.muscles = mus;
        demo.balance = balance;

        // ---- сохранить как отдельную сцену ----
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, DstScene);
        AssetDatabase.Refresh();
        L($"[S16] сцена сохранена: {DstScene}");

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
        L($"[S16] сборка: {rep.summary.result}, {rep.summary.totalSize / (1024 * 1024)} МБ");
        File.WriteAllText(ReportPath, Log.ToString());

        return rep.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1;
    }
}