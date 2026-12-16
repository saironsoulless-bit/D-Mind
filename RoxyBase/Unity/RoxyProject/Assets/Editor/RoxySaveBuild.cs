using System;
using System.IO;
using System.Text;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СБОРЩИК ЭТАПА «СПАСАТЕЛЬНЫЙ ШАГ»: стойка + внешние удары шарами.
///
/// ИМЯ ПОВЕДЕНИЯ ОСТАВЛЕНО "RoxyGate" НАМЕРЕННО.
/// Мы стартуем не с нуля, а с чекпоинта Гейта (стойка 15 с, 0 падений).
/// mlagents грузит веса из checkpoint.pt по имени поведения, поэтому если
/// переименовать поведение, веса молча не загрузятся и обучение начнётся
/// с нуля — то есть потеряется база, которую заказчик просил сохранить.
/// Контракт тот же: наблюдений 32, действий 12.
///
/// Что добавляется в сцену:
///   • RoxySaveAgent вместо агента Гейта (спасение + возврат);
///   • BallShooter — шары разного веса с разных направлений сферы;
///   • ослабление лодыжки (RoxyMuscles.ankleForceScale = 0.4) — в компоненте
///     мышц, чтобы награда и физика видели одно и то же.
/// </summary>
public static class RoxySaveBuild
{
    const string SrcScene = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string TrainScene = "Assets/Scenes/StageSave_Train.unity";
    const string MeasureScene = "Assets/Scenes/StageSave_Measure.unity";

    const string TrainOutDir = @"C:\SAIRON\RoxyBase\StageSave_Train";
    const string MeasureOutDir = @"C:\SAIRON\RoxyBase\StageSave_Measure";
    const string ViewOutDir = @"C:\SAIRON\RoxyBase\StageSave_View";
    const string DocsDir = @"C:\SAIRON\RoxyBase\Docs";

    public const string BehaviorName = "RoxyGate";

    static readonly StringBuilder Log = new StringBuilder();
    static void L(string s) { Log.AppendLine(s); Debug.Log("[SAVEBUILD] " + s); }

