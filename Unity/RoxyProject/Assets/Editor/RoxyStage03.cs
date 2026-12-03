using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЭТАП 3: единый мастер-скелет со всеми игровыми костями,
/// на котором играются и людские (FBX), и игровые (GLB) анимации.
///
/// Запуск:
///   Unity.exe -batchmode -quit -projectPath C:\SAIRON\Unity\RoxyProject ^
///             -executeMethod RoxyStage03.Build -logFile -
/// </summary>
public static class RoxyStage03
{
    public const string SceneDir = "Assets/Scenes";
    public const string ScenePath = SceneDir + "/Stage03_AnimPlayer.unity";
    public const string GlbPath = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    public const string FbxBodyPath = "Assets/Roxy/Model/T-Pose.fbx";
    public const string FbxAnimDir = "Assets/Roxy/Animations/FBX";
    public const string OutputDir = @"C:\SAIRON\Roxy\Stage03_Anim_Player";
    public const string ExeName = "RoxyAnimPlayer.exe";

    [MenuItem("Roxy/3. Собрать этап 3 (плеер анимаций)")]
    public static void Build()
    {
        int code = BuildInternal();
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static int BuildInternal()
    {
        AssetDatabase.Refresh();
        ConfigureImporters();

        // ---------- сбор клипов ----------
        var allGame = LoadGameClips();
        RuntimeAnimatorController gameCtrl = null;
        var humanClips = LoadHumanClips();

        // аддитивные клипы без базовой позы выглядят перевёрнутыми — отбрасываем
        var gameClips = RoxyAnimPlayer.FilterPlayable(allGame);

        Debug.Log($"[Stage03] игровых клипов: {allGame.Count} " +
                  $"(играбельных {gameClips.Count}, отброшено аддитивных {allGame.Count - gameClips.Count})");
        Debug.Log($"[Stage03] людских клипов: {humanClips.Count}");
        foreach (var c in gameClips.Take(5)) Debug.Log($"    game: {c.name}");
        foreach (var c in humanClips) Debug.Log($"    human: {c.name}");

        if (gameClips.Count == 0) Debug.LogError("[Stage03] НЕ НАЙДЕНЫ игровые клипы");
        if (humanClips.Count == 0) Debug.LogError("[Stage03] НЕ НАЙДЕНЫ людские клипы");

        // ---------- сцена ----------
        Directory.CreateDirectory(SceneDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // свет
        var lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

        // земля
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(20f, 0.2f, 20f);
        ground.transform.position = new Vector3(0f, -0.1f, 0f);
        var gm = new Material(Shader.Find("Standard")) { color = new Color(0.18f, 0.20f, 0.24f) };
        ground.GetComponent<MeshRenderer>().sharedMaterial = gm;

        // камера
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.06f, 0.07f, 0.09f);
        cam.fieldOfView = 42f;
        camGo.transform.position = new Vector3(0f, 1.25f, -3.2f);
        camGo.transform.LookAt(new Vector3(0f, 0.95f, 0f));
        camGo.AddComponent<AudioListener>();

        // ---------- мастер-скелет (GLB) ----------
        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
        GameObject master = null;
        if (glbPrefab != null)
        {
            master = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
            master.name = "MASTER_GLB_137bones";
            master.transform.position = Vector3.zero;
            master.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            // glTF в сантиметрах -> приводим к метрам
            master.transform.localScale = Vector3.one * 0.01f;
            NormalizeToHeight(master, 1.75f);

            var anim = master.GetComponentInChildren<Animator>();
            if (anim == null) anim = master.AddComponent<Animator>();
            var controllerPath = "Assets/Roxy/MASTER_GameAnimator.controller";
            gameCtrl = BuildAnimatorController(controllerPath, gameClips);
            anim.runtimeAnimatorController = gameCtrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        else Debug.LogError("[Stage03] не найден GLB");

        // ---------- скрытый FBX-риг для людских клипов ----------
        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxBodyPath);
        GameObject humanSource = null;
        RuntimeAnimatorController humanCtrl = null;
        if (fbxPrefab != null)
        {
            humanSource = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
            humanSource.name = "HUMAN_SOURCE_FBX";
            humanSource.transform.position = new Vector3(0f, -50f, 0f); // вне кадра
            humanSource.transform.rotation = Quaternion.identity;

            foreach (var r in humanSource.GetComponentsInChildren<Renderer>())
                r.enabled = false;

            var hanim = humanSource.GetComponentInChildren<Animator>();
            if (hanim == null) hanim = humanSource.AddComponent<Animator>();
            var humanCtrlPath = "Assets/Roxy/HUMAN_FbxAnimator.controller";
            humanCtrl = BuildAnimatorController(humanCtrlPath, humanClips);
            hanim.runtimeAnimatorController = humanCtrl;
            hanim.applyRootMotion = false;
            hanim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            hanim.enabled = false;
        }
        else Debug.LogError("[Stage03] не найден FBX");

        // ---------- сравнение: FBX-тело в T-позе рядом ----------
        GameObject compareBody = null;
        if (fbxPrefab != null)
        {
            compareBody = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
            compareBody.name = "COMPARE_FBX_Tpose";
            compareBody.transform.position = new Vector3(0.85f, 0f, 0f);
            compareBody.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            NormalizeToHeight(compareBody, 1.75f);
            compareBody.SetActive(false);
        }

        // ---------- контроллер ----------
        var root = new GameObject("RoxyAnimPlayer");
        var player = root.AddComponent<RoxyAnimPlayer>();
        player.masterRig = master;
        player.masterAnimator = master != null ? master.GetComponentInChildren<Animator>() : null;
        player.gameController = gameCtrl;
        player.humanSourceRig = humanSource;
        player.humanAnimator = humanSource != null ? humanSource.GetComponentInChildren<Animator>() : null;
        player.humanController = humanCtrl;
        player.compareFbxBody = compareBody;
        player.humanClips = humanClips;
        player.gameClips = gameClips;

        var rt = root.AddComponent<RetargetAnimator>();
        rt.sourceRig = humanSource;
        rt.targetRig = master;
        rt.enabledRetarget = false;
        player.retarget = rt;

        // привязка к полу: игровые клипы смещают корень по высоте
        if (master != null)
        {
            var gl = master.AddComponent<GroundLock>();
            gl.modelRoot = master.transform;
            gl.floorY = 0f;
            gl.responsiveness = 0.35f;
            gl.maxDeltaPerFrame = 0.2f;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();

        // ---------- сборка ----------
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
        Debug.Log($"[Stage03] result={s.result} size={s.totalSize / (1024 * 1024)}MB " +
                  $"errors={s.totalErrors} output={s.outputPath}");
        return s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1;
    }

    // ---------- клипы ----------

    static List<AnimationClip> LoadGameClips()
    {
        var list = new List<AnimationClip>();
        foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(GlbPath))
        {
            if (obj is AnimationClip clip && !clip.name.StartsWith("__preview"))
                list.Add(clip);
        }
        return list.OrderBy(c => c.name).ToList();
    }

    static List<AnimationClip> LoadHumanClips()
    {
        var list = new List<AnimationClip>();
        var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { FbxAnimDir });
        foreach (var g in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(g);
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview"))
                {
                    if (!list.Any(c => c.name == clip.name)) list.Add(clip);
                }
            }
        }

