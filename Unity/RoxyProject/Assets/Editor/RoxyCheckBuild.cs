using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СБОРКА ОТДЕЛЬНОГО ЧЕК-ПЛЕЕРА.
///
/// Отдельный билд для проверки физики и нейросети, не мешает основной сборке.
/// Папка: C:\SAIRON\Roxy\Stage01_Physics_Player
///
/// Что показывает:
///   • состояние мышц (сила каждого привода)
///   • сенсоры сети (входы)
///   • выходы сети (углы и силы)
///   • осязание (давление на зоны стоп)
///   • замер высоты/ЦМ/наклона в реальном времени
/// </summary>
public static class RoxyCheckBuild
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutDir = "C:/SAIRON/Roxy/Stage01_Physics_Player";

    [MenuItem("Roxy/Собрать чек-плеер")]
    public static void Build()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        Line($"# СБОРКА ЧЕК-ПЛЕЕРА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("ROXY_MASTER не найден"); EditorApplication.Exit(1); return; }

        // добавить компонент диагностики в сцену
        var diag = root.GetComponent<RoxyCheckHud>();
        if (diag == null) diag = root.AddComponent<RoxyCheckHud>();

        var cord = root.GetComponent<RoxySpinalCord>();
        if (cord == null) cord = root.AddComponent<RoxySpinalCord>();

        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();

        diag.cord = cord;
        diag.skin = skin;
        diag.rig = root.GetComponent<RagdollRig>();
        diag.body = root.GetComponent<RoxyBalance>();
        diag.muscles = root.GetComponent<RoxyMuscles>();

        Line($"[CHECK] компоненты: cord={cord != null} skin={skin != null} " +
             $"rig={diag.rig != null} body={diag.body != null} muscles={diag.muscles != null}");

        // сохранить сцену
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();

        Directory.CreateDirectory(OutDir);

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = OutDir + "/RoxyPhysics.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(opts);
        var summary = report.summary;

        Line($"[CHECK] сборка: {summary.result}, " +
             $"{summary.totalSize / 1024 / 1024} МБ, ошибок {summary.totalErrors}");

        Directory.CreateDirectory("C:/SAIRON/Roxy/Docs");
        File.WriteAllText("C:/SAIRON/Roxy/Docs/check_build.log", R.ToString());

        EditorApplication.Exit(summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}