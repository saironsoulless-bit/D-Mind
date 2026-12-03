using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// ЭТАП 2: сборка сцены сравнения двух тел Roxy в T-позе + Windows-плеер.
///
/// Запуск:
///   Unity.exe -batchmode -quit -projectPath C:\SAIRON\Unity\RoxyProject ^
///             -executeMethod RoxyStage02.Build -logFile -
/// </summary>
public static class RoxyStage02
{
    public const string SceneDir = "Assets/Scenes";
    public const string ScenePath = SceneDir + "/Stage02_TposeCompare.unity";
    public const string FbxPath = "Assets/Roxy/Model/T-Pose.fbx";
    public const string GlbPath = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    public const string OutputDir = @"C:\SAIRON\Roxy\Stage02_Animation_Player";
    public const string ExeName = "RoxyCompare.exe";

    [MenuItem("Roxy/2. Собрать этап 2 (сравнение T-поз)")]
    public static void Build()
    {
        int code = BuildInternal();
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static int BuildInternal()
    {
        // --- импорт ассетов ---
        AssetDatabase.Refresh();
        ConfigureImporters();

        // --- сцена ---
        Directory.CreateDirectory(SceneDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // свет
        var lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.15f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

        // земля
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(30f, 0.2f, 30f);
        ground.transform.position = new Vector3(0f, -0.1f, 0f);
        var gm = new Material(Shader.Find("Standard"));
        gm.color = new Color(0.20f, 0.22f, 0.26f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = gm;

        // камера
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.08f, 0.10f);
        cam.fieldOfView = 45f;
        camGo.transform.position = new Vector3(0f, 1.1f, -4.2f);
        camGo.transform.LookAt(new Vector3(0f, 0.9f, 0f));
        camGo.AddComponent<AudioListener>();

        // --- две модели ---
        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);

        GameObject fbxInst = null, glbInst = null;
        if (fbxPrefab != null)
        {
            fbxInst = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
            fbxInst.name = "FBX_Body";
            fbxInst.transform.position = new Vector3(-0.8f, 0f, 0f);
            fbxInst.transform.rotation = Quaternion.identity;
        }
        else Debug.LogError($"[Stage02] не найден {FbxPath}");

        if (glbPrefab != null)
        {
            glbInst = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
            glbInst.name = "GLB_Body";
            glbInst.transform.position = new Vector3(0.8f, 0f, 0f);
            glbInst.transform.rotation = Quaternion.identity;
        }
        else Debug.LogError($"[Stage02] не найден {GlbPath}");

        // контроллер сравнения
        var ctrl = new GameObject("TposeCompare");
        var cmp = ctrl.AddComponent<TposeCompare>();
        cmp.fbxBody = fbxInst;
        cmp.glbBody = glbInst;
        cmp.cam = cam;
        cmp.targetHeight = 1.75f;

        // маркеры подписей
        CreateLabel("FBX (наш скелет, 99 костей)", new Vector3(-0.8f, 2.05f, 0f));
        CreateLabel("GLB (игра, 137 костей)", new Vector3(0.8f, 2.05f, 0f));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();

        // --- сборка плеера ---
        Directory.CreateDirectory(OutputDir);
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.Combine(OutputDir, ExeName),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };

        var report = BuildPipeline.BuildPlayer(options);
        var s = report.summary;
        Debug.Log($"[Stage02] result={s.result} size={s.totalSize / (1024 * 1024)}MB " +
                  $"errors={s.totalErrors} output={s.outputPath}");

        return s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1;
    }

    static void CreateLabel(string text, Vector3 pos)
    {
        var go = new GameObject("Label_" + text.Split(' ')[0]);
        go.transform.position = pos;
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 48;
        tm.characterSize = 0.02f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;
        go.transform.rotation = Quaternion.identity;
    }

    static void ConfigureImporters()
    {
        // FBX
        var fbxImp = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (fbxImp != null)
        {
            fbxImp.importAnimation = false;
            fbxImp.animationType = ModelImporterAnimationType.Generic;
            fbxImp.importBlendShapes = true;
            fbxImp.importNormals = ModelImporterNormals.Import;
            fbxImp.SaveAndReimport();
            Debug.Log("[Stage02] FBX импортер настроен");
        }

        // GLB: критические настройки
        var glbImp = AssetImporter.GetAtPath(GlbPath) as ModelImporter;
        if (glbImp != null)
        {
            glbImp.animationType = ModelImporterAnimationType.Generic;
            glbImp.importAnimation = true;
            glbImp.animationCompression = ModelImporterAnimationCompression.Off;
            glbImp.importBlendShapes = true;
            glbImp.importNormals = ModelImporterNormals.Import;
            glbImp.importTangents = ModelImporterTangents.CalculateMikk;
            // глобальный масштаб: glTF в метрах
            glbImp.globalScale = 1f;
            glbImp.useFileScale = true;
            glbImp.SaveAndReimport();
            Debug.Log("[Stage02] GLB импортер настроен (Generic, без компрессии)");
        }
    }
}
