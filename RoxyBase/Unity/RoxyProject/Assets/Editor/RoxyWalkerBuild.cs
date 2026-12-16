using System;
using System.IO;
using System.Text;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СБОРЩИК ПЛАНА Б: Walker-математика на скелете Roxy.
///
/// Отдельная сцена и отдельное поведение ("RoxyWalker"), чтобы прогон
/// Walker не путался с прогоном DeepMimic. Основа — та же чистая база,
/// что и у гейта: Stage15_Ragdoll (там только физическая Roxy, без Клона).
/// </summary>
public static class RoxyWalkerBuild
{
    const string SrcScene = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string TrainScene = "Assets/Scenes/StageWalker_Train.unity";
    const string MeasureScene = "Assets/Scenes/StageWalker_Measure.unity";

    const string TrainOutDir = @"C:\SAIRON\RoxyBase\StageWalker_Train";
    const string MeasureOutDir = @"C:\SAIRON\RoxyBase\StageWalker_Measure";
    const string DocsDir = @"C:\SAIRON\RoxyBase\Docs";

    public const string BehaviorName = "RoxyWalker";

    static readonly StringBuilder Log = new StringBuilder();
    static void L(string s) { Log.AppendLine(s); Debug.Log("[WALKERBUILD] " + s); }

    static void Finish(int code)
    {
        Directory.CreateDirectory(DocsDir);
        File.WriteAllText(Path.Combine(DocsDir, "walker_build.log"), Log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    static string ArgValue(string key)
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
        return null;
    }

    [MenuItem("RoxyWalker/1. Собрать сцену")]
    public static void SceneOnly() { Finish(BuildScene(trainMode: true)); }

    [MenuItem("RoxyWalker/2. Собрать плеер обучения")]
    public static void BuildTrain()
    {
        int c = BuildScene(trainMode: true);
        if (c == 0) c = BuildPlayer(TrainScene, TrainOutDir, "RoxyWalkerTrain.exe");
        Finish(c);
    }

    [MenuItem("RoxyWalker/3. Собрать измеритель (-model)")]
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
        if (c == 0) c = BuildPlayer(MeasureScene, MeasureOutDir, "RoxyWalkerMeasure.exe");
        Finish(c);
    }

    [MenuItem("RoxyWalker/4. Собрать плеер просмотра (-model)")]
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
        if (c == 0) c = BuildPlayer(MeasureScene, MeasureOutDir + "_view", "RoxyWalkerView.exe");
        Finish(c);
    }

    static int BuildScene(bool trainMode, string modelAssetPath = null, bool withMeasure = false)
    {
        Log.Clear();
        L($"# WALKER (План Б) {DateTime.Now:yyyy-MM-dd HH:mm:ss} train={trainMode} measure={withMeasure}");

        if (!File.Exists(SrcScene)) { L($"нет сцены {SrcScene}"); return 1; }

        var scene = EditorSceneManager.OpenScene(SrcScene, OpenSceneMode.Single);
        var live = GameObject.Find("ROXY_MASTER");
        if (live == null) { L("нет ROXY_MASTER"); return 1; }

        live.name = "ROXY_WALKER";

        var rig = live.GetComponent<RagdollRig>();
        var mus = live.GetComponent<RoxyMuscles>();
        var bal = live.GetComponent<RoxyBalance>();
        var cord = live.GetComponent<RoxySpinalCord>();
        if (rig == null || mus == null || bal == null) { L("не хватает компонентов"); return 1; }

        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        L($"мышц {mus.Count}, костей {rig.bones.Length}");

        rig.SetFrozen(false);
        if (cord != null) { cord.active = false; L("RoxySpinalCord выключен"); }

        var drv = live.GetComponent<RoxyDriver>();
        if (drv != null) { UnityEngine.Object.DestroyImmediate(drv); L("RoxyDriver УДАЛЁН"); }

        foreach (var a in live.GetComponents<RoxyAgent>()) UnityEngine.Object.DestroyImmediate(a);
        foreach (var a in live.GetComponents<RoxyGateAgent>()) UnityEngine.Object.DestroyImmediate(a);
        foreach (var a in live.GetComponents<RoxyMimicAgent>()) UnityEngine.Object.DestroyImmediate(a);

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Time.fixedDeltaTime = 1f / 60f;
        L($"физика: {Physics.simulationMode}, dt {Time.fixedDeltaTime:F4}");

        var agent = live.GetComponent<RoxyWalkerAgent>();
        if (agent == null) agent = live.AddComponent<RoxyWalkerAgent>();
        agent.rig = rig;
        agent.muscles = mus;
        agent.balance = bal;
        agent.episodeSeconds = 15f;
        agent.maxWalkingSpeed = 1.15f;
        agent.randomizeSpeedEachEpisode = true;

        var bp = live.GetComponent<BehaviorParameters>();
        if (bp == null) bp = live.AddComponent<BehaviorParameters>();
        bp.BehaviorName = BehaviorName;
        bp.BehaviorType = trainMode ? BehaviorType.Default : BehaviorType.InferenceOnly;
        bp.BrainParameters.VectorObservationSize = RoxyWalkerAgent.ObsSize;
        bp.BrainParameters.NumStackedVectorObservations = 1;
        bp.BrainParameters.ActionSpec =
            Unity.MLAgents.Actuators.ActionSpec.MakeContinuous(RoxyWalkerAgent.ActionSize);

        if (!trainMode && !string.IsNullOrEmpty(modelAssetPath))
        {
            var m = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>(modelAssetPath);
            if (m == null) { L($"не смог загрузить модель {modelAssetPath}"); return 1; }
            bp.Model = m;
            L($"модель: {modelAssetPath}");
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

        var meas = live.GetComponent<RoxyWalkerMeasure>();
        if (withMeasure)
        {
            if (meas == null) meas = live.AddComponent<RoxyWalkerMeasure>();
            meas.agent = agent;
            meas.episodes = 8;
            meas.episodeSeconds = 15f;
            L("режим ИЗМЕРЕНИЯ: 8 эпизодов");
        }
        else if (meas != null) UnityEngine.Object.DestroyImmediate(meas);

        var hud = live.GetComponent<RoxyWalkerHud>();
        if (!trainMode && !withMeasure)
        {
            if (hud == null) hud = live.AddComponent<RoxyWalkerHud>();
            hud.agent = agent;
            L("HUD добавлен (клавиши 1/2/3 — целевая скорость)");
        }
        else if (hud != null) UnityEngine.Object.DestroyImmediate(hud);

        SetupCamera(live.transform);

        string dst = trainMode ? TrainScene : MeasureScene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, dst);
        AssetDatabase.Refresh();
        L($"сцена сохранена: {dst}");
        return 0;
    }

    static void SetupCamera(Transform live)
    {
        var cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        // камера сбоку-сзади и ЧУТЬ СЛЕДИТ, иначе уходящая фигура выходит из кадра
        cam.transform.position = live.position + new Vector3(-3.4f, 1.9f, -2.6f);
        cam.transform.LookAt(live.position + Vector3.up * 0.95f);
        cam.fieldOfView = 58f;
        var follow = cam.GetComponent<RoxyWalkerCamera>();
        if (follow == null) follow = cam.gameObject.AddComponent<RoxyWalkerCamera>();
        follow.target = live;
        follow.offset = new Vector3(-3.4f, 1.9f, -2.6f);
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
