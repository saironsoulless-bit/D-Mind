// BuildStandalone.cs (Editor) — собирает Windows standalone-билд для ML-Agents.
// Запуск: Unity -batchmode -nographics -projectPath ... -executeMethod BuildStandalone.Build -quit
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

public class BuildStandalone
{
    public static void Build()
    {
        // Приоритет: RagdollScene (расслабленное тело) → RoxyScene → GltfScene
        string physScene = "Assets/Roxy/RagdollScene.unity";
        if (!File.Exists(physScene)) physScene = "Assets/Roxy/RoxyScene.unity";
        EditorSceneManager.OpenScene(physScene, OpenSceneMode.Single);

        string[] scenes = { physScene };
        string dir = @"D:\Mind\RoxanneUnity\Builds\Windows";
        Directory.CreateDirectory(dir);

        // MONO backend: Burst AOT (IL2CPP) падает с UnauthorizedAccessException в этой
        // среде. Для обучения ML-Agents IL2CPP не нужен — PPO считается в Python.
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Standalone, ManagedStrippingLevel.Disabled);

        var opts = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(dir, "RoxyStand.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(opts);
        if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            Debug.Log($"BuildStandalone: OK -> {opts.locationPathName}");
            EditorApplication.Exit(0);
        }
        else
        {
            Debug.LogError($"BuildStandalone: FAIL {report.summary.result}");
            EditorApplication.Exit(1);
        }
    }
}