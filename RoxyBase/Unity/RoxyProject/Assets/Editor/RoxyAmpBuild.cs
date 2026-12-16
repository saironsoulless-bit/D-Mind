using System;
using System.IO;
using System.Text;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СБОРЩИК AMP: сцена с Клоном-эталоном (для буфера демонстраций) + PPO.
/// Поведение называется RoxyAmp, чтобы прогоны не смешивались.
/// </summary>
public static class RoxyAmpBuild
{
    const string SrcScene = "Assets/Scenes/Stage18_Clone.unity";
    const string TrainScene = "Assets/Scenes/StageAmp_Train.unity";
    const string MeasureScene = "Assets/Scenes/StageAmp_Measure.unity";

    const string TrainOutDir = @"C:\SAIRON\RoxyBase\StageAmp_Train";
    const string MeasureOutDir = @"C:\SAIRON\RoxyBase\StageAmp_Measure";
    const string DocsDir = @"C:\SAIRON\RoxyBase\Docs";

    public const string BehaviorName = "RoxyAmp";

    static readonly StringBuilder Log = new StringBuilder();
    static void L(string s) { Log.AppendLine(s); Debug.Log("[AMPBUILD] " + s); }

    static void Finish(int code)
    {
        Directory.CreateDirectory(DocsDir);
        File.WriteAllText(Path.Combine(DocsDir, "amp_build.log"), Log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    static string ArgValue(string key)
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
        return null;
    }

    [MenuItem("RoxyAmp/1. Собрать сцену")]
    public static void SceneOnly() { Finish(BuildScene(trainMode: true)); }

    [MenuItem("RoxyAmp/2. Собрать плеер обучения")]
    public static void BuildTrain()
    {
        int c = BuildScene(trainMode: true);
        if (c == 0) c = BuildPlayer(TrainScene, TrainOutDir, "RoxyAmpTrain.exe");
        Finish(c);
    }

    [MenuItem("RoxyAmp/3. Собрать измеритель (-model)")]
    public static void BuildMeasure()
    {
        string model = ArgValue("-model");
        if (string.IsNullOrEmpty(model) || !File.Exists(model))
        { L($"МОДЕЛИ НЕТ: '{model}'"); Finish(1); return; }

        Directory.CreateDirectory("Assets/MLModels");
        string dst = "Assets/MLModels/" + Path.GetFileName(model);
        File.Copy(model, dst, true);
        AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);

        int c = BuildScene(trainMode: false, modelAssetPath: dst, withMeasure: true);
        if (c == 0) c = BuildPlayer(MeasureScene, MeasureOutDir, "RoxyAmpMeasure.exe");
        Finish(c);
    }

    [MenuItem("RoxyAmp/4. Собрать плеер просмотра (-model)")]
    public static void BuildView()
    {
        string model = ArgValue("-model");
        if (string.IsNullOrEmpty(model) || !File.Exists(model))
        { L($"МОДЕЛИ НЕТ: '{model}'"); Finish(1); return; }

        Directory.CreateDirectory("Assets/MLModels");
        string dst = "Assets/MLModels/" + Path.GetFileName(model);
        File.Copy(model, dst, true);
        AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);

        int c = BuildScene(trainMode: false, modelAssetPath: dst, withMeasure: false);
        if (c == 0) c = BuildPlayer(MeasureScene, MeasureOutDir + "_view", "RoxyAmpView.exe");
        Finish(c);
    }

    static int BuildScene(bool trainMode, string modelAssetPath = null, bool withMeasure = false)
    {
        Log.Clear();
        L($"# AMP {DateTime.Now:yyyy-MM-dd HH:mm:ss} train={trainMode} measure={withMeasure}");

        if (!File.Exists(SrcScene)) { L($"нет сцены {SrcScene}"); return 1; }

        var scene = EditorSceneManager.OpenScene(SrcScene, OpenSceneMode.Single);
        var live = GameObject.Find("ROXY_MASTER");
        var cloneGO = GameObject.Find("ROXY_CLONE");
        if (live == null) { L("нет ROXY_MASTER"); return 1; }
        if (cloneGO == null) { L("нет ROXY_CLONE"); return 1; }

        live.name = "ROXY_AMP";

        var rig = live.GetComponent<RagdollRig>();
        var mus = live.GetComponent<RoxyMuscles>();
        var bal = live.GetComponent<RoxyBalance>();
        var cord = live.GetComponent<RoxySpinalCord>();
        var clone = cloneGO.GetComponent<RoxyClone>();
        var motion = cloneGO.GetComponent<KinematicRootMotion>();
        if (rig == null || mus == null || bal == null || clone == null)
        { L("не хватает компонентов"); return 1; }

        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            "Assets/Roxy/Clips/CLONE_Walk_Loop.anim");
        if (clip != null) { clone.walkClip = clip; L($"клип: {clip.name} ({clip.length:F2} с)"); }
        else L("КЛИП НЕ НАЙДЕН — буфер демонстраций будет пуст");

        clone.sourceRoot = rig.pelvis != null ? rig.pelvis.root : live.transform;
        clone.startDelay = 0f;
        clone.blendTime = 0f;
        clone.running = true;
        clone.Build();

        if (motion != null)
        {
            motion.moving = true;
            motion.speed = 1.15f;
            motion.loopDistance = 0f;
            motion.direction = Vector3.forward;
        }

        rig.SetFrozen(false);
        if (cord != null) { cord.active = false; L("RoxySpinalCord выключен"); }

        var drv = live.GetComponent<RoxyDriver>();
        if (drv != null) { UnityEngine.Object.DestroyImmediate(drv); L("RoxyDriver УДАЛЁН"); }

        foreach (var a in live.GetComponents<RoxyAgent>()) UnityEngine.Object.DestroyImmediate(a);
        foreach (var a in live.GetComponents<RoxyWalkerAgent>()) UnityEngine.Object.DestroyImmediate(a);
        var demo = live.GetComponent<RoxyDemoDriver>();
        if (demo != null) UnityEngine.Object.DestroyImmediate(demo);
        var cdemo = cloneGO.GetComponent<RoxyCloneDemo>();
        if (cdemo != null) UnityEngine.Object.DestroyImmediate(cdemo);

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Time.fixedDeltaTime = 1f / 60f;

        var agent = live.GetComponent<RoxyAmpAgent>();
        if (agent == null) agent = live.AddComponent<RoxyAmpAgent>();
        agent.rig = rig;
        agent.muscles = mus;
        agent.balance = bal;
        agent.clone = clone;
        agent.episodeSeconds = 15f;
        agent.styleWeight = 1.0f;
        agent.taskWeight = 1.0f;
        agent.demoSeconds = 15f;

        L($"агент AMP: вес стиля {agent.styleWeight:F1}, задачи {agent.taskWeight:F1}, " +
          $"демо {agent.demoSeconds:F0} с");

        var bp = live.GetComponent<BehaviorParameters>();
        if (bp == null) bp = live.AddComponent<BehaviorParameters>();
        bp.BehaviorName = BehaviorName;
        bp.BehaviorType = trainMode ? BehaviorType.Default : BehaviorType.InferenceOnly;
        bp.BrainParameters.VectorObservationSize = RoxyAmpAgent.ObsSize;
        bp.BrainParameters.NumStackedVectorObservations = 1;
        bp.BrainParameters.ActionSpec =
            Unity.MLAgents.Actuators.ActionSpec.MakeContinuous(RoxyAmpAgent.ActionSize);

        if (!trainMode && !string.IsNullOrEmpty(modelAssetPath))
        {
            var m = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>(modelAssetPath);
            if (m == null) { L($"не смог загрузить модель {modelAssetPath}"); return 1; }
            bp.Model = m;
        }
        else bp.Model = null;

        L($"BehaviorParameters: {bp.BehaviorName}, тип {bp.BehaviorType}, " +
          $"наблюдений {bp.BrainParameters.VectorObservationSize}, " +
          $"действий {bp.BrainParameters.ActionSpec.NumContinuousActions}");

        var req = live.GetComponent<DecisionRequester>();
        if (req == null) req = live.AddComponent<DecisionRequester>();
        req.DecisionPeriod = 1;
        req.TakeActionsBetweenDecisions = true;

        var rec = live.GetComponent<Unity.MLAgents.Demonstrations.DemonstrationRecorder>();
        if (rec != null) UnityEngine.Object.DestroyImmediate(rec);

        var meas = live.GetComponent<RoxyAmpMeasure>();
        if (withMeasure)
        {
            if (meas == null) meas = live.AddComponent<RoxyAmpMeasure>();
            meas.agent = agent;
            meas.episodes = 8;
            meas.episodeSeconds = 15f;
            L("режим ИЗМЕРЕНИЯ");
        }
        else if (meas != null) UnityEngine.Object.DestroyImmediate(meas);

        var hud = live.GetComponent<RoxyWalkerHud>();   // HUD общий: показывает скорость/метры
        if (trainMode || withMeasure) { if (hud != null) UnityEngine.Object.DestroyImmediate(hud); }
        else if (hud != null) UnityEngine.Object.DestroyImmediate(hud);

        SetupCamera(live.transform, cloneGO.transform);

        string dst = trainMode ? TrainScene : MeasureScene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, dst);
        AssetDatabase.Refresh();
        L($"сцена сохранена: {dst}");
        return 0;
    }

    static void SetupCamera(Transform live, Transform cloneGO)
    {
        var cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        Vector3 p = (live.position + cloneGO.position) * 0.5f;
        cam.transform.position = p + new Vector3(-3.6f, 1.9f, -2.6f);
        cam.transform.LookAt(p + Vector3.up * 0.95f);
        cam.fieldOfView = 58f;
        var follow = cam.GetComponent<RoxyWalkerCamera>();
        if (follow == null) follow = cam.gameObject.AddComponent<RoxyWalkerCamera>();
        follow.target = live;
        follow.offset = new Vector3(-3.6f, 1.9f, -2.6f);
    }

    static int BuildPlayer(string scenePath, string outDir, string exeName)
    {
        Directory.CreateDirectory(outDir);
        var opt = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = Path.Combine(outDir, exeName),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };
        var rep = BuildPipeline.BuildPlayer(opt);
        L($"сборка {exeName}: {rep.summary.result}, " +
          $"{rep.summary.totalSize / (1024 * 1024)} МБ, ошибок {rep.summary.totalErrors}");

        if (rep.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            foreach (var step in rep.steps)
                foreach (var msg in step.messages)
                    if (msg.type == LogType.Error || msg.type == LogType.Exception)
                        L($"  {msg.content}");
            return 1;
        }
        return 0;
    }
}
