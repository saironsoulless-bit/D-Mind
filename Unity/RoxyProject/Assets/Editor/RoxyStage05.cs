using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЭТАП 5 — Сконвертированный FBX: родные текстуры, 137 костей, 122 анимации.
///
/// FBX собран ИЗ GLB (та же UV-развёртка), поэтому текстуры встают 1:1.
/// Скелет остаётся полноценным (глаза, челюсть, пальцы, хвост, уши).
/// Анимации играются родные, без ретаргета.
/// </summary>
public static class RoxyStage05
{
    public const string SceneDir = "Assets/Scenes";
    public const string ScenePath = SceneDir + "/Stage05_Converted.unity";
    public const string FbxPath = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    public const string OutputDir = @"C:\SAIRON\Roxy\Stage05_Converted";
    public const string ExeName = "RoxyConverted.exe";

    [MenuItem("Roxy/5. Собрать этап 5 (сконвертированный FBX)")]
    public static void Build()
    {
        int code = BuildInternal();
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static int BuildInternal()
    {
        AssetDatabase.Refresh();

        // импортер: Generic, все анимации, без компрессии
        var imp = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (imp != null)
        {
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.importAnimation = true;
            imp.animationCompression = ModelImporterAnimationCompression.Off;
            imp.importBlendShapes = true;
            imp.SaveAndReimport();
            Debug.Log("[Stage05] импортер настроен");
        }

        var clips = AssetDatabase.LoadAllAssetsAtPath(FbxPath)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview") && !c.name.ToLowerInvariant().Contains("_add"))
            .OrderBy(c => c.name).ToList();
        Debug.Log($"[Stage05] клипов: {clips.Count}");

        Directory.CreateDirectory(SceneDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // свет
        var lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.35f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

        // земля
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(20f, 0.2f, 20f);
        ground.transform.position = new Vector3(0f, -0.1f, 0f);
        ground.GetComponent<MeshRenderer>().sharedMaterial =
            new Material(Shader.Find("Standard")) { color = new Color(0.20f, 0.22f, 0.26f) };

        // камера
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.08f, 0.10f);
        cam.fieldOfView = 42f;
        camGo.transform.position = new Vector3(0.2f, 1.0f, -4.0f);
        camGo.transform.LookAt(new Vector3(0f, 0.9f, 0f));
        camGo.AddComponent<AudioListener>();

        // модель
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        GameObject model = null;
        Animator anim = null;
        if (prefab != null)
        {
            model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.name = "ROXY_CONVERTED";
            model.transform.position = Vector3.zero;
            model.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            NormalizeToHeight(model, 1.75f);

            anim = model.GetComponentInChildren<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();

            var ctrlPath = "Assets/Roxy/CONVERTED_Animator.controller";
            var ctrl = BuildController(ctrlPath, clips);
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        else Debug.LogError("[Stage05] FBX не найден");

        // пол: держим ступни на земле
        if (model != null)
        {
            var gl = model.AddComponent<GroundLock>();
            gl.modelRoot = model.transform;
            gl.floorY = 0f;
            gl.responsiveness = 0.5f;
        }

        // проигрыватель
        var root = new GameObject("Player");
        var player = root.AddComponent<ConvertedPlayer>();
        player.model = model;
        player.animator = anim;
        player.clips = clips;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();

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
        Debug.Log($"[Stage05] result={s.result} size={s.totalSize / (1024 * 1024)}MB " +
                  $"errors={s.totalErrors} output={s.outputPath}");
        return s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1;
    }

    static AnimatorController BuildController(string path, List<AnimationClip> clips)
    {
        AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ctrl.layers[0].stateMachine;
        foreach (var st in sm.states) Object.DestroyImmediate(st.state, true);

        AnimatorState first = null;
        foreach (var c in clips)
        {
            var st = sm.AddState(c.name);
            st.motion = c;
            st.writeDefaultValues = false;
            if (first == null) first = st;
        }
        if (first != null) sm.defaultState = first;
        AssetDatabase.SaveAssets();
        Debug.Log($"[Stage05] controller: {clips.Count} стейтов");
        return ctrl;
    }

    static void NormalizeToHeight(GameObject go, float targetH)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        if (b.size.y < 1e-4f) return;

        go.transform.localScale *= targetH / b.size.y;
        Physics.SyncTransforms();

        rs = go.GetComponentsInChildren<Renderer>();
        b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0f, -b.min.y, 0f);
        Physics.SyncTransforms();
    }
}
