using System;
using System.IO;
using System.Text;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СБОРЩИК ГЕЙТА: чистая сцена из BASE-MLAGENTS + PPO, только ноги.
///
/// Исходная сцена — Stage15_Ragdoll.unity из чистого отката. В ней уже есть
/// ROXY_MASTER с RagdollRig, RoxyMuscles, RoxyBalance и RoxySpinalCord.
/// Ничего из прошлых экспериментов (CPG, Command-based, Mimic) сюда не
/// попадает: их нет в откаченном дереве вообще.
///
/// Размер наблюдений и действий берётся ИЗ КОДА агента, а не вписывается
/// руками: расхождение этих чисел — причина «сеть не учится», которая
/// в прошлых итерациях останавливала 50 прогонов незамеченной.
/// </summary>
public static class RoxyGateBuild
{
    const string SrcScene = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string TrainScene = "Assets/Scenes/StageGate_Train.unity";
    const string MeasureScene = "Assets/Scenes/StageGate_Measure.unity";

    const string TrainOutDir = @"C:\SAIRON\RoxyBase\StageGate_Train";
    const string MeasureOutDir = @"C:\SAIRON\RoxyBase\StageGate_Measure";
    const string DocsDir = @"C:\SAIRON\RoxyBase\Docs";

    public const string BehaviorName = "RoxyGate";

    static readonly StringBuilder Log = new StringBuilder();
    static void L(string s) { Log.AppendLine(s); Debug.Log("[GATEBUILD] " + s); }

    static void Finish(int code)
    {
        Directory.CreateDirectory(DocsDir);
        File.WriteAllText(Path.Combine(DocsDir, "gate_build.log"), Log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    [MenuItem("RoxyGate/1. Собрать сцену гейта")]
    public static void SceneOnly()
    {
        Finish(BuildScene(trainMode: true));
    }

    [MenuItem("RoxyGate/2. Собрать плеер обучения (гейт)")]
    public static void BuildTrain()
    {
        int c = BuildScene(trainMode: true);
        if (c == 0) c = BuildPlayer(TrainScene, TrainOutDir, "RoxyGateTrain.exe");
        Finish(c);
    }

    [MenuItem("RoxyGate/3. Собрать измеритель гейта (-model)")]
    public static void BuildMeasure()
    {
        string model = ArgValue("-model");
        if (string.IsNullOrEmpty(model) || !File.Exists(model))
        {
            L($"МОДЕЛИ НЕТ: '{model}'");
            Finish(1);
            return;
        }

        Directory.CreateDirectory("Assets/MLModels");
        string dst = "Assets/MLModels/" + Path.GetFileName(model);
        File.Copy(model, dst, true);
        AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
        L($"модель скопирована: {dst}");

        int c = BuildScene(trainMode: false, modelAssetPath: dst);
        if (c == 0) c = BuildPlayer(MeasureScene, MeasureOutDir, "RoxyGateMeasure.exe");
        Finish(c);
    }

    static string ArgValue(string key)
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++)
            if (a[i] == key) return a[i + 1];
        return null;
    }

    /// <summary>
    /// ПРОВЕРКА ЗДОРОВЬЯ СРЕДЫ: агент без сети, действия = 0.
    /// Если терминаторы срабатывают при неподвижных ногах, значит среда
    /// нездорова (луч не видит пол, пороги неверные) — и обучать нельзя.
    /// </summary>
    [MenuItem("RoxyGate/4. Проверка среды: нули, без сети")]
    public static void BuildZeroCheck()
    {
        int c = BuildScene(trainMode: false, heuristic: true);
        if (c == 0) c = BuildPlayer(MeasureScene, MeasureOutDir + "_zero", "RoxyGateZero.exe");
        Finish(c);
    }