    static void Finish(int code)
    {
        Directory.CreateDirectory(DocsDir);
        File.WriteAllText(Path.Combine(DocsDir, "save_build.log"), Log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    static string ArgValue(string key)
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
        return null;
    }

    [MenuItem("RoxySave/1. Собрать плеер обучения")]
    public static void BuildTrain()
    {
        int c = BuildScene(trainMode: true);
        if (c == 0) c = BuildPlayer(TrainScene, TrainOutDir, "RoxySaveTrain.exe");
        Finish(c);
    }

    [MenuItem("RoxySave/2. Собрать измеритель (-model)")]
    public static void BuildMeasure()
    {
        string model = ArgValue("-model");
        int c = PrepareModel(model);
        if (c == 0) c = BuildScene(trainMode: false, modelAssetPath: "Assets/MLModels/" + Path.GetFileName(model), withMeasure: true);
        if (c == 0) c = BuildPlayer(MeasureScene, MeasureOutDir, "RoxySaveMeasure.exe");
        Finish(c);
    }

    [MenuItem("RoxySave/3. Собрать просмотр (-model)")]
    public static void BuildView()
    {
        string model = ArgValue("-model");
        int c = PrepareModel(model);
        if (c == 0) c = BuildScene(trainMode: false, modelAssetPath: "Assets/MLModels/" + Path.GetFileName(model), withMeasure: false);
        if (c == 0) c = BuildPlayer(MeasureScene, ViewOutDir, "RoxySaveView.exe");
        Finish(c);
    }

    static int PrepareModel(string model)
    {
        if (string.IsNullOrEmpty(model) || !File.Exists(model))
        { L($"МОДЕЛИ НЕТ: '{model}'"); return 1; }
        Directory.CreateDirectory("Assets/MLModels");
        string dst = "Assets/MLModels/" + Path.GetFileName(model);
        File.Copy(model, dst, true);
        AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
        L($"модель: {dst}");
        return 0;
    }

    static int BuildScene(bool trainMode, string modelAssetPath = null, bool withMeasure = false)
    {
        Log.Clear();
        L($"# SAVE (спасательный шаг) {DateTime.Now:yyyy-MM-dd HH:mm:ss} " +
          $"train={trainMode} measure={withMeasure}");

        if (!File.Exists(SrcScene)) { L($"нет сцены {SrcScene}"); return 1; }

        var scene = EditorSceneManager.OpenScene(SrcScene, OpenSceneMode.Single);
        var live = GameObject.Find("ROXY_MASTER");
        if (live == null) { L("нет ROXY_MASTER"); return 1; }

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

        // ВСЁ ЛИШНЕЕ — ВОН. Иначе два агента пишут награды в одно поведение
        // и обучение превращается в шум.
        foreach (var a in live.GetComponents<RoxyAgent>()) UnityEngine.Object.DestroyImmediate(a);
        foreach (var a in live.GetComponents<RoxyWalkerAgent>()) UnityEngine.Object.DestroyImmediate(a);
        foreach (var a in live.GetComponents<RoxySaveAgent>()) UnityEngine.Object.DestroyImmediate(a);
        var gate = live.GetComponent<RoxyGateAgent>();
        if (gate != null) UnityEngine.Object.DestroyImmediate(gate);

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Time.fixedDeltaTime = 1f / 60f;
        L($"физика: {Physics.simulationMode}, dt {Time.fixedDeltaTime:F4}");

        // ---- ОСЛАБЛЕНИЕ ЛОДЫЖКИ (ТЗ: 40%) ----
        mus.ankleForceScale = 0.4f;
        L($"лодыжка ослаблена до {mus.ankleForceScale:P0} силы " +
          $"(было {RoxyMuscles.ForceFor("ankle")} -> {RoxyMuscles.ForceFor("ankle") * mus.ankleForceScale})");

        // ---- АГЕНТ ----
        var agent = live.AddComponent<RoxySaveAgent>();
        agent.rig = rig;
        agent.muscles = mus;
        agent.balance = bal;
        agent.episodeSeconds = 15f;
        agent.maxTiltDeg = 25f;

        // ---- ШУТЕР ШАРОВ ----
        var shooterGo = GameObject.Find("BallShooter");
        if (shooterGo == null) shooterGo = new GameObject("BallShooter");
        var shooter = shooterGo.GetComponent<BallShooter>();
        if (shooter == null) shooter = shooterGo.AddComponent<BallShooter>();
        shooter.target = live.transform;
        Transform chest = null;
        foreach (var t in live.GetComponentsInChildren<Transform>(true))
            if (t.name == "Chest") { chest = t; break; }
        shooter.aimAt = chest;
        agent.shooter = shooter;
        L($"шутер: цель={shooter.target.name}, прицел={(chest != null ? chest.name : "таз")}, " +
          $"масса {shooter.ballMassMin}-{shooter.ballMassMax} кг, " +
          $"интервал {shooter.minInterval}-{shooter.maxInterval} с");

        // ---- BEHAVIOR PARAMETERS ----
        var bp = live.GetComponent<BehaviorParameters>();
        if (bp == null) bp = live.AddComponent<BehaviorParameters>();
        bp.BehaviorName = BehaviorName;
        bp.BehaviorType = trainMode ? BehaviorType.Default : BehaviorType.InferenceOnly;
        bp.BrainParameters.VectorObservationSize = RoxySaveAgent.ObsSize;
        bp.BrainParameters.NumStackedVectorObservations = 1;
        bp.BrainParameters.ActionSpec =
            Unity.MLAgents.Actuators.ActionSpec.MakeContinuous(RoxySaveAgent.ActionSize);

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

        // ---- измеритель / HUD ----
        var meas = live.GetComponent<RoxySaveMeasure>();
        if (withMeasure)
        {
            if (meas == null) meas = live.AddComponent<RoxySaveMeasure>();
            meas.agent = agent;
            meas.shooter = shooter;
            meas.episodes = 10;
            meas.episodeSeconds = 15f;
            L("режим ИЗМЕРЕНИЯ: 10 эпизодов с шарами");
        }
        else if (meas != null) UnityEngine.Object.DestroyImmediate(meas);

        var hud = live.GetComponent<RoxySaveHud>();
        if (!trainMode && !withMeasure)
        {
            if (hud == null) hud = live.AddComponent<RoxySaveHud>();
            hud.agent = agent;
            hud.shooter = shooter;
            L("HUD добавлен");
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
        // отходим дальше: шары летят сферой радиусом 4-7 м и должны быть в кадре
        cam.transform.position = live.position + new Vector3(-4.6f, 2.8f, -5.2f);
        cam.transform.LookAt(live.position + Vector3.up * 0.95f);
        cam.fieldOfView = 62f;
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
