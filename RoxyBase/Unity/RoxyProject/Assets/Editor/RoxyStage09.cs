using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТАДИЯ 9 — ПЛЕЕР НА НОВОМ GLB.
///
/// Модель: talking_roxy.glb (157 трансформов, 53 274 вершины, текстуры).
/// Клипы: 16 родных, у каждого ~800 кривых — хвост, волосы, челюсть,
/// глаза анимируются ОРИГИНАЛЬНЫМИ данными, ничего не теряется.
/// Аватар не нужен: играем Generic.
/// </summary>
public static class RoxyStage09
{
    const string ModelGlb = "Assets/Roxy/Model/talking_roxy.glb";
    const string SceneDir = "Assets/Scenes";
    const string ScenePath = SceneDir + "/Stage09_Talk.unity";
    const string CtrlPath = "Assets/Roxy/TALK09.controller";

    const string OutputDir = @"C:\SAIRON\Roxy\Stage09_Talk";
    const string ExeName = "RoxyTalk.exe";
    const float TargetHeight = 1.75f;

    [MenuItem("Roxy/Собрать стадию 9 (новый GLB)")]
    public static void Build()
    {
        int c = BuildInternal();
        if (Application.isBatchMode) EditorApplication.Exit(c);
    }

    public static int BuildInternal()
    {
        AssetDatabase.Refresh();

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelGlb);
        if (prefab == null) { Debug.LogError("[Stage09] нет GLB"); return 1; }

        var clips = AssetDatabase.LoadAllAssetsAtPath(ModelGlb)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview"))
            .Where(c => c.length > 0.02f)
            .ToList();

        // + все клипы старого GLB, перенесённые на этот скелет
        foreach (var g in AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/Roxy/Animations/OldOnNew" }))
        {
            var oc = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(g));
            if (oc != null) clips.Add(oc);
        }
        clips = clips.OrderBy(c => c.name).ToList();

        Debug.Log($"[Stage09] клипов: {clips.Count}");
        foreach (var c in clips)
            Debug.Log($"    {c.name} ({c.length:F2}s, " +
                      $"{AnimationUtility.GetCurveBindings(c).Length} кривых)");

        ApplyLoops(clips);
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory(SceneDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.2f;
        sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Floor";
        floor.transform.localScale = Vector3.one * 8f;
        var fm = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        fm.color = new Color(0.20f, 0.22f, 0.25f);
        floor.GetComponent<Renderer>().sharedMaterial = fm;

        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.name = "ROXY_TALK";
        model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        FitToHeight(model, TargetHeight);

        var animator = model.GetComponentInChildren<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();
        animator.avatar = null;                       // Generic
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var ctrl = BuildController(clips);
        animator.runtimeAnimatorController = ctrl;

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
        follow.distance = 3.0f;
        follow.height = 0.2f;
        follow.lookHeight = 0.95f;

        var playerGo = new GameObject("RoxyController");
        var player = playerGo.AddComponent<RoxyPlayerController>();
        player.model = model;
        player.animator = animator;
        player.mode = RoxyPlayerController.Mode.Wolf;

        // ВСЕ имена — на существующие клипы нового GLB
        player.wolfDashClip = "O_Roxy_Run_LOOP";
        player.wolfIdle = "O_Roxy_Idle_LOOP";
        player.wolfWalk = "O_Roxy_Walk_LOOP";
        player.wolfRun = "O_Roxy_Run_LOOP";
        player.wolfVentJump = "O_Roxy_Vent_Jump";
        player.wolfVentLand = "O_Roxy_Vent_Land";
        player.wolfPounceAntic = "SleepStart";
        player.wolfPounceIn = "SleepStart";
        player.wolfPounceLoop = "Stop";
        player.wolfPounceLand = "SleepEnd";
        player.wolfTurnL = "O_Roxy_Walk_Look_L";
        player.wolfTurnR = "O_Roxy_Walk_Look_R";
        player.wolfStrafeWalkL = "O_Roxy_Walk_Look_L";
        player.wolfStrafeWalkR = "O_Roxy_Walk_Look_R";
        player.wolfStrafeL = "O_Roxy_Walk_Look_L";
        player.wolfStrafeR = "O_Roxy_Walk_Look_R";

        player.humanIdle = "TalkIdle";
        player.humanWalk = "Walk";
        player.humanRun = "Walk";
        player.humanJump = "SleepStart";
        player.humanJumpRun = "SleepStart";
        player.humanTurnL = "Look";
        player.humanTurnR = "Look";
        player.humanStrafeWalkL = "Walk";
        player.humanStrafeWalkR = "Walk";
        player.humanStrafeL = "Walk";
        player.humanStrafeR = "Walk";

        player.jumpIdleClip = "Stop";
        player.faceLayerName = "";
        player.faceClipName = "";
        player.allowHumanForm = true;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();

        Directory.CreateDirectory(OutputDir);
        var opt = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.Combine(OutputDir, ExeName),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };
        var rep = BuildPipeline.BuildPlayer(opt);
        Debug.Log($"[Stage09] result={rep.summary.result} " +
                  $"size={rep.summary.totalSize / (1024 * 1024)}MB " +
                  $"errors={rep.summary.totalErrors}");
        return rep.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1;
    }

    static void ApplyLoops(IEnumerable<AnimationClip> clips)
    {
        foreach (var c in clips)
        {
            string n = c.name.ToLowerInvariant();
            bool loop = n.Contains("idle") || n.Contains("walk") || n.Contains("talk")
                     || n.Contains("look") || n.Contains("sleep") || n.Contains("stop");
            var s = AnimationUtility.GetAnimationClipSettings(c);
            if (s.loopTime == loop) continue;
            s.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(c, s);
            EditorUtility.SetDirty(c);
        }
    }

    static AnimatorController BuildController(List<AnimationClip> clips)
    {
        AssetDatabase.DeleteAsset(CtrlPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);
        var sm = ctrl.layers[0].stateMachine;
        foreach (var st in sm.states) Object.DestroyImmediate(st.state, true);

        AnimatorState first = null;
        foreach (var c in clips)
        {
            var st = sm.AddState(c.name);      // имя стейта = имя клипа
            st.motion = c;
            st.writeDefaultValues = true;
            if (first == null) first = st;
        }
        if (first != null) sm.defaultState = first;

        AssetDatabase.SaveAssets();
        Debug.Log($"[Stage09] контроллер: {clips.Count} стейтов");
        return ctrl;
    }

    static void FitToHeight(GameObject go, float h)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        if (b.size.y < 1e-4f) return;
        go.transform.localScale *= h / b.size.y;
        Physics.SyncTransforms();
        rs = go.GetComponentsInChildren<Renderer>();
        b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0f, -b.min.y, 0f);
        Physics.SyncTransforms();
    }
}