        // ДИАГНОСТИКА: какие пути биндингов ожидает клип
        foreach (var clip in list)
        {
            var bindings = AnimationUtility.GetCurveBindings(clip);
            Debug.Log($"[Stage03] клип '{clip.name}': кривых={bindings.Length} len={clip.length:F2}");
            int shown = 0;
            var paths = new HashSet<string>();
            foreach (var b in bindings) paths.Add(b.path);
            foreach (var p in paths)
            {
                if (shown++ >= 8) break;
                Debug.Log($"[Stage03]     path: '{p}'");
            }
            Debug.Log($"[Stage03]     уникальных путей: {paths.Count}");
        }

        return list.OrderBy(c => c.name).ToList();
    }

    static AnimatorController BuildAnimatorController(string path, List<AnimationClip> clips)
    {
        AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ctrl.layers[0].stateMachine;

        // убираем дефолтный стейт
        foreach (var st in sm.states) Object.DestroyImmediate(st.state, true);

        AnimatorState first = null;
        foreach (var clip in clips)
        {
            var st = sm.AddState(clip.name);
            st.motion = clip;
            st.writeDefaultValues = false;
            if (first == null) first = st;
        }
        if (first != null) sm.defaultState = first;

        AssetDatabase.SaveAssets();
        Debug.Log($"[Stage03] AnimatorController: {clips.Count} стейтов -> {path}");
        return ctrl;
    }

    // ---------- импортеры ----------

    static void ConfigureImporters()
    {
        // FBX-тело: без анимации, Generic
        var fbxImp = AssetImporter.GetAtPath(FbxBodyPath) as ModelImporter;
        if (fbxImp != null)
        {
            fbxImp.importAnimation = false;
            fbxImp.animationType = ModelImporterAnimationType.Generic;
            fbxImp.importBlendShapes = true;
            fbxImp.SaveAndReimport();
        }

        // GLB: с анимацией, Generic, без компрессии
        var glbImp = AssetImporter.GetAtPath(GlbPath) as ModelImporter;
        if (glbImp != null)
        {
            glbImp.animationType = ModelImporterAnimationType.Generic;
            glbImp.importAnimation = true;
            glbImp.animationCompression = ModelImporterAnimationCompression.Off;
            glbImp.importBlendShapes = true;
            glbImp.SaveAndReimport();
            Debug.Log("[Stage03] GLB импортер настроен");
        }
        else
        {
            Debug.LogWarning("[Stage03] GLB не ModelImporter (glTFast ScriptedImporter)");
        }

        // FBX-анимации: импортировать клипы, Generic
        var guids = AssetDatabase.FindAssets("t:Model", new[] { FbxAnimDir });
        foreach (var g in guids)
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            var imp = AssetImporter.GetAtPath(p) as ModelImporter;
            if (imp == null) continue;
            imp.importAnimation = true;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.animationCompression = ModelImporterAnimationCompression.Off;
            imp.SaveAndReimport();
        }
        Debug.Log($"[Stage03] FBX-анимаций настроено: {guids.Length}");
    }

    static void NormalizeToHeight(GameObject go, float targetH)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

        float h = b.size.y;
        if (h < 1e-4f) return;

        go.transform.localScale *= targetH / h;
        Physics.SyncTransforms();

        renderers = go.GetComponentsInChildren<Renderer>();
        b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        go.transform.position += new Vector3(0f, -b.min.y, 0f);
        Physics.SyncTransforms();
    }
}
