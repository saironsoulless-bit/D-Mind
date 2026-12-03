using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЭТАП 6 — Игровое управление Roxy.
///
/// Один скелет (сконвертированный, 137 костей), два набора клипов:
///   • WOLF  — родные игровые
///   • HUMAN — людские, запечённые в этот же скелет
///
/// Аниматор: слой Base (всё тело) + слой Turns (только ноги, маска),
/// чтобы при повороте верх оставался волчьим, а ноги работали по-людски.
/// </summary>
public static class RoxyStage06
{
    public const string SceneDir = "Assets/Scenes";
    public const string ScenePath = SceneDir + "/Stage06_Controller.unity";
    public const string FbxPath = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    public const string AltGlbPath = "Assets/Roxy/Animations/source2/fnaf_help_wanted_2__roxy.glb";
    public const string AltCtrlPath = "Assets/Roxy/ALT_Animator.controller";
    public const string BakedDir = "Assets/Roxy/Animations/Baked";
    public const string OutputDir = @"C:\SAIRON\Roxy\Stage06_Controller";
    public const string ExeName = "RoxyPlay.exe";
    const string CtrlPath = "Assets/Roxy/PLAYER_Controller.controller";
    const string MaskPath = "Assets/Roxy/LegsMask.mask";
    const string FaceMaskPath = "Assets/Roxy/FaceMask.mask";

    [MenuItem("Roxy/6. Собрать этап 6 (игровое управление)")]
    public static void Build()
    {
        int code = BuildInternal();
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static int BuildInternal()
    {
        AssetDatabase.Refresh();

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (prefab == null) { Debug.LogError("[Stage06] нет FBX"); return 1; }

        // ---- клипы ----
        var wolfClips = AssetDatabase.LoadAllAssetsAtPath(FbxPath)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview") && !c.name.ToLowerInvariant().Contains("_add"))
            .OrderBy(c => c.name).ToList();

        var humanClips = new List<AnimationClip>();
        if (AssetDatabase.IsValidFolder(BakedDir))
        {
            foreach (var g in AssetDatabase.FindAssets("t:AnimationClip", new[] { BakedDir }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(p);
                if (c != null) humanClips.Add(c);
            }
        }
        humanClips = humanClips.OrderBy(c => c.name).ToList();

        // зацикливаем всё, что должно крутиться (иначе Animator замирает)
        foreach (var c in wolfClips.Concat(humanClips))
            SetLoop(c);
        AssetDatabase.SaveAssets();

        Debug.Log($"[Stage06] волчьих={wolfClips.Count}, людских запечённых={humanClips.Count}");
        foreach (var c in humanClips) Debug.Log($"    {c.name}");

        // ---- сцена ----
        Directory.CreateDirectory(SceneDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.35f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);

        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(120f, 0.2f, 120f);
        ground.transform.position = new Vector3(0f, -0.1f, 20f);
        ground.GetComponent<MeshRenderer>().sharedMaterial =
            new Material(Shader.Find("Standard")) { color = new Color(0.20f, 0.22f, 0.26f) };

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.08f, 0.10f);
        cam.fieldOfView = 45f;
        camGo.AddComponent<AudioListener>();

        // ---- модель ----
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.name = "ROXY_PLAYER";
        model.transform.position = Vector3.zero;
        model.transform.rotation = Quaternion.identity;   // лицом в +Z
        NormalizeToHeight(model, 1.75f);

        // ---- ОТДЕЛЬНАЯ МОДЕЛЬ ДЛЯ ПРОСМОТРА НОВОГО ПАКА ----
        var altClips = EnsureAndLoadAlt(AltGlbPath);
        GameObject altModel = null;
        Animator altAnim = null;
        RuntimeAnimatorController altCtrl = null;

        var altPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AltGlbPath);
        if (altPrefab != null && altClips.Count > 0)
        {
            altModel = (GameObject)PrefabUtility.InstantiatePrefab(altPrefab);
            altModel.name = "ROXY_ALT_PACK";
            altModel.transform.position = Vector3.zero;
            altModel.transform.rotation = Quaternion.identity;
            altModel.transform.localScale = Vector3.one * 0.01f;
            NormalizeToHeight(altModel, 1.75f);

            altAnim = altModel.GetComponentInChildren<Animator>();
            if (altAnim == null) altAnim = altModel.AddComponent<Animator>();
            altCtrl = BuildController(AltCtrlPath, altClips, new List<AnimationClip>(), null, null, null);
            altAnim.runtimeAnimatorController = altCtrl;
            altAnim.applyRootMotion = false;
            altAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            altModel.SetActive(false);   // показываем только по кнопке
            Debug.Log($"[Stage06] альтернативный пак: {altClips.Count} клипов");
        }
        else Debug.LogWarning($"[Stage06] пак не загружен: {AltGlbPath}");

        var anim = model.GetComponentInChildren<Animator>();
        if (anim == null) anim = model.AddComponent<Animator>();

        // ---- маска ног ----
        var legsMask = BuildLegsMask(model);
        AssetDatabase.CreateAsset(legsMask, MaskPath);

        // Слой лица ОТКЛЮЧЁН: у Animator нет Avatar, поэтому маска не
        // применяется и talk-клип перекрывает всё тело.
        // Мимика теперь запечена прямо в людские клипы (HumanClipBaker).
        AvatarMask faceMask = null;
        AnimationClip talkClip = null;
        Debug.Log("[Stage06] слой лица отключён — мимика запечена в клипы");

        // ---- контроллер ----
        var ctrl = BuildController(CtrlPath, wolfClips, humanClips, legsMask, faceMask, talkClip);
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // ---- камера-следопыт ----
        var follow = camGo.AddComponent<FollowCamera>();
        follow.target = model.transform;

        // ---- плеер ----
        var ctrlGo = new GameObject("RoxyController");
        var pc = ctrlGo.AddComponent<RoxyPlayerController>();
        pc.model = model;
        pc.animator = anim;
        pc.altModel = altModel;
        pc.altAnimator = altAnim;
        pc.altClipNames = altClips.Select(c => c.name).ToList();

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
        Debug.Log($"[Stage06] result={s.result} size={s.totalSize / (1024 * 1024)}MB " +
                  $"errors={s.totalErrors} output={s.outputPath}");
        return s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1;
    }

    // ---------- маска: только ноги ----------

    static AvatarMask BuildLegsMask(GameObject model)
    {
        var all = model.GetComponentsInChildren<Transform>();
        var mask = new AvatarMask { name = "LegsMask" };
        mask.transformCount = all.Length - 1;

        int i = 0;
        foreach (var t in all)
        {
            if (t == model.transform) continue;
            string path = AnimationUtility.CalculateTransformPath(t, model.transform);
            mask.SetTransformPath(i, path);
            mask.SetTransformActive(i, IsLeg(t.name));
            i++;
        }

        Debug.Log($"[Stage06] маска ног: трансформов={mask.transformCount}, " +
                  $"активных={CountActive(mask)}");
        return mask;
    }

    static AvatarMask BuildFaceMask(GameObject model)
    {
        var all = model.GetComponentsInChildren<Transform>();
        var mask = new AvatarMask { name = "FaceMask" };
        mask.transformCount = all.Length - 1;

        int i = 0;
        foreach (var t in all)
        {
            if (t == model.transform) continue;
            string path = AnimationUtility.CalculateTransformPath(t, model.transform);
            mask.SetTransformPath(i, path);
            mask.SetTransformActive(i, IsFace(t.name));
            i++;
        }
        Debug.Log($"[Stage06] маска лица: активных={CountActive(mask)}");
        return mask;
    }

    static bool IsFace(string name)
    {
        string n = name.ToLowerInvariant();
        return n.Contains("jaw") || n.Contains("eye") || n.Contains("eyelid")
            || n.Contains("brow") || n.Contains("snout") || n.Contains("headmiddle")
            || n.Contains("ear");
    }

    static int CountActive(AvatarMask m)
    {
        int n = 0;
        for (int i = 0; i < m.transformCount; i++) if (m.GetTransformActive(i)) n++;
        return n;
    }

    static bool IsLeg(string name)
    {
        string n = name.ToLowerInvariant();
        if (n.Contains("upperleg") || n.Contains("knee") || n.Contains("ankle")
            || n.Contains("toe") || n.Contains("leg_jiggle")) return true;
        // людские имена
        if (n == "left leg" || n == "right leg") return true;
        if (n.Contains("knee") && !n.Contains("jiggle")) return true;
        return false;
    }

    // ---------- контроллер ----------

    static AnimatorController BuildController(string path, List<AnimationClip> wolf,
                                              List<AnimationClip> human, AvatarMask legsMask,
                                              AvatarMask faceMask, AnimationClip talkClip)
    {
        AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);

        var baseSm = ctrl.layers[0].stateMachine;
        ctrl.layers[0].name = "Base";
        foreach (var st in baseSm.states) Object.DestroyImmediate(st.state, true);

        // все клипы в базовый слой
        var all = new List<AnimationClip>();
        all.AddRange(wolf);
        all.AddRange(human);

        AnimatorState first = null;
        foreach (var c in all)
        {
            var st = baseSm.AddState(c.name);
            st.motion = c;
            st.writeDefaultValues = true;
            if (first == null) first = st;
        }
        if (first != null) baseSm.defaultState = first;

        // слой поворотов (только ноги)
        ctrl.AddLayer("Turns");
        var turnLayer = ctrl.layers[ctrl.layers.Length - 1];
        turnLayer.avatarMask = legsMask;
        turnLayer.blendingMode = AnimatorLayerBlendingMode.Override;
        turnLayer.defaultWeight = 0f;

        var turnSm = turnLayer.stateMachine;
        foreach (var c in human.Where(x => x.name.ToLowerInvariant().Contains("turn")))
        {
            var st = turnSm.AddState(c.name);
            st.motion = c;
            st.writeDefaultValues = true;
        }

        // слой ЛИЦА: в HUMAN-режиме лицо живёт по talk-клипу, а не замирает
        if (talkClip != null && faceMask != null)
        {
            ctrl.AddLayer("Face");
            var faceLayer = ctrl.layers[ctrl.layers.Length - 1];
            faceLayer.avatarMask = faceMask;
            faceLayer.blendingMode = AnimatorLayerBlendingMode.Override;
            faceLayer.defaultWeight = 0f;

            var fst = faceLayer.stateMachine.AddState(talkClip.name);
            fst.motion = talkClip;
            fst.writeDefaultValues = true;
            faceLayer.stateMachine.defaultState = fst;

            Debug.Log($"[Stage06] слой Face: {talkClip.name}");
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[Stage06] контроллер: base={all.Count} стейтов, " +
                  $"turn-слой={turnSm.states.Length}");
        return ctrl;
    }

    // ---------- утилиты ----------

    /// <summary>
    /// Загружает клипы из GLB-пака. Если файл импортирован как DefaultImporter
    /// (glTFast его не подхватил), удаляем .meta и переимпортируем.
    /// </summary>
    static List<AnimationClip> EnsureAndLoadAlt(string path)
    {
        string meta = path + ".meta";
        if (System.IO.File.Exists(meta))
        {
            var text = System.IO.File.ReadAllText(meta);
            if (!text.Contains("ScriptedImporter"))
            {
                System.IO.File.Delete(meta);
                AssetDatabase.Refresh();
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                Debug.Log("[Stage06] переимпорт GLB через glTFast");
            }
        }

        return AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview"))
            .OrderBy(c => c.name)
            .ToList();
    }

    static bool IsLoopingName(string name)
    {
        string n = name.ToLowerInvariant();
        return n.Contains("idle") || n.Contains("walk") || n.Contains("run")
               || n.Contains("loop");
    }

    static void SetLoop(AnimationClip c)
    {
        if (c == null) return;
        bool loop = IsLoopingName(c.name);
        var s = AnimationUtility.GetAnimationClipSettings(c);
        if (s.loopTime == loop) return;
        s.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(c, s);
        EditorUtility.SetDirty(c);
        Debug.Log($"    loop={loop}: {c.name}");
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
