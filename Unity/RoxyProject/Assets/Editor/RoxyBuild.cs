using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Полностью автоматическая сборка этапа 1:
///   1. создаёт сцену Assets/Scenes/Stage01_PhysicsProbe.unity
///   2. собирает Windows x64 плеер
///   3. кладёт его в C:\SAIRON\Roxy\Stage01_Physics_Player\RoxyPlayer.exe
///
/// Запуск без открытия редактора:
///   Unity.exe -batchmode -quit -projectPath C:\SAIRON\Unity\RoxyProject ^
///             -executeMethod RoxyBuild.BuildStage01 -logFile -
/// </summary>
public static class RoxyBuild
{
    public const string SceneDir = "Assets/Scenes";
    public const string ScenePath = SceneDir + "/Stage01_PhysicsProbe.unity";
    public const string OutputDir = @"C:\SAIRON\Roxy\Stage01_Physics_Player";
    public const string ExeName = "RoxyPlayer.exe";

    [MenuItem("Roxy/1. Собрать этап 1 (физика)")]
    public static void BuildStage01()
    {
        CreateScene();

        Directory.CreateDirectory(OutputDir);

        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.Combine(OutputDir, ExeName),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;

        Debug.Log($"[RoxyBuild] result={summary.result} " +
                  $"size={summary.totalSize / (1024 * 1024)}MB " +
                  $"errors={summary.totalErrors} " +
                  $"output={summary.outputPath}");

        if (summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }

        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    [MenuItem("Roxy/Создать сцену этапа 1")]
    public static void CreateScene()
    {
        Directory.CreateDirectory(SceneDir);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var root = new GameObject("PhysicsProbe");
        root.AddComponent<PhysicsProbeScene>();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);

        AssetDatabase.Refresh();
        Debug.Log($"[RoxyBuild] сцена сохранена: {ScenePath}");
    }

    [MenuItem("Roxy/Открыть сцену этапа 1")]
    public static void OpenScene()
    {
        if (File.Exists(ScenePath))
            EditorSceneManager.OpenScene(ScenePath);
        else
            CreateScene();
    }
}