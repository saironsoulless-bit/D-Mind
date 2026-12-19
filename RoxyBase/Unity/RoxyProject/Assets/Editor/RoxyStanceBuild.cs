using System;
using System.IO;
using System.Text;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СБОРЩИК ЭТАПА «ЧИСТАЯ СТОЙКА ПОД УДАРАМИ».
///
/// Откат к Гейту: поведение называется "RoxyGate" и контракт тот же
/// (32 наблюдения / 12 действий), чтобы --initialize-from=gate3 загрузил
/// проверенную стойку (15 с, 0 падений, наклон 2°, обе стопы на полу).
///
/// Из награды УБРАНО всё, что толкает политику не двигать ногами:
/// никаких штрафов за каденцию, двойную опору, скольжение, никаких бонусов
/// за шаг и «качество» шага. Осталось ровно одно: высота таза +
/// вертикальность торса за секунду, и −1 за падение.
/// </summary>
public static class RoxyStanceBuild
{
    const string SrcScene = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string TrainScene = "Assets/Scenes/StageStance_Train.unity";
    const string MeasureScene = "Assets/Scenes/StageStance_Measure.unity";

    const string TrainOutDir = @"C:\SAIRON\RoxyBase\StageStance_Train";
    const string MeasureOutDir = @"C:\SAIRON\RoxyBase\StageStance_Measure";
    const string ViewOutDir = @"C:\SAIRON\RoxyBase\StageStance_View";
    const string DocsDir = @"C:\SAIRON\RoxyBase\Docs";

    public const string BehaviorName = "RoxyStance";

    static readonly StringBuilder Log = new StringBuilder();
    static void L(string s) { Log.AppendLine(s); Debug.Log("[STBUILD] " + s); }

    static void Finish(int code)
    {
        Directory.CreateDirectory(DocsDir);
        File.WriteAllText(Path.Combine(DocsDir, "stance_build.log"), Log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    static string ArgValue(string key)
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
        return null;
    }

    [MenuItem("RoxyStance/1. Собрать плеер обучения")]
    public static void BuildTrain()
    {
        int c = BuildScene(true);
        if (c == 0) c = BuildPlayer(TrainScene, TrainOutDir, "RoxyStanceTrain.exe");
        Finish(c);
    }

    [MenuItem("RoxyStance/2. Собрать измеритель (-model)")]
    public static void BuildMeasure()
    {
        string model = ArgValue("-model");
        int c = PrepareModel(model);
        if (c == 0) c = BuildScene(false, "Assets/MLModels/" + Path.GetFileName(model), true);
        if (c == 0) c = BuildPlayer(MeasureScene, MeasureOutDir, "RoxyStanceMeasure.exe");
        Finish(c);
    }

    [MenuItem("RoxyStance/5. Собрать «нулевой» замер (без сети)")]
    public static void BuildMeasureZero()
    {
        int c = BuildScene(false, null, true, heuristic: true);
        if (c == 0) c = BuildPlayer(MeasureScene, MeasureOutDir + "_zero", "RoxyStanceMeasureZero.exe");
        Finish(c);
    }

    [MenuItem("RoxyStance/6. Собрать демо «бессознательный рэгдолл»")]
    public static void BuildRagdollDemo()
    {
        int c = BuildScene(false, null, false, heuristic: true, withRagdollDemo: true);
        if (c == 0) c = BuildPlayer(MeasureScene, ViewOutDir, "RoxyRagdollDemo.exe");
        Finish(c);
    }

    [MenuItem("RoxyStance/4. Собрать «нулевую» стойку (без сети)")]
    public static void BuildZero()
    {
        int c = BuildScene(false, null, false, heuristic: true);
        if (c == 0) c = BuildPlayer(MeasureScene, ViewOutDir, "RoxyStanceView.exe");
        Finish(c);
    }

    // ---- ПЛЕЕР «ЭТАЛОННАЯ ПОЗА»: мышцы держат позу покоя, ноги на ширину плеч ----
    [MenuItem("RoxyStance/8. Плеер эталонной позы (REF_A)")]
    public static void BuildRefPoseView()
    {
        int c = BuildScene(false, null, false, heuristic: true);
        if (c == 0)
        {
            var live = GameObject.Find("ROXY_MASTER");
            // ВАЖНО: агент в сцене делает RelaxAll/сброс позы каждый эпизод —
            // из-за него эталонная поза складывалась в рэгдолл. Убираем агента
            // и DecisionRequester: в этом плеере позу держит только RoxyHoldPose.
            // агент может сидеть и на дочернем объекте — вычищаем ПО ВСЕЙ СЦЕНЕ
            foreach (var a in UnityEngine.Object.FindObjectsByType<RoxyStanceAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(a);
            foreach (var dr in UnityEngine.Object.FindObjectsByType<Unity.MLAgents.DecisionRequester>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(dr);
            foreach (var bp in UnityEngine.Object.FindObjectsByType<Unity.MLAgents.Policies.BehaviorParameters>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(bp);
            var hp = live.AddComponent<RoxyHoldPose>();
            hp.muscles = live.GetComponent<RoxyMuscles>();
            hp.balance = live.GetComponent<RoxyBalance>();
            hp.rig = live.GetComponent<RagdollRig>();
            hp.stanceWidth = ArgValue("-w") != null ? float.Parse(ArgValue("-w"), System.Globalization.CultureInfo.InvariantCulture) : 0.228f;
            hp.captureTime = ArgValue("-ct") != null ? float.Parse(ArgValue("-ct"), System.Globalization.CultureInfo.InvariantCulture) : 0f;
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            L($"ЭТАЛОННАЯ ПОЗА: stanceWidth={hp.stanceWidth}, мышцы держат позу покоя");
            c = BuildPlayer(MeasureScene, ViewOutDir, "RoxyRefPoseView.exe");
        }
        Finish(c);
    }

    // ---- ОТДЕЛЬНЫЙ ПЛЕЕР «КЛОН: ТОЛЬКО IDLE» ----
    // Сцена-донор Stage12_Master (там рабочий ретаргет RoxyAnimPlayer), но:
    //  - оставляем ОДИН Human-клип IDLE (T-Pose@Dwarf Idle.fbx);
    //  - RoxyIdleOnly фиксирует источник Human и клип 0, блокирует переключения.
    [MenuItem("RoxyStance/9. Плеер клона: только IDLE")]
    public static void BuildCloneIdleView()
    {
        Log.Clear();
        L($"# КЛОН ТОЛЬКО IDLE {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        try
        {
            Directory.CreateDirectory("Assets/Roxy/Animations/FBX");
            string fbxDst = "Assets/Roxy/Animations/FBX/H_Dwarf_Idle.fbx";
            string fbxSrc = @"C:\SAIRON\Roxy\Animations\T-Pose@Dwarf Idle.fbx";
            if (!File.Exists(fbxDst) && File.Exists(fbxSrc)) File.Copy(fbxSrc, fbxDst, true);
            AssetDatabase.Refresh();
            AnimationClip idle = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbxDst))
            {
                var cl = o as AnimationClip;
                if (cl != null && !cl.name.StartsWith("__preview")) { idle = cl; break; }
            }
            if (idle == null) { L("не нашли AnimationClip IDLE в " + fbxDst); Finish(1); return; }
            L($"клип IDLE: {idle.name}, длина {idle.length:F2} с");

            const string srcScene = "Assets/Scenes/Stage12_Master.unity";
            EditorSceneManager.OpenScene(srcScene, OpenSceneMode.Single);
            var player = UnityEngine.Object.FindFirstObjectByType<RoxyAnimPlayer>();
            if (player == null) { L("нет RoxyAnimPlayer в Stage12_Master"); Finish(1); return; }
            var io = player.gameObject.AddComponent<RoxyIdleOnly>();
            io.player = player;
            io.idleClip = idle;

            const string outScene = "Assets/Scenes/CloneIdleOnly.unity";
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), outScene);
            int c = BuildPlayer(outScene, @"C:\SAIRON\RoxyBase\Players\ROXY_CLONE_IDLE", "RoxyCloneIdleOnly.exe");
            Finish(c);
        }
        catch (System.Exception e) { L("ОШИБКА: " + e.Message); Finish(1); }
    }
    [MenuItem("RoxyStance/3. Собрать просмотр (-model)")]
    public static void BuildView()
    {
        string model = ArgValue("-model");
        int c = PrepareModel(model);
        if (c == 0) c = BuildScene(false, "Assets/MLModels/" + Path.GetFileName(model), false);
        if (c == 0) c = BuildPlayer(MeasureScene, ViewOutDir, "RoxyStanceView.exe");
        Finish(c);
    }

    // ---- ПЛЕЕР «RAN 21c LIVE»: длинный эпизод (60 с) + переключение позы [ / ] ----
    public static void BuildViewLive()
    {
        string model = ArgValue("-model");
        string secsArg = ArgValue("-secs");
        float secs = secsArg != null ? float.Parse(secsArg, System.Globalization.CultureInfo.InvariantCulture) : 60f;
        string outDir = ArgValue("-outdir") != null ? ArgValue("-outdir") : @"C:\SAIRON\RoxyBase\Players\ROXY_RAN21C_LIVE";
        int c = PrepareModel(model);
        if (c == 0) c = BuildScene(false, "Assets/MLModels/" + Path.GetFileName(model), false);
        if (c == 0)
        {
            var live = GameObject.Find("ROXY_MASTER");
            var ag = live != null ? live.GetComponent<RoxyStanceAgent>() : null;
            if (ag != null) { ag.episodeSeconds = secs; L($"ПЛЕЕР LIVE: эпизод {secs} с"); }
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            c = BuildPlayer(MeasureScene, outDir, "RoxyStanceView.exe");
        }
        Finish(c);
    }
    // ---- ШАГ 0: ПЛЕЕР ЧИСТОГО РЕФЕРЕНСА (без политики/физики): IDLE и WALK по клавишам ----
    [MenuItem("RoxyStance/10. Плеер чистого референса (IDLE/WALK)")]
    public static void BuildRefClipViewer()
    {
        Log.Clear();
        L($"# REF CLIP VIEWER {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        // сцена-донор: клон на её же теле (Stage18_Clone из RoxyBase или CloneIdleV2)
        string src = "Assets/Scenes/CloneIdleV2.unity";
        if (!File.Exists(src)) { L("нет " + src); Finish(1); return; }
        EditorSceneManager.OpenScene(src, OpenSceneMode.Single);
        var clone = GameObject.Find("ROXY_CLONE_IDLE");
        if (clone == null) { L("нет ROXY_CLONE_IDLE"); Finish(1); return; }
        // убираем проигрыватель клипа клона, ставим наш вьюер
        foreach (var p in clone.GetComponents<RoxyIdleClonePlayer>()) UnityEngine.Object.DestroyImmediate(p);
        // ВАЖНО: Animator на клоне перебивает localRotation каждый кадр — глушим его,
        // иначе вьюер показывает не клип, а контроллер (в логе был наклон 23°).
        foreach (var an in clone.GetComponentsInChildren<Animator>(true)) { an.enabled = false; L("Animator клона выключен: " + an.gameObject.name); }
        var v = clone.GetComponent<RoxyRefClipViewer>();
        if (v == null) v = clone.AddComponent<RoxyRefClipViewer>();
        v.rigRoot = clone.transform;
        v.logPath = @"C:\SAIRON\RoxyBase\Docs\ref_clip_viewer.log";
        L($"вьюер на {clone.name}: костей {clone.GetComponentsInChildren<Transform>(true).Length}");
        string outScene = "Assets/Scenes/RefClipViewer.unity";
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), outScene);
        int c = BuildPlayer(outScene, @"C:\SAIRON\RoxyBase\Players\ROXY_REF_CLIPS", "RoxyRefClips.exe");
        Finish(c);
    }
    static int PrepareModel(string model)
    {
        if (string.IsNullOrEmpty(model) || !File.Exists(model))
        { L($"МОДЕЛИ НЕТ: '{model}'"); return 1; }
        Directory.CreateDirectory("Assets/MLModels");
        // .pt-чекпоинт для плеера не годится — Unity грузит только .onnx.
        // Ищем парный .onnx рядом (или с тем же именем шага).
        string dst = "Assets/MLModels/" + Path.GetFileName(model);
        if (!model.EndsWith(".onnx", System.StringComparison.OrdinalIgnoreCase))
        {
            string dir = Path.GetDirectoryName(model);
            string baseName = Path.GetFileNameWithoutExtension(model);
            string onnx = Path.Combine(dir, baseName + ".onnx");
            if (!File.Exists(onnx))
            {
                var cands = Directory.GetFiles(dir, "*.onnx");
                System.Array.Sort(cands);
                onnx = cands.Length > 0 ? cands[cands.Length - 1] : null;
            }
            if (onnx == null || !File.Exists(onnx)) { L($"НЕТ ONNX рядом с {model}"); return 1; }
            L($"взят onnx: {Path.GetFileName(onnx)}");
            model = onnx;
            dst = "Assets/MLModels/" + Path.GetFileName(model);
        }
        File.Copy(model, dst, true);
        AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
        L($"модель: {dst}");
        return 0;
    }

