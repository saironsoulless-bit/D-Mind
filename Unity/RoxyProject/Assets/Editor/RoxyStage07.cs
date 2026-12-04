using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТАДИЯ 7 — МАСТЕР-СКЕЛЕТ НА БАЗЕ FBX.
///
/// Схема:
///   • скелет и меш  — T-Pose.fbx (Humanoid-совместимые оси, настоящая T-поза)
///   • текстуры      — материалы из сконвертированного GLB
///   • людские клипы — Mixamo FBX ложатся нативно (тот же скелет)
///   • волчьи клипы  — перенесены WolfClipBaker'ом на этот же скелет
///
/// Один скелет играет и людское, и волчье — без переключения ригов.
/// </summary>
public static class RoxyStage07
{
    const string MasterFbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string TexturedFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";

    const string WolfBakedDir = "Assets/Roxy/Animations/WolfBaked";
    const string HumanDir = "Assets/Roxy/Animations/FBX";

    const string SceneDir = "Assets/Scenes";
    const string ScenePath = SceneDir + "/Stage07_Master.unity";
    const string CtrlPath = "Assets/Roxy/MASTER07.controller";

    const string OutputDir = @"C:\SAIRON\Roxy\Stage07_Master";
    const string ExeName = "RoxyMaster.exe";

    const float TargetHeight = 1.75f;

    static readonly string[] HumanFiles =
    {
        "T-Pose@Dwarf Idle.fbx",
        "T-Pose@Walking.fbx",
        "T-Pose@Fast Run.fbx",
        "T-Pose@Jumping.fbx",
        "T-Pose@runJump.fbx",
        "T-Pose@Left Turn.fbx",
        "T-Pose@Right Turn.fbx",
    };

    [MenuItem("Roxy/Собрать стадию 7 (мастер FBX)")]
    public static void Build()
    {
        int code = BuildInternal();
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static int BuildInternal()
    {
        AssetDatabase.Refresh();

        var masterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MasterFbx);
        if (masterPrefab == null) { Debug.LogError($"[Stage07] нет {MasterFbx}"); return 1; }

        // ---- клипы ----
        var wolfClips = LoadWolfClips();
        var humanClips = LoadHumanClips();
        Debug.Log($"[Stage07] волчьих={wolfClips.Count}, людских={humanClips.Count}");

        ApplyLoops(wolfClips.Concat(humanClips));
        AssetDatabase.SaveAssets();

        // ---- сцена ----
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
        var model = (GameObject)PrefabUtility.InstantiatePrefab(masterPrefab);
        model.name = "ROXY_MASTER";
        model.transform.position = Vector3.zero;
        model.transform.rotation = Quaternion.identity;
        FitToHeight(model, TargetHeight);

        // ---- ПОРТ 59 ДОП. КОСТЕЙ ----
        // Кривые запечённых волчьих клипов ссылаются на эти кости,
        // поэтому они должны реально существовать в сцене.
        var texturedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TexturedFbx);
        var sourceTmp = (GameObject)PrefabUtility.InstantiatePrefab(texturedPrefab);
        sourceTmp.transform.position = Vector3.zero;
        sourceTmp.transform.rotation = Quaternion.identity;

        var porterGo = new GameObject("BonePorterRuntime");
        var porter = porterGo.AddComponent<BonePorter>();
        porter.masterRig = model;
        porter.sourceRig = sourceTmp;
        porter.Port();
        Debug.Log($"[Stage07] порт: перенесено={porter.portedCount}, " +
                  $"проблем={porter.missingParents.Count}, " +
                  $"костей в мастере={model.GetComponentsInChildren<Transform>().Length}");
        Object.DestroyImmediate(porterGo);
        Object.DestroyImmediate(sourceTmp);

        ApplyTextures(model);

        var animator = model.GetComponentInChildren<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();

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
        follow.distance = 2.6f;
        follow.height = 0.15f;
        follow.lookHeight = 0.9f;

        // ---- контроллер ----
        var playerGo = new GameObject("RoxyController");
        var player = playerGo.AddComponent<RoxyPlayerController>();
        player.model = model;
        player.animator = animator;
        player.mode = RoxyPlayerController.Mode.Wolf;

        // ---- имена клипов под мастер-скелет ----
        // волчьи — запечены как W_*, людские — родные имена Mixamo
        player.wolfIdle = "W_Roxy_Idle_LOOP";
        player.wolfWalk = "W_Roxy_Walk_LOOP";
        player.wolfRun = "W_Roxy_Run_LOOP";
        player.wolfVentJump = "W_Roxy_Vent_Jump";
        player.wolfVentLand = "W_Roxy_Vent_Land";
        player.wolfTurnL = "W_Roxy_Walk_Look_L";
        player.wolfTurnR = "W_Roxy_Walk_Look_R";

        player.humanIdle = "Dwarf Idle";
        player.humanWalk = "Walking";
        player.humanRun = "Fast Run";
        player.humanJump = "Jumping";
        player.humanJumpRun = "runJump";
        player.humanTurnL = "Left Turn";
        player.humanTurnR = "Right Turn";

        // людская форма теперь работает на том же скелете
        player.allowHumanForm = true;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();

        return BuildExe();
    }

    // =====================================================================
    //  Текстуры: материалы из GLB → меш FBX
    // =====================================================================
    static void ApplyTextures(GameObject model)
    {
        var textured = AssetDatabase.LoadAllAssetsAtPath(TexturedFbx)
            .OfType<Material>()
            .ToList();

        var byBase = new Dictionary<string, Material>();
        foreach (var m in textured)
        {
            string baseName = m.name;
            int dot = baseName.IndexOf('.');
            if (dot > 0) baseName = baseName.Substring(0, dot);
            if (!byBase.ContainsKey(baseName)) byBase[baseName] = m;
        }

        Debug.Log($"[Stage07] материалов из GLB: {byBase.Count} " +
                  $"({string.Join(", ", byBase.Keys)})");

        foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var mats = smr.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string cur = mats[i] != null ? mats[i].name : "";
                string baseName = cur;
                int dot = baseName.IndexOf('.');
                if (dot > 0) baseName = baseName.Substring(0, dot);

                if (byBase.TryGetValue(baseName, out var repl))
                {
                    mats[i] = repl;
                    Debug.Log($"  {smr.name}[{i}] {cur} → {repl.name} " +
                              $"(tex={(repl.mainTexture != null ? repl.mainTexture.name : "нет")})");
                }
                else
                {
                    Debug.LogWarning($"  {smr.name}[{i}] нет замены для '{cur}'");
                }
            }
            smr.sharedMaterials = mats;
        }
    }

    // =====================================================================
    //  Клипы
    // =====================================================================
    static List<AnimationClip> LoadWolfClips()
    {
        var list = new List<AnimationClip>();
        if (!AssetDatabase.IsValidFolder(WolfBakedDir)) return list;

        foreach (var g in AssetDatabase.FindAssets("t:AnimationClip", new[] { WolfBakedDir }))
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                AssetDatabase.GUIDToAssetPath(g));
            if (c != null) list.Add(c);
        }
        return list.OrderBy(c => c.name).ToList();
    }

    static List<AnimationClip> LoadHumanClips()
    {
        var list = new List<AnimationClip>();
        var seen = new HashSet<string>();

        foreach (var g in AssetDatabase.FindAssets("t:AnimationClip", new[] { HumanDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            string file = Path.GetFileName(path);
            if (!HumanFiles.Any(f => string.Equals(f, file, System.StringComparison.OrdinalIgnoreCase)))
                continue;

            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(o is AnimationClip c)) continue;
                if (c.name.StartsWith("__preview")) continue;
                if (!seen.Add(c.name)) continue;
                list.Add(c);
            }
        }
        return list.OrderBy(c => c.name).ToList();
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
            var st = sm.AddState(c.name);
            st.motion = c;
            st.writeDefaultValues = true;
            if (first == null) first = st;
        }
        if (first != null) sm.defaultState = first;

        AssetDatabase.SaveAssets();
        Debug.Log($"[Stage07] контроллер: {all.Count} стейтов");
        return ctrl;
    }

    // =====================================================================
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

        Debug.Log($"[Stage07] result={s.result} size={s.totalSize / (1024 * 1024)}MB " +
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
