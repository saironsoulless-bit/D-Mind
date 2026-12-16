using System;
using System.IO;
using System.Text;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СБОРЩИК DEEPMIMIC: сцена с Клоном-эталоном + PPO.
///
/// Основа — Stage18_Clone.unity, где уже собраны ROXY_MASTER (физическая
/// Roxy) и ROXY_CLONE (эталон на клипе). Старый RoxyCloneDemo удаляется:
/// он захватывает сцену для демонстраций и мешает обучению.
/// </summary>
public static class RoxyMimicBuild
{
    const string SrcScene = "Assets/Scenes/Stage18_Clone.unity";
    const string TrainScene = "Assets/Scenes/StageMimic_Train.unity";
    const string MeasureScene = "Assets/Scenes/StageMimic_Measure.unity";

    const string TrainOutDir = @"C:\SAIRON\RoxyBase\StageMimic_Train";
    const string MeasureOutDir = @"C:\SAIRON\RoxyBase\StageMimic_Measure";
    const string DocsDir = @"C:\SAIRON\RoxyBase\Docs";

    public const string BehaviorName = "RoxyMimic";

    static readonly StringBuilder Log = new StringBuilder();
    static void L(string s) { Log.AppendLine(s); Debug.Log("[MIMICBUILD] " + s); }

    static void Finish(int code)
    {
        Directory.CreateDirectory(DocsDir);
        File.WriteAllText(Path.Combine(DocsDir, "mimic_build.log"), Log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    static string ArgValue(string key)
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++)
            if (a[i] == key) return a[i + 1];
        return null;
    }

    [MenuItem("RoxyMimic/1. Собрать сцену обучения")]
    public static void SceneOnly() { Finish(BuildScene(trainMode: true)); }

    [MenuItem("RoxyMimic/2. Собрать плеер обучения")]
    public static void BuildTrain()
    {
        int c = BuildScene(trainMode: true);
        if (c == 0) c = BuildPlayer(TrainScene, TrainOutDir, "RoxyMimicTrain.exe");
        Finish(c);
    }

    [MenuItem("RoxyMimic/3. Собрать плеер просмотра (-model)")]
    public static void BuildView()
    {
        string model = ArgValue("-model");
        if (string.IsNullOrEmpty(model) || !File.Exists(model))
        { L($"МОДЕЛИ НЕТ: '{model}'"); Finish(1); return; }

        Directory.CreateDirectory("Assets/MLModels");
        string dst = "Assets/MLModels/" + Path.GetFileName(model);
        File.Copy(model, dst, true);
        AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
        L($"модель: {dst}");

        int c = BuildScene(trainMode: false, modelAssetPath: dst, withMeasure: false);
        if (c == 0) c = BuildPlayer(MeasureScene, MeasureOutDir, "RoxyMimicView.exe");
        Finish(c);
    }

