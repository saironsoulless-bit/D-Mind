using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТАДИЯ 8 — ЧИСТЫЙ UNITY HUMANOID.
///
/// Никакого ручного ретаргета. Идея:
///   • модель Roxy_Game_Textured.fbx переведена в Humanoid
///     (Unity сама замапила 38 человеческих костей на её нестандартные имена)
///   • все Mixamo-файлы тоже Humanoid
///   • значит ЛЮБОЙ клип играет на ЛЮБОМ из этих аватаров через
///     встроенный мышечный ретаргет Unity — без вывихов и перекосов
///
/// В контроллере: 122 волчьих клипа (свои) + 7 людских (Mixamo).
/// Оба набора — Humanoid, поэтому ложатся на один аватар.
/// </summary>
public static class RoxyStage08
{
    const string ModelFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string MixamoDir = "Assets/Roxy/Animations/FBX";

    const string SceneDir = "Assets/Scenes";
    const string ScenePath = SceneDir + "/Stage08_Humanoid.unity";
    const string CtrlPath = "Assets/Roxy/HUMANOID08.controller";

    const string OutputDir = @"C:\SAIRON\Roxy\Stage08_Humanoid";
    const string ExeName = "RoxyHumanoid.exe";

    const float TargetHeight = 1.75f;

    static readonly string[] MixamoFiles =
    {
        "T-Pose@Dwarf Idle.fbx",
        "T-Pose@Walking.fbx",
        "T-Pose@Fast Run.fbx",
        "T-Pose@Jumping.fbx",
        "T-Pose@runJump.fbx",
        "T-Pose@Left Turn.fbx",
        "T-Pose@Right Turn.fbx",
    };

    [MenuItem("Roxy/Собрать стадию 8 (Humanoid)")]
    public static void Build()
    {
        int code = BuildInternal();
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static int BuildInternal()
    {
        AssetDatabase.Refresh();

        // ---- 1. все Mixamo-файлы в Humanoid ----
        foreach (var f in MixamoFiles)
        {
            string p = Path.Combine(MixamoDir, f).Replace('\\', '/');
            var imp = AssetImporter.GetAtPath(p) as ModelImporter;
            if (imp == null) { Debug.LogWarning($"[Stage08] нет импортера: {p}"); continue; }
            if (imp.animationType != ModelImporterAnimationType.Human)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.SaveAndReimport();
                Debug.Log($"[Stage08] {f} → Humanoid");
            }
        }

        // ---- 2. модель в Humanoid ----
        var mImp = AssetImporter.GetAtPath(ModelFbx) as ModelImporter;
        if (mImp == null) { Debug.LogError("[Stage08] модель не ModelImporter"); return 1; }
        if (mImp.animationType != ModelImporterAnimationType.Human)
        {
            mImp.animationType = ModelImporterAnimationType.Human;
            mImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mImp.SaveAndReimport();
        }

                        // авто-аватар из импорта (собственный через AvatarBuilder ломал
        // воспроизведение: поза не менялась между клипами)
        var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelFbx).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
        {
            Debug.LogError("[Stage08] аватар модели невалиден");
            return 1;
        }
        Debug.Log($"[Stage08] аватар: {avatar.name} valid={avatar.isValid} human={avatar.isHuman}");

        // ---- 3. клипы ----
        var wolfClips = LoadWolfClips();
        var humanClips = LoadHumanClips();
        Debug.Log($"[Stage08] волчьих={wolfClips.Count}, людских={humanClips.Count}");

        ApplyLoops(wolfClips.Concat(humanClips));
        AssetDatabase.SaveAssets();

        // ---- 4. сцена ----
        Directory.CreateDirectory(SceneDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.15f;
        sun.color = new Color(1f, 0.97f, 0.92f);
        sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Floor";
        floor.transform.position = Vector3.zero;
        floor.transform.localScale = Vector3.one * 8f;
        var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")
                          ?? Shader.Find("Standard"));
        floorMat.color = new Color(0.20f, 0.22f, 0.25f);
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;

        // ---- модель ----
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.name = "ROXY_HUMANOID";
        model.transform.position = Vector3.zero;
        model.transform.rotation = Quaternion.identity;
        FitToHeight(model, TargetHeight);

        var animator = model.GetComponentInChildren<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();

        // КЛЮЧЕВОЕ: ставим Humanoid-аватар
        animator.avatar = avatar;