    static int BuildScene(bool trainMode, string modelAssetPath = null, bool withMeasure = false, bool heuristic = false, bool withRagdollDemo = false)
    {
        Log.Clear();
        L($"# STANCE {DateTime.Now:yyyy-MM-dd HH:mm:ss} train={trainMode} measure={withMeasure}");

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

        foreach (var a in live.GetComponents<RoxyAgent>()) UnityEngine.Object.DestroyImmediate(a);
        foreach (var a in live.GetComponents<RoxyWalkerAgent>()) UnityEngine.Object.DestroyImmediate(a);
        foreach (var a in live.GetComponents<RoxyGateAgent>()) UnityEngine.Object.DestroyImmediate(a);
        foreach (var a in live.GetComponents<RoxySaveAgent>()) UnityEngine.Object.DestroyImmediate(a);
        foreach (var a in live.GetComponents<RoxyCommandAgent>()) UnityEngine.Object.DestroyImmediate(a);
        foreach (var a in live.GetComponents<RoxyStanceAgent>()) UnityEngine.Object.DestroyImmediate(a);

        // команды от Command-based этапа тоже вон: здесь режим один
        foreach (var c in live.GetComponents<RoxyCommands>()) UnityEngine.Object.DestroyImmediate(c);

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Time.fixedDeltaTime = 1f / 60f;
        L($"физика: {Physics.simulationMode}, dt {Time.fixedDeltaTime:F4}");

        // ЛОДЫЖКА: 40 % на этапах стойки и ударов (ТЗ: не двигатель), но
        // 80 % на этапе шага. ЗАМЕР (rehearsal3-5): шаг есть, а на одной ноге
        // она валится (maxTilt 41°), потому что равновесие на одной опоре
        // держит именно голеностоп — и на 40 % силы его не хватает.
        // ---- ИСПРАВЛЕНИЕ МАСС (аудит mass_audit): человеческие пропорции головы ----
        // Голова+шея были 4.68% тела (норма 7.3-8.1%). Голова 3.86 -> 6.80 кг,
        // шея 1.05 -> 1.40 кг. Чтобы сумма осталась 105 кг, снимаем ту же массу
        // с ДЕКОРА (хвост), который не участвует ни в коллизиях, ни в управлении.
        if (ArgValue("-humanhead") == "1")
        {
            float added = 0f;
            var headT = FindDeep(rig.transform, "Head");
            var neckT = FindDeep(rig.transform, "Neck");
            if (headT != null)
            {
                var rbH = headT.GetComponent<Rigidbody>();
                if (rbH != null) { float d1 = 6.80f - rbH.mass; rbH.mass = 6.80f; added += d1; }
            }
            if (neckT != null)
            {
                var rbN = neckT.GetComponent<Rigidbody>();
                if (rbN != null) { float d2 = 1.40f - rbN.mass; rbN.mass = 1.40f; added += d2; }
            }
            // снимаем добавку с ДЕКОРА: хвост, затем волосы (вне коллизий и управления)
            float removed = 0f;
            for (int ti = 1; ti <= 5; ti++)
            {
                var tt = FindDeep(rig.transform, "Tail " + ti);
                if (tt == null) continue;
                var rbT = tt.GetComponent<Rigidbody>();
                if (rbT == null) continue;
                float take = Mathf.Min(rbT.mass - 0.05f, Mathf.Max(0f, added - removed));
                rbT.mass -= take; removed += take;
            }
            foreach (var nm in new[] { "Back Hair 1", "Back Hair 2", "Back Hair 3", "Back Hair 4", "Green Hair 1", "Green Hair 2", "Green Hair 3", "Green Hair 4" })
            {
                if (added - removed <= 0.01f) break;
                var th = FindDeep(rig.transform, nm); if (th == null) continue;
                var rbh = th.GetComponent<Rigidbody>(); if (rbh == null) continue;
                float take = Mathf.Min(rbh.mass - 0.02f, Mathf.Max(0f, added - removed));
                rbh.mass -= take; removed += take;
            }
            L($"МАССЫ: голова 6.80, шея 1.40 (+{added:F2} кг), снято с хвоста {removed:F2} кг");
        }

        mus.ankleForceScale = 0.4f;   // на этапе 3 поднимем ниже, когда stage известен
        L($"лодыжка {mus.ankleForceScale:P0} силы ({RoxyMuscles.ForceFor("ankle") * mus.ankleForceScale} Н)");

        var agent = live.AddComponent<RoxyStanceAgent>();
        agent.rig = rig; agent.muscles = mus; agent.balance = bal;
        agent.episodeSeconds = ArgValue("-epsecs") != null ? float.Parse(ArgValue("-epsecs"), System.Globalization.CultureInfo.InvariantCulture) : 15f;
        // ПОРОГ ПАДЕНИЯ: 65°, а не 40°. ЗАМЕР (solo1): все эпизоды кончались
        // ровно на 40° через 1.9 с — человеку такой наклон восстановим
        // (присед/шаг), а обучение обрывалось там, где стоит учиться выходить.
        agent.maxTiltDeg = 65f;
        // ПОРОГ ВЫСОТЫ = 0.40 (таз 0.346 м): в зонде падением считалось
        // 0.3 м ПАДЕНИЯ от старта (0.566), а агент обрывал эпизод уже на 0.476.
        // Из-за этого сеть не видела восстановления и училась только «до 2 с».
        agent.fallHeightFrac = 0.40f;
        // ЭТАП: переключается аргументом -stage 1|2
        //   1 = только стойка, шары выключены, награда только вертикальность
        //   2 = стойка + шары + спасение/возврат
        int stage = 1;
        {
            string s = ArgValue("-stage");
            if (!string.IsNullOrEmpty(s)) int.TryParse(s, out stage);
        }
        // ЛОДЫЖКА: 40 % на этапах стойки и ударов (ТЗ: не двигатель), но
        // 80 % на этапе шага. ЗАМЕР (rehearsal3-5): шаг есть, а на одной ноге
        // валится (maxTilt 41°) — равновесие на одной опоре держит
        // голеностоп, и на 40 % силы его не хватает.
        // РЕШЕНИЕ ЗАКАЗЧИКА (раунд 6): лодыжки ослабить, оставить рабочими
        // бёдра. ЗАМЕР: при 80 % лодыжка держит стойку «перекатом», стопы
        // едут 0.33 м/с, шага нет (lift 0.004 м). Поэтому на этапе шага
        // лодыжка 20 % + размах команды стопы 4°: перекатывать нечем.
        mus.ankleForceScale = 0.4f;
        mus.StanceAbduction = 20f;   // 0.25 м между стопами, без наложения (замер)
        L($"лодыжка {mus.ankleForceScale:P0} силы ({RoxyMuscles.ForceFor("ankle") * mus.ankleForceScale} Н)");

        agent.ballsEnabled = stage >= 2 && stage != 3;
        agent.rescueEnabled = stage >= 2;
        // этап 3 = репетиция шага без шаров, этап 2 = шары + спасение
        agent.rehearsal = stage == 3;
        // Костыль включается ТОЛЬКО при сборке обучения и только по флагу -crutch 1.
        agent.crutchLiftUnloaded = trainMode && ArgValue("-crutch") == "1";
        // ХОДУНКИ: только обучение этапа стойки, только по флагу -assist 1.
        // Для ПРОВЕРКИ ходулек их можно включить и в нулевом (без сети) плеере:
        // -assist 1 в любом режиме сборки.
        agent.assistEnabled = ArgValue("-assist") == "1";
        agent.compareStabilizer = ArgValue("-cmpstab") == "1";
        agent.actionDump = ArgValue("-actdump") == "1";
        // RAN19: новая награда — ЦМ над полигоном контактов + трекинг позы корпуса
        agent.ran19Reward = ArgValue("-ran19") == "1" || ArgValue("-clip") == "1";
        if (agent.ran19Reward)
        {
            agent.imitationEnabled = false; agent.assistEnabled = false;
            agent.poseWeight = 0f; agent.slipPenalty = 0f; agent.stanceWidthPenalty = 0f;
            agent.catchRateReward = 0f; agent.comStillRate = 0f; agent.widthReward = 0f;
            agent.uprightSharpReward = 0f; agent.balanceReward = 0f; agent.tiltSqPenalty = 0f;
            agent.comVelPenalty = 0f; agent.recoverNoPerturb = false;
            agent.perturbEnabled = false;
            agent.neckOmegaPenalty = 2.5f; agent.headTiltPenalty = 0.05f; agent.chestTiltPenalty = 0.02f;
            // RAN 21: цели — ЛОКАЛЬНЫЕ углы из логов, w_post=6.0
            agent.postReward = 6.0f;
            // RAN 21c: штраф за резкость УБРАН полностью (w_rate = 0).
            agent.actionRatePenalty = 0f;
            // RAN 22: клип IDLE (3 команды: REF_A / IDLE-лево / IDLE-право), 179 наблюдений
            agent.ran22Clip = ArgValue("-clip") == "1";
            // RAN 22b: PostureFit по всем 13 суставам + вес трекинга (по умолчанию 14)
            // включён флагом -postall 1 (или когда -wpost задан) — старое поведение без него.
            if (ArgValue("-postall") == "1") agent.poseAllJoints = true;
            if (ArgValue("-wpost") != null)
                agent.postReward = float.Parse(ArgValue("-wpost"), System.Globalization.CultureInfo.InvariantCulture);
            if (ArgValue("-rewardlog") == "1") agent.rewardLog = true;
            L($"RAN21: REF_A/REF_B локальные углы из логов 50/50; w_post={agent.postReward}; баланс {agent.supportReward}*exp(-20*d) + поза exp(-3*mean_err^2, head x2)");
        }
        // BC-политика в C# (обход ONNX): -bcweights <файл> [ -bcscale 1 ]
        {
            string wp = ArgValue("-bcweights");
            if (!string.IsNullOrEmpty(wp))
            {
                var bc = live.AddComponent<RoxyBcPolicy>();
                bc.weightsPath = wp;
                if (ArgValue("-bcscale") != null) bc.outputScale = float.Parse(ArgValue("-bcscale"), System.Globalization.CultureInfo.InvariantCulture);
                bc.Load();
                agent.externalPolicy = bc;
                L($"BC-политика в C# подключена: {wp}, outputScale={bc.outputScale}");
            }
        }
        // DAgger-разметка: только в замере/вью, по флагу -dagger <путь>
        {
            string dp = ArgValue("-dagger");
            if (!string.IsNullOrEmpty(dp))
            {
                var dmp = live.AddComponent<RoxyPolicyDump>();
                dmp.agent = agent; dmp.outPath = dp; dmp.append = true;
                L($"DAgger-разметка включена: {dp}");
            }
        }
        if (agent.compareStabilizer && live.GetComponent<RoxyStabilizer>() == null) live.AddComponent<RoxyStabilizer>();
        // ---- ФАЗА 2 (RAN2): чистая награда стойки по ТЗ ----
        // плотная: ЦМ над центром опоры + вертикальность + survival;
        // штрафы: резкость действий и скорости суставов; выход ЦМ за опору
        // реализован через balanceReward (b -> 0 вне опоры) и fallPenalty.
        // Учитель/поддержка/имитация/поза/скольжение/ширина — ВЫКЛ.
        if (ArgValue("-phase2") == "1")
        {
            agent.imitationEnabled = false;
            agent.assistEnabled = false;
            agent.poseWeight = 0f;
            agent.slipPenalty = 0f;
            agent.stanceWidthPenalty = 0f;
            agent.actionErgPenalty = 0.02f;
            agent.actionRatePenalty = 0.02f;
            agent.heightWeight = 0.6f;
            agent.uprightWeight = 0.6f;
            // RAN10: вертикальность/баланс доминируют над survival, плюс
            // квадратичный штраф за наклон (амплитуда раскачки).
            agent.balanceReward = 5.0f;
            agent.uprightSharpReward = 6.0f;
            agent.tiltSqPenalty = 1.5f;
            // RAN11: возврат наклона оплачивается и без толчков (сигнал «не падай»).
            // RAN18: штраф за ω шеи/головы x5 (0.5 -> 2.5) + штраф на АМПЛИТУДУ
            // наклона головы (0.05 рад^-2) и груди (0.02).
            agent.neckOmegaPenalty = 2.5f;
            agent.headTiltPenalty = 0.05f;
            agent.chestTiltPenalty = 0.02f;
            // ВАЖНО: без толчков recoverStanceReward = reward hacking (RAN 11: 3.68 с).
            // Включаем его только когда толчки есть.
            agent.recoverNoPerturb = ArgValue("-noperturb") != "1";
            agent.recoverStanceReward = ArgValue("-recov") != null ? float.Parse(ArgValue("-recov"), System.Globalization.CultureInfo.InvariantCulture) : 3f;
            agent.catchRateReward = 0f;
            agent.comVelPenalty = 0.6f;   // штраф на скорость ЦМ (удар по раскачке)
            agent.comStillRate = 0f;
            agent.widthReward = 0f;
            // RAN8: -noperturb 1 — чистая стойка без толчков (толчки 8 Н·с при
            // политике 4 с валили её и портили сигнал: 4.30 -> 4.02 с).
            agent.perturbEnabled = ArgValue("-noperturb") != "1";
            // RAN3: старт 8 Н·с (20 Н на первом тике валили BC8: 1.46-1.57 с),
            // warmup 50k без толчков, рост +6, плотная награда не платится в падении.
            // RAN16: старт 10 Н (репер: 10 Н политика держит 11.6 с, 14 Н — 3.9 с).
            agent.perturbStart = 10f;
            agent.perturbMax = 100f;
            agent.perturbStep = 2f;
            agent.perturbWarmupSteps = ArgValue("-warmup") != null ? int.Parse(ArgValue("-warmup")) : 0;
            agent.perturbImpulse = agent.perturbStart;
            L($"ФАЗА 2 RAN3: награда ЦМ+вертикаль+survival (не в падении), штрафы rate/erg, " +
              $"толчки {agent.perturbStart}->{agent.perturbMax}, warmup {agent.perturbWarmupSteps}, без учителя");
        }
        // RAN4: масштаб RSI. В обучении RSI полный (4° шум, 3 см таз, 0.25 импульс),
        // а в замере он ~0 (рампа от _steps, замер стартует с нуля) — BC8 учился
        // почти без RSI, и PPO стартовал в чужом распределении (1.5 с вместо 4.97).
        if (ArgValue("-rsiscale") != null)
        {
            float s = float.Parse(ArgValue("-rsiscale"), System.Globalization.CultureInfo.InvariantCulture);
            agent.rsiJointNoiseDeg *= s; agent.rsiHeightJitter *= s;
            agent.rsiImpulse *= s; agent.rsiFootJitter *= s;
            L($"RSI масштаб {s}: шум {agent.rsiJointNoiseDeg}°, таз {agent.rsiHeightJitter}, импульс {agent.rsiImpulse}");
        }
        agent.perturbEnabled = (ArgValue("-perturb") == "1" || ArgValue("-phase2") == "1") && ArgValue("-noperturb") != "1";
        if (ArgValue("-pforce") != null)
        {
            agent.perturbImpulse = float.Parse(ArgValue("-pforce"), System.Globalization.CultureInfo.InvariantCulture);
            agent.perturbStart = agent.perturbImpulse;
            L($"ТОЛЧОК зафиксирован: {agent.perturbImpulse} Н·с");
        }
        if (agent.perturbEnabled) { agent.perturbImpulse = agent.perturbStart; L("КУРИКУЛУМ ТОЛЧКОВ включён"); }
        agent.probeKnee = ArgValue("-probe") == "1";
        agent.probeAction = ArgValue("-probeaction") == "1";
        if (ArgValue("-forceknee") != null) agent.probeForceKnee = float.Parse(ArgValue("-forceknee"), System.Globalization.CultureInfo.InvariantCulture);
        if (agent.probeAction) { agent.maxTiltDeg = 89f; agent.fallHeightFrac = 0.05f; L("ПРОБА: награда = действие a[0]"); }
        if (agent.probeKnee) { agent.maxTiltDeg = 89f; agent.fallHeightFrac = 0.05f; L("ПРОБА: цель «колени 20°»"); }
        agent.obsDump = ArgValue("-obsdump") == "1";
        // УЧИТЕЛЬ (PD) — только обучение и только по флагу -teacher 1.
        agent.imitationEnabled = trainMode && ArgValue("-teacher") == "1";
        if (ArgValue("-teacherfade") != null) agent.teacherFadeSteps = int.Parse(ArgValue("-teacherfade"));
        agent.teacherCurriculum = ArgValue("-tcurr") == "1";
        if (agent.teacherCurriculum) L("УЧИТЕЛЬ: curriculum по успеху (снятие доли только после удержания 5/7/10/15 с)");
        if (agent.imitationEnabled) { agent.actionScale = 1f; L("УЧИТЕЛЬ включён: имитация PD-регулятора"); }
        if (ArgValue("-falltilt") != null) agent.maxTiltDeg = float.Parse(ArgValue("-falltilt"), System.Globalization.CultureInfo.InvariantCulture);
        // ФИКСАЦИЯ ТОНУСА ДЛЯ ЗАМЕРА: расписание тонуса считается от шагов, а
        // замер всегда начинает с нуля. Поэтому для замера/вью задаём
        // фиксированный TonusScale через -tonus=N (иначе сеть, обученная при
        // тонусе 0.25, проверяется при 1.0 — несопоставимо).
        {
            float fixedT = ArgValue("-tonus") != null ? float.Parse(ArgValue("-tonus"), System.Globalization.CultureInfo.InvariantCulture) : -1f;
            if (fixedT >= 0f)
            {
                agent.tonusStart = fixedT;
                agent.tonusEnd = fixedT;
                L($"ТОНУС ЗАФИКСИРОВАН для замера: {fixedT:F2}");
            }
        }
        if (agent.assistEnabled) L("ХОДУНКИ включены: поддержка затухает за 400 эпизодов");
        if (agent.crutchLiftUnloaded) L("КОСТЫЛЬ: подсказка «поднимай разгруженную ногу» включена на 150 эпизодов");
        // этап 4 = одноопорный баланс (без шаров, нога поднята принудительно)
        agent.singleSupportTraining = stage == 4;
        if (stage == 4) { agent.ballsEnabled = false; agent.rehearsal = false; }

        // ЭТАП 2: РАСШИРЯЕМ РЫЧАГ. Для шага-спасения нужен подъём стопы
        // >= 5 см: при бедре 6° подъём ~0.5 см, физически мало. Ставим
        // бедро 20°, колено 30° (стопа 8°, вбок 12°).
        // Это безопасно, потому что обученная стойка выдаёт крошечные
        // действия (erg 0.002), то есть даже с расширенным рычагом её
        // типичная команда — доли градуса. Прошлый провал был у СЛУЧАЙНОЙ
        // сети, которая выдаёт ±1 сразу.
        if (stage == 3)
        {
            // РЕПЕТИЦИЯ ШАГА (без шаров).
            // ЗАМЕР (rehearsal1, 200k): политика снова «елозит» стоя (путь
            // 5.5 м за эпизод, подъём 5 мм) — потому что в этой ветке были
            // ослаблены рельсы, и снова стало выгодно стоять и скользить.
            // Здесь рельсы НЕ ослабляем: скольжение дорого, стояние без
            // движения наказывается, а награда за шаг — главный доход.
            agent.poseWeight = 0.01f;
            agent.actionErgPenalty = 0.03f;
            agent.actionRatePenalty = 0.02f;
            agent.slipPenalty = 0.40f;
            agent.stanceWidthPenalty = 0.50f;
            // ШАГ — ГЛАВНЫЙ ДОХОД на этом этапе (стойка урезана до 1.2/с):
            // замер rehearsal6 показал, что при равных условиях политика
            // выбирает стоять и не шагать. Теперь шаг оплачивается в 5-7 раз
            // дороже, чем простое стояние.
            // ЭКОНОМИКА ШАГА. Замер rehearsal12-14: стояние даёт ~33 за эпизод
            // (2.2/с * 15), а шаг оплачивался 8/с и часто заканчивался падением.
            // Поэтому политика выбирала стоять. Поднимаем цену шага так, чтобы
            // один удачный шаг (≈1 с подъёма+сдвига) стоил дороже, чем 15 с
            // стояния: 40/с. Тогда риск оправдан.
            agent.rehearsalRate = 40.0f;
            agent.weightShiftRate = 2.0f;
            agent.rehearsalReturnRate = 3.0f;
            agent.rehearsalIdlePenalty = 2.0f;
            agent.rehearsalIdlePenalty = 1.5f;
            agent.heightWeight = 0.6f;
            agent.uprightWeight = 0.6f;
            L($"репетиция: скольжение {agent.slipPenalty}, простой {agent.rehearsalIdlePenalty}/с, " +
              $"шаг {agent.rehearsalRate}/с, стойка {(agent.heightWeight + agent.uprightWeight):F1}/с");

            agent.hipFwdDeg = 22f;
            agent.kneeFwdDeg = 30f;
            agent.ankleFwdDeg = 4f;
            // БОК 10° — ровно столько, сколько в датасете/BC (было 12, сеть теряла 2°)
            agent.legSideDeg = 10f;
        }

        if (stage == 1)
        {
            // ТЗ: «награда только за вертикальность + позу/ширину, БЕЗ штрафов
            // за неподвижность, чтобы ничто не мешало пользоваться ногами».
            // ЗАМЕР: на этапе 1 действовали штрафы за величину и резкость
            // действий (erg 0.08, rate 0.05) — сеть платила за ЛЮБОЕ движение,
            // и «ничего не делать» становилось оптимумом (политика = пассивная
            // поза, 2.2 с). Обнуляем все штрафы этапа 1: платим только за
            // выравнивание (высота, вертикаль, ЦМ, ширина).
            agent.poseWeight = 0f;
            agent.actionErgPenalty = 0f;
            agent.actionRatePenalty = 0f;
            agent.slipPenalty = 0f;
            agent.stanceWidthPenalty = 0f;
        }

        if (stage >= 2 && stage != 3)
        {
            // ОСЛАБЛЯЕМ «РЕЛЬСЫ» ЭТАПА 1.
            // ЗАМЕР (rescue9-18): политика выдаёт действия около нуля и НЕ
            // ШАГАЕТ (lift 0.000 при 34 попаданиях), при том что прямая
            // команда поднимает стопу на 6.5 см. Причина — налоги этапа 1
            // (поза, величина действий, ширина стойки) наказывают ровно то,
            // из чего состоит шаг. На этапе «баланс+шаг» они ослаблены:
            // держать стойку больше не единственная задача.
            agent.poseWeight = 0.003f;
            agent.actionErgPenalty = 0.01f;
            agent.actionRatePenalty = 0.01f;
            agent.slipPenalty = 0.01f;
            agent.stanceWidthPenalty = 0.15f;
            agent.rescueActionReward = 2.0f;
            L($"рельсы этапа 2 ослаблены: поза {agent.poseWeight}, действия {agent.actionErgPenalty}, " +
              $"ширина {agent.stanceWidthPenalty}, награда за команду в ударе {agent.rescueActionReward}/с");

            agent.hipFwdDeg = 20f;
            agent.kneeFwdDeg = 30f;
            agent.ankleFwdDeg = 8f;
            // БОК 10° — ровно столько, сколько в датасете/BC (было 12, сеть теряла 2°)
            agent.legSideDeg = 10f;
            L($"рычаг этапа 2: бедро {agent.hipFwdDeg}°, колено {agent.kneeFwdDeg}°, " +
              $"стопа {agent.ankleFwdDeg}°, вбок {agent.legSideDeg}°");
        }
        L($"ЭТАП {stage}: шары {(agent.ballsEnabled ? "ВКЛ" : "ВЫКЛ")}, " +
          $"спасение {(agent.rescueEnabled ? "ВКЛ" : "ВЫКЛ")}, " +
          $"награда стойки {(agent.heightWeight + agent.uprightWeight):F1}/с");

        // ---- шутер ----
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

        // ЭТАП 2: МЕДЛЕННЫЙ ПОДЛЁТ.
        // ЗАМЕР: шар летит 4-7 м со скоростью 5-8.5 м/с = 0.8-1.4 с, а
        // падение наступает на 2-5 с. Политика не успевает «увидеть и
        // переставить ногу» — она реагирует уже после толчка.
        // Скорость снижена до 2.5-4.0 м/с (подлёт 1.5-3 с), МАССА по ТЗ
        // не меняется: удар такой же, но времени на шаг больше.
        if (stage >= 2)
        {
            // ЗАМЕР (rescue24): медленный подлёт 2.5-4 м/с дал 12 падений из 12
            // (долгий контакт «толкает» непрерывно). Возвращаем нормальную
            // скорость: рабочая конфигурация — rescue22 (там идея шага и
            // появилась: подъём 5.4 см, сдвиг 7.4 см).
            shooter.speedMin = 5.0f;
            shooter.speedMax = 8.5f;
            shooter.distanceMin = 5f;
            shooter.distanceMax = 7f;
            L($"подлёт: {shooter.speedMin}-{shooter.speedMax} м/с, " +
              $"дистанция {shooter.distanceMin}-{shooter.distanceMax} м");
        }
        L($"шутер: масса {shooter.ballMassMin}-{shooter.ballMassMax} кг, " +
          $"сфера {shooter.distanceMin}-{shooter.distanceMax} м, " +
          $"возвышение {shooter.elevationMinDeg}-{shooter.elevationMaxDeg}°, " +
          $"интервал {shooter.minInterval}-{shooter.maxInterval} с");

        var bp = live.GetComponent<BehaviorParameters>();
        if (bp == null) bp = live.AddComponent<BehaviorParameters>();
        bp.BehaviorName = BehaviorName;
        bp.BehaviorType = heuristic ? BehaviorType.HeuristicOnly
                        : (trainMode ? BehaviorType.Default : BehaviorType.InferenceOnly);
        bp.BrainParameters.VectorObservationSize = RoxyStanceAgent.ObsSize;
        // ФАЗА 2: СТЕК 4 КАДРОВ (по требованию заказчика — сеть должна видеть ТРЕНД,
        // а не мгновение: растущая амплитуда раскачки видна только в стеке).
        bp.BrainParameters.NumStackedVectorObservations =
            ArgValue("-stack") != null ? int.Parse(ArgValue("-stack")) : 1;
        bp.BrainParameters.ActionSpec =
            Unity.MLAgents.Actuators.ActionSpec.MakeContinuous(RoxyStanceAgent.ActionSize);

        if (!trainMode && !string.IsNullOrEmpty(modelAssetPath))
        {
            var m = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>(modelAssetPath);
            if (m == null) { L($"не смог загрузить модель {modelAssetPath}"); return 1; }
            bp.Model = m;
            // ДЕТЕРМИНИРОВАННЫЙ ИНФЕРЕНС: mean действия (без сэмплирования).
            // Плеер (view, withMeasure=false) — всегда ON; замер — только с -det 1
            // (старый протокол замера шёл со сэмплированием, чтобы сравнивать как есть).
            bp.DeterministicInference = ArgValue("-det") == "1" || !withMeasure;
            L($"deterministic inference: {(bp.DeterministicInference ? "ON (mean действия)" : "OFF (сэмплирование, старый протокол)")}");
        }
        else bp.Model = null;

        L($"BehaviorParameters: {bp.BehaviorName}, тип {bp.BehaviorType}, " +
          $"наблюдений {bp.BrainParameters.VectorObservationSize}, " +
          $"действий {bp.BrainParameters.ActionSpec.NumContinuousActions}");

        var req = live.GetComponent<DecisionRequester>();
        if (req == null) req = live.AddComponent<DecisionRequester>();
        // ФАЗА 2: решение раз в 2 тика (по требованию ТЗ фазы 2)
        req.DecisionPeriod = ArgValue("-dec") != null ? int.Parse(ArgValue("-dec")) : 1;
        req.TakeActionsBetweenDecisions = true;

        var rec = live.GetComponent<Unity.MLAgents.Demonstrations.DemonstrationRecorder>();
        if (rec != null) UnityEngine.Object.DestroyImmediate(rec);

        var meas = live.GetComponent<RoxyStanceMeasure>();
        if (withMeasure)
        {
            if (meas == null) meas = live.AddComponent<RoxyStanceMeasure>();
            meas.agent = agent;
            meas.shooter = shooter;
            meas.episodes = 12;
            meas.episodeSeconds = 15f;
            L("режим ИЗМЕРЕНИЯ: 12 эпизодов под ударами");
        }
        else if (meas != null) UnityEngine.Object.DestroyImmediate(meas);

        var demo = live.GetComponent<RoxyRagdollDemo>();
        if (withRagdollDemo)
        {
            if (demo == null) demo = live.AddComponent<RoxyRagdollDemo>();
            demo.agent = agent; demo.rig = rig; demo.muscles = mus; demo.startRelaxed = true;
            L("демо «бессознательный рэгдолл»: старт с выключенными мышцами");
        }
        else if (demo != null) UnityEngine.Object.DestroyImmediate(demo);

        var hud = live.GetComponent<RoxyStanceHud>();
        if (!trainMode && !withMeasure && !withRagdollDemo)
        {
            if (hud == null) hud = live.AddComponent<RoxyStanceHud>();
            hud.agent = agent;
            hud.shooter = shooter;
            L("HUD добавлен (B — шар, R — эпизод)");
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
        cam.transform.position = live.position + new Vector3(-4.6f, 2.8f, -5.2f);
        cam.transform.LookAt(live.position + Vector3.up * 0.95f);
        cam.fieldOfView = 62f;
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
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