    [MenuItem("RoxyMimic/4. Собрать измеритель (-model)")]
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
        if (c == 0) c = BuildPlayer(MeasureScene, MeasureOutDir + "_m", "RoxyMimicMeasure.exe");
        Finish(c);
    }

    static int BuildScene(bool trainMode, string modelAssetPath = null, bool withMeasure = false)
    {
        Log.Clear();
        L($"# DEEPMIMIC {DateTime.Now:yyyy-MM-dd HH:mm:ss} train={trainMode} measure={withMeasure}");

        if (!File.Exists(SrcScene)) { L($"нет сцены {SrcScene}"); return 1; }

        var scene = EditorSceneManager.OpenScene(SrcScene, OpenSceneMode.Single);
        var live = GameObject.Find("ROXY_MASTER");
        var cloneGO = GameObject.Find("ROXY_CLONE");
        if (live == null) { L("нет ROXY_MASTER"); return 1; }
        if (cloneGO == null) { L("нет ROXY_CLONE"); return 1; }

        live.name = "ROXY_MIMIC";

        var rig = live.GetComponent<RagdollRig>();
        var mus = live.GetComponent<RoxyMuscles>();
        var bal = live.GetComponent<RoxyBalance>();
        var cord = live.GetComponent<RoxySpinalCord>();
        var clone = cloneGO.GetComponent<RoxyClone>();
        var motion = cloneGO.GetComponent<KinematicRootMotion>();

        L($"компоненты: rig={rig != null} mus={mus != null} bal={bal != null} " +
          $"cord={cord != null} clone={clone != null} motion={motion != null}");
        if (rig == null || mus == null || bal == null || clone == null)
        { L("не хватает компонентов"); return 1; }

        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        // Клон: клип, источник позы, движение
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            "Assets/Roxy/Clips/CLONE_Walk_Loop.anim");
        if (clip != null) { clone.walkClip = clip; L($"клип Клона: {clip.name} ({clip.length:F2} с)"); }
        else L("КЛИП НЕ НАЙДЕН — Клон не поедет");

        clone.sourceRoot = rig.pelvis != null ? rig.pelvis.root : live.transform;
        clone.startDelay = 0f;
        clone.blendTime = 0f;
        clone.running = true;
        clone.Build();

        if (motion != null)
        {
            motion.moving = true;
            motion.speed = 1.15f;
            motion.loopDistance = 0f;          // не телепортировать назад
            motion.direction = Vector3.forward; // трасса должна идти по +Z
            L($"движение Клона: {motion.speed:F2} м/с по {motion.direction}, без возврата");
        }

        rig.SetFrozen(false);
        if (cord != null) { cord.active = false; L("RoxySpinalCord выключен"); }

        var drv = live.GetComponent<RoxyDriver>();
        if (drv != null) { UnityEngine.Object.DestroyImmediate(drv); L("RoxyDriver УДАЛЁН"); }

        foreach (var old in live.GetComponents<RoxyAgent>()) UnityEngine.Object.DestroyImmediate(old);
        var demo = live.GetComponent<RoxyDemoDriver>();
        if (demo != null) UnityEngine.Object.DestroyImmediate(demo);
        var cdemo = cloneGO.GetComponent<RoxyCloneDemo>();
        if (cdemo != null) { UnityEngine.Object.DestroyImmediate(cdemo); L("RoxyCloneDemo удалён"); }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Time.fixedDeltaTime = 1f / 60f;
        L($"физика: {Physics.simulationMode}, грав {Physics.gravity.y:F2}, dt {Time.fixedDeltaTime:F4}");

        // ---- АГЕНТ ----
        var agent = live.GetComponent<RoxyMimicAgent>();
        if (agent == null) agent = live.AddComponent<RoxyMimicAgent>();
        agent.rig = rig;
        agent.muscles = mus;
        agent.balance = bal;
        agent.clone = clone;
        agent.episodeSeconds = 10f;
        agent.hipFwdDeg = 60f;
        agent.kneeFwdDeg = 80f;
        agent.ankleFwdDeg = 35f;
        agent.legSideDeg = 25f;
        agent.pushStartStep = 400000;
        agent.pushFullStep = 2000000;
        L($"агент: размах бедро {agent.hipFwdDeg:F0}°, колено {agent.kneeFwdDeg:F0}°, " +
          $"стопа {agent.ankleFwdDeg:F0}°, вбок {agent.legSideDeg:F0}°");

        // ---- BehaviorParameters: размеры ИЗ КОДА ----
        var bp = live.GetComponent<BehaviorParameters>();
        if (bp == null) bp = live.AddComponent<BehaviorParameters>();
        bp.BehaviorName = BehaviorName;
        bp.BehaviorType = trainMode ? BehaviorType.Default : BehaviorType.InferenceOnly;
        bp.BrainParameters.VectorObservationSize = RoxyMimicAgent.ObsSize;
        bp.BrainParameters.NumStackedVectorObservations = 1;
        bp.BrainParameters.ActionSpec =
            Unity.MLAgents.Actuators.ActionSpec.MakeContinuous(RoxyMimicAgent.ActionSize);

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

        // Измеритель
        var meas = live.GetComponent<RoxyMimicMeasure>();
        if (withMeasure)
        {
            if (meas == null) meas = live.AddComponent<RoxyMimicMeasure>();
            meas.agent = agent;
            meas.episodes = 8;
            meas.episodeSeconds = 10f;
            L("режим ИЗМЕРЕНИЯ: 8 эпизодов");
        }
        else if (meas != null) UnityEngine.Object.DestroyImmediate(meas);

        // Камера сбоку, видит обе фигуры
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
        cam.transform.position = p + new Vector3(3.6f, 1.9f, -2.6f);
        cam.transform.LookAt(p + Vector3.up * 0.95f);
        cam.fieldOfView = 58f;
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