    static int BuildScene(bool trainMode, bool heuristic = false, string modelAssetPath = null)
    {
        Log.Clear();
        L($"# ГЕЙТ СРЕДЫ {DateTime.Now:yyyy-MM-dd HH:mm:ss} train={trainMode}");

        if (!File.Exists(SrcScene)) { L($"нет сцены {SrcScene}"); return 1; }

        var scene = EditorSceneManager.OpenScene(SrcScene, OpenSceneMode.Single);
        var live = GameObject.Find("ROXY_MASTER");
        if (live == null) { L("нет ROXY_MASTER"); return 1; }

        var rig = live.GetComponent<RagdollRig>();
        var mus = live.GetComponent<RoxyMuscles>();
        var bal = live.GetComponent<RoxyBalance>();
        var cord = live.GetComponent<RoxySpinalCord>();
        L($"компоненты: rig={rig != null} muscles={mus != null} balance={bal != null} cord={cord != null}");
        if (rig == null || mus == null || bal == null) { L("не хватает компонентов"); return 1; }

        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        L($"мышц {mus.Count}, костей {rig.bones.Length}");

        rig.SetFrozen(false);
        if (cord != null) { cord.active = false; L("RoxySpinalCord выключен"); }

        // Драйвер УДАЛИТЬ: его Awake ставит SimulationMode.Script ДАЖЕ у
        // выключенного компонента, и тогда физику никто не шагает — тело
        // замирает, что выглядит как идеальная стойка.
        var drv = live.GetComponent<RoxyDriver>();
        if (drv != null) { UnityEngine.Object.DestroyImmediate(drv); L("RoxyDriver УДАЛЁН"); }

        // Убрать всё, что могло остаться от старых агентов
        foreach (var a in live.GetComponents<RoxyAgent>()) UnityEngine.Object.DestroyImmediate(a);
        var dd = live.GetComponent<RoxyDemoDriver>();
        if (dd != null) UnityEngine.Object.DestroyImmediate(dd);

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Time.fixedDeltaTime = 1f / 60f;
        L($"физика: {Physics.simulationMode}, грав {Physics.gravity.y:F2}, dt {Time.fixedDeltaTime:F4}");

        // ---- АГЕНТ ГЕЙТА ----
        var agent = live.GetComponent<RoxyGateAgent>();
        if (agent == null) agent = live.AddComponent<RoxyGateAgent>();
        agent.rig = rig;
        agent.muscles = mus;
        agent.balance = bal;
        agent.episodeSeconds = 15f;
        agent.targetHoldSeconds = 10f;
        agent.maxTiltDeg = 25f;

        // ---- BEHAVIOR PARAMETERS: числа ИЗ КОДА ----
        var bp = live.GetComponent<BehaviorParameters>();
        if (bp == null) bp = live.AddComponent<BehaviorParameters>();
        bp.BehaviorName = BehaviorName;
        bp.BehaviorType = heuristic ? BehaviorType.HeuristicOnly
                         : (trainMode ? BehaviorType.Default : BehaviorType.InferenceOnly);
        bp.BrainParameters.VectorObservationSize = RoxyGateAgent.ObsSize;
        bp.BrainParameters.NumStackedVectorObservations = 1;
        bp.BrainParameters.ActionSpec =
            Unity.MLAgents.Actuators.ActionSpec.MakeContinuous(RoxyGateAgent.ActionSize);

        if (!trainMode && !heuristic && !string.IsNullOrEmpty(modelAssetPath))
        {
            var m = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>(modelAssetPath);
            if (m == null) { L($"не смог загрузить модель {modelAssetPath}"); return 1; }
            bp.Model = m;
            L($"модель: {modelAssetPath}");
        }
        else bp.Model = null;

        L($"BehaviorParameters: имя={bp.BehaviorName}, тип={bp.BehaviorType}, " +
          $"наблюдений={bp.BrainParameters.VectorObservationSize}, " +
          $"действий={bp.BrainParameters.ActionSpec.NumContinuousActions}");

        var req = live.GetComponent<DecisionRequester>();
        if (req == null) req = live.AddComponent<DecisionRequester>();
        req.DecisionPeriod = 1;
        req.TakeActionsBetweenDecisions = true;

        var rec = live.GetComponent<Unity.MLAgents.Demonstrations.DemonstrationRecorder>();
        if (rec != null) UnityEngine.Object.DestroyImmediate(rec);

        // ---- измеритель только в плеере замера ----
        var meas = live.GetComponent<RoxyGateMeasure>();
        if (trainMode)
        {
            if (meas != null) UnityEngine.Object.DestroyImmediate(meas);
        }
        else
        {
            if (meas == null) meas = live.AddComponent<RoxyGateMeasure>();
            meas.agent = agent;
            meas.episodes = 8;
            meas.episodeSeconds = 15f;
            meas.targetHold = 10f;
            L("режим ИЗМЕРЕНИЯ: 8 эпизодов, порог 10 с");
        }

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
        cam.transform.position = live.position + new Vector3(3.2f, 1.8f, -2.4f);
        cam.transform.LookAt(live.position + Vector3.up * 0.95f);
        cam.fieldOfView = 55f;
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