        var controller = BuildController(CtrlPath, wolfClips, humanClips);
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // ---- камера ----
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 50f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.11f, 0.12f, 0.15f);
        camGo.AddComponent<AudioListener>();

        var follow = camGo.AddComponent<FollowCamera>();
        follow.target = model.transform;
        follow.distance = 4.4f;
        follow.height = 0.2f;
        follow.lookHeight = 0.95f;

        // ---- контроллер ----
        var playerGo = new GameObject("RoxyController");
        var player = playerGo.AddComponent<RoxyPlayerController>();
        player.model = model;
        player.animator = animator;
        player.mode = RoxyPlayerController.Mode.Wolf;

        player.wolfIdle = "Roxy_Idle_LOOP";
        player.wolfWalk = "Roxy_Walk_LOOP";
        player.wolfRun = "Roxy_Run_LOOP";
        player.wolfVentJump = "Roxy_Vent_Jump";
        player.wolfVentLand = "Roxy_Vent_Land";
        player.wolfTurnL = "Roxy_Walk_Look_L";
        player.wolfTurnR = "Roxy_Walk_Look_R";

        player.humanIdle = "Dwarf Idle";
        player.humanWalk = "Walking";
        player.humanRun = "Fast Run";
        player.humanJump = "Jumping";
        player.jumpIdleClip = "Jumping";
        player.humanJumpRun = "runJump";
        player.humanTurnL = "Left Turn";
        player.humanTurnR = "Right Turn";

        player.allowHumanForm = true;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();

        return BuildExe();
    }

    // =====================================================================

    static List<AnimationClip> LoadWolfClips()
    {
        return AssetDatabase.LoadAllAssetsAtPath(ModelFbx)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview"))
            .Where(c => c.length > 0.02f)
            .Where(c => !c.name.ToLowerInvariant().Contains("_add"))
            .OrderBy(c => ShortName(c.name))
            .ToList();
    }

    static List<AnimationClip> LoadHumanClips()
    {
        var list = new List<AnimationClip>();
        var seen = new HashSet<string>();

        foreach (var f in MixamoFiles)
        {
            string p = Path.Combine(MixamoDir, f).Replace('\\', '/');
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
            {
                if (!(o is AnimationClip c)) continue;
                if (c.name.StartsWith("__preview")) continue;
                if (!seen.Add(c.name)) continue;
                list.Add(c);
            }
        }
        return list.OrderBy(c => c.name).ToList();
    }

    static string ShortName(string full)
    {
        var parts = full.Split('|');
        string s = parts[parts.Length - 1];
        s = s.Replace("_RIG_Glamrock_Roxy_GLTF_created_0", "");
        s = s.Replace("_RIG_Glamrock_Roxy_GLTF_created", "");
        s = s.Replace("_RIG_Glamrock_Roxy", "");
        return s;
    }

    static void ApplyLoops(IEnumerable<AnimationClip> clips)
    {
        foreach (var clip in clips)
        {
            if (clip == null) continue;
            string n = clip.name.ToLowerInvariant();

            bool loop = n.Contains("idle") || n.Contains("walk") || n.Contains("run")
                     || n.Contains("loop") || n.Contains("turn");
            if (n.Contains("jump") || n.Contains("land")) loop = false;

            var s = AnimationUtility.GetAnimationClipSettings(clip);
            if (s.loopTime == loop) continue;
            s.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, s);
            EditorUtility.SetDirty(clip);
        }
    }

    static AnimatorController BuildController(string path,
                                              List<AnimationClip> wolf,
                                              List<AnimationClip> human)
    {
        AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);

        var layer = ctrl.layers[0];
        layer.name = "Base";
        var sm = layer.stateMachine;

        foreach (var st in sm.states) Object.DestroyImmediate(st.state, true);

        var all = new List<AnimationClip>();
        all.AddRange(wolf);
        all.AddRange(human);

        AnimatorState first = null;
        foreach (var c in all)
        {
            var st = sm.AddState(c.name);   // имя стейта = имя клипа, иначе Play() не находит
            st.motion = c;
            st.writeDefaultValues = true;
            if (first == null) first = st;
        }
        if (first != null) sm.defaultState = first;

        // ---- СЛОЙ ХВОСТА / ВОЛОС / ЛИЦА ----
        // Humanoid выбрасывает эти кривые, поэтому ведём их отдельным
        // Generic-слоем с маской — поверх мышечной анимации тела.
        var looseClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            "Assets/Roxy/Animations/LOOSE_Pose.anim");
        var looseMask = AssetDatabase.LoadAssetAtPath<AvatarMask>(
            "Assets/Roxy/LOOSE_Mask.mask");

        if (looseClip != null && looseMask != null)
        {
            ctrl.AddLayer("Loose");
            var ll = ctrl.layers[ctrl.layers.Length - 1];
            ll.avatarMask = looseMask;
            ll.blendingMode = AnimatorLayerBlendingMode.Override;
            ll.defaultWeight = 1f;

            var lst = ll.stateMachine.AddState("LOOSE_Pose");
            lst.motion = looseClip;
            lst.writeDefaultValues = false;   // не трогать кости вне маски
            ll.stateMachine.defaultState = lst;

            Debug.Log($"[Stage08] слой Loose: {looseClip.name}");
        }
        else Debug.LogWarning("[Stage08] нет LOOSE_Pose.anim или маски");

        AssetDatabase.SaveAssets();
        Debug.Log($"[Stage08] контроллер: {all.Count} стейтов + слой Loose");
        return ctrl;
    }

    static int BuildExe()
    {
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

        Debug.Log($"[Stage08] result={s.result} size={s.totalSize / (1024 * 1024)}MB " +
                  $"errors={s.totalErrors} output={s.outputPath}");

        return s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1;
    }

    static void FitToHeight(GameObject go, float targetHeight)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        if (b.size.y < 1e-4f) return;

        go.transform.localScale *= targetHeight / b.size.y;
        Physics.SyncTransforms();

        rs = go.GetComponentsInChildren<Renderer>();
        b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0f, -b.min.y, 0f);
        Physics.SyncTransforms();
    }
}
