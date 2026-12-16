using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЭТАП 4: людской FBX — мастер-скелет. На него портируются все кости GLB
/// и переносятся волчьи анимации, с замером в мировых координатах.
///
/// Запуск:
///   Unity.exe -batchmode -quit -projectPath C:\SAIRON\Unity\RoxyProject ^
///             -executeMethod RoxyStage04.Build -logFile -
/// </summary>
public static class RoxyStage04
{
    public const string SceneDir = "Assets/Scenes";
    public const string ScenePath = SceneDir + "/Stage04_FbxMaster.unity";
    public const string GlbPath = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    public const string FbxBodyPath = "Assets/Roxy/Model/T-Pose.fbx";
    public const string FbxAnimDir = "Assets/Roxy/Animations/FBX";
    public const string OutputDir = @"C:\SAIRON\Roxy\Stage04_FBX_Master";
    public const string ExeName = "RoxyFbxMaster.exe";

    [MenuItem("Roxy/4. Собрать этап 4 (FBX-мастер)")]
    public static void Build()
    {
        int code = BuildInternal();
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static int BuildInternal()
    {
        AssetDatabase.Refresh();
        ConfigureImporters();

        var wolfClips = LoadClips(GlbPath).Where(c => !c.name.ToLowerInvariant().Contains("_add")).ToList();
        var humanClips = LoadFbxClips();

        Debug.Log($"[Stage04] волчьих клипов: {wolfClips.Count}, людских: {humanClips.Count}");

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
        ground.GetComponent<MeshRenderer>().sharedMaterial =
            new Material(Shader.Find("Standard")) { color = new Color(0.18f, 0.20f, 0.24f) };

        // камера
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.06f, 0.07f, 0.09f);
        cam.fieldOfView = 42f;
        camGo.transform.position = new Vector3(0.2f, 1.0f, -4.0f);
        camGo.transform.LookAt(new Vector3(0f, 0.9f, 0f));
        camGo.AddComponent<AudioListener>();

        // ---------- MASTER: FBX ----------
        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxBodyPath);
        GameObject master = null;
        Animator masterAnim = null;
        RuntimeAnimatorController humanCtrl = null;
        if (fbxPrefab != null)
        {
            master = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
            master.name = "MASTER_FBX";
            master.transform.position = Vector3.zero;
            master.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            NormalizeToHeight(master, 1.75f);

            masterAnim = master.GetComponentInChildren<Animator>();
            if (masterAnim == null) masterAnim = master.AddComponent<Animator>();
            humanCtrl = BuildController("Assets/Roxy/HUMAN_Stage04.controller", humanClips);
            masterAnim.runtimeAnimatorController = humanCtrl;
            masterAnim.applyRootMotion = false;
            masterAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            masterAnim.enabled = false;
        }
        else Debug.LogError("[Stage04] не найден FBX");

        // ---------- SOURCE: GLB ----------
        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
        GameObject glbSource = null;
        Animator glbAnim = null;
        RuntimeAnimatorController wolfCtrl = null;
        if (glbPrefab != null)
        {
            glbSource = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
            glbSource.name = "SOURCE_GLB";
            glbSource.transform.position = Vector3.zero;
            glbSource.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            glbSource.transform.localScale = Vector3.one * 0.01f;
            NormalizeToHeight(glbSource, 1.75f);

            foreach (var r in glbSource.GetComponentsInChildren<Renderer>())
                r.enabled = false;

            glbAnim = glbSource.GetComponentInChildren<Animator>();
            if (glbAnim == null) glbAnim = glbSource.AddComponent<Animator>();
            wolfCtrl = BuildController("Assets/Roxy/WOLF_Stage04.controller", wolfClips);
            glbAnim.runtimeAnimatorController = wolfCtrl;
            glbAnim.applyRootMotion = false;
            glbAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            glbAnim.enabled = false;
        }
        else Debug.LogError("[Stage04] не найден GLB");

        // ---------- сравнение ----------
        GameObject compareBody = null;
        if (fbxPrefab != null)
        {
            compareBody = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
            compareBody.name = "COMPARE_FBX_Tpose";
            compareBody.transform.position = new Vector3(0.95f, 0f, 0f);
            compareBody.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            NormalizeToHeight(compareBody, 1.75f);
            compareBody.SetActive(false);
        }

        // ---------- контроллер ----------
        var root = new GameObject("Stage04Player");
        var player = root.AddComponent<RoxyStage04Player>();
        player.masterRig = master;
        player.masterAnimator = masterAnim;
        player.glbSourceRig = glbSource;
        player.glbAnimator = glbAnim;
        player.compareBody = compareBody;
        player.wolfClips = wolfClips;
        player.humanClips = humanClips;

        var rt = root.AddComponent<WorldRetarget>();
        rt.masterRig = master;
        rt.sourceRig = glbSource;
        rt.active = false;
        player.retarget = rt;

        var porter = root.AddComponent<BonePorter>();
        porter.masterRig = master;
        porter.sourceRig = glbSource;
        player.porter = porter;

        var texPorter = root.AddComponent<TexturePorter>();
        texPorter.masterRig = master;
        texPorter.sourceRig = glbSource;
        player.texturePorter = texPorter;

        var rebinder = root.AddComponent<MeshRebinder>();
        rebinder.masterRig = master;
        rebinder.sourceRig = glbSource;
        player.meshRebinder = rebinder;

        // держим ступни на полу: анимации опускают модель на 9 см
        if (master != null)
        {
            var gl = master.AddComponent<GroundLock>();
            gl.modelRoot = master.transform;
            gl.floorY = 0f;
            gl.responsiveness = 0.45f;
            gl.maxDeltaPerFrame = 0.3f;
        }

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
        Debug.Log($"[Stage04] result={s.result} size={s.totalSize / (1024 * 1024)}MB " +
                  $"errors={s.totalErrors} output={s.outputPath}");
        return s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1;
    }

    static List<AnimationClip> LoadClips(string path)
    {
        var list = new List<AnimationClip>();
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is AnimationClip c && !c.name.StartsWith("__preview")) list.Add(c);
        return list.OrderBy(c => c.name).ToList();
    }

    static List<AnimationClip> LoadFbxClips()
    {
        var list = new List<AnimationClip>();
        var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { FbxAnimDir });
        foreach (var g in guids)
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
                if (o is AnimationClip c && !c.name.StartsWith("__preview"))
                    if (!list.Any(x => x.name == c.name)) list.Add(c);
        }
        return list.OrderBy(c => c.name).ToList();
    }

    static AnimatorController BuildController(string path, List<AnimationClip> clips)
    {
        AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ctrl.layers[0].stateMachine;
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
        Debug.Log($"[Stage04] controller: {clips.Count} стейтов -> {path}");
        return ctrl;
    }

    static void ConfigureImporters()
    {
        var fbxImp = AssetImporter.GetAtPath(FbxBodyPath) as ModelImporter;
        if (fbxImp != null)
        {
            fbxImp.importAnimation = false;
            fbxImp.animationType = ModelImporterAnimationType.Generic;
            fbxImp.importBlendShapes = true;
            fbxImp.SaveAndReimport();
        }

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
