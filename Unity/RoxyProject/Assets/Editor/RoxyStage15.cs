using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТАДИЯ 15 — РЭГДОЛЛ-КУКЛА С ГРАВИТАЦИЕЙ.
///
/// Источник — Stage12_Master.unity (мастер-скелет, 160 костей). Сцена 12 НЕ МЕНЯЕТСЯ:
/// мы открываем её, работаем в памяти и сохраняем под новым именем.
///
/// Что делает:
///   1. снимает позу Idle с рабочего клипа (руки по швам), аниматор выключает;
///   2. каждой кости — Rigidbody + коллайдер по размеру кости;
///   3. каждой паре кость/родитель — ConfigurableJoint с анатомическими лимитами;
///   4. массы по таблице Демпстера, сумма ровно TotalMass;
///   5. камера-орбита + RagdollRig (фиксатор, метатель шаров).
/// </summary>
public static class RoxyStage15
{
    const string SrcScene = "Assets/Scenes/Stage12_Master.unity";
    const string DstScene = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string IdleClip = "Assets/Roxy/Animations/WolfMaster/W_Roxy_Idle_LOOP.anim";
    const string OutDir = @"C:\SAIRON\Roxy\Stage15_Ragdoll";
    const string ExeName = "RoxyRagdoll15.exe";
    const string ReportPath = @"C:\SAIRON\Roxy\Docs\ragdoll_build.log";

    public const float TotalMass = 105f;   // Roxy: 90–120 кг, ориентир из ТЗ

    static readonly StringBuilder Log = new StringBuilder();
    static void L(string s) { Log.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Собрать стадию 15 — рэгдолл")]
    public static void Build()
    {
        int c = BuildInternal(true);
        if (Application.isBatchMode) EditorApplication.Exit(c);
    }

    /// <summary>Только сцена, без сборки плеера (быстрая проверка).</summary>
    public static void BuildSceneOnly()
    {
        int c = BuildInternal(false);
        if (Application.isBatchMode) EditorApplication.Exit(c);
    }

    public static int BuildInternal(bool buildPlayer)
    {
        if (SrcScene == DstScene) { Debug.LogError("[S15] источник и цель совпадают"); return 2; }

        AssetDatabase.Refresh();
        EnsureLayers();
        var scene = EditorSceneManager.OpenScene(SrcScene, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Debug.LogError("[S15] ROXY_MASTER не найден в " + SrcScene); return 1; }
        L($"[S15] источник: {SrcScene}");

        // ---- убрать игровые компоненты, которые двигают модель ----
        foreach (var pc in Object.FindObjectsByType<RoxyPlayerController>(FindObjectsSortMode.None))
            Object.DestroyImmediate(pc.gameObject);
        foreach (var fc in Object.FindObjectsByType<FollowCamera>(FindObjectsSortMode.None))
            Object.DestroyImmediate(fc);

        // ---- убрать прежний рэгдолл (идемпотентность) ----
        CleanRagdoll(root);

        // ---- пол: Plane даёт MeshCollider НУЛЕВОЙ толщины, мелкие коллайдеры
        // (пальцы, jiggle, волосы) его туннелируют и уходят под пол.
        // Заменяем на толстый BoxCollider. ----
        FixFloor();

        // ---- 1. оси суставов считаем В T-ПОЗЕ (однозначная геометрия) ----
        var boneIndex = BuildBoneIndex(root);
        var axes = ComputeAxesInTPose(boneIndex);
        L($"[S15] костей в скелете: {boneIndex.Count}");

        // ---- 2. стартовая поза: руки по швам, ноги прямые ----
        // Клип Idle даёт согнутые колени и поднятые руки — для куклы не годится.
        // Берём T-позу (прямые ноги) и детерминированно опускаем руки.
        var anim = root.GetComponentInChildren<Animator>(true);
        if (anim != null) { anim.enabled = false; anim.runtimeAnimatorController = null; }

        StandPose(root, boneIndex);
        Physics.SyncTransforms();
        L("[S15] стартовая поза: руки по швам, ноги прямые (из T-позы)");

        // ---- 3. тела и коллайдеры ----
        var bodies = CreateBodies(root, boneIndex);
        L($"[S15] тел создано: {bodies.Count}");

        // ---- 4. шарниры ----
        int joints = CreateJoints(bodies, axes);
        L($"[S15] шарниров создано: {joints}");

        // ---- 5. поставить подошвами на пол (по коллайдерам, а не по bounds меша) ----
        DropToFloor(root);

        // ---- 6. массы ----
        var allBodies = root.GetComponentsInChildren<Rigidbody>(true);
        RagdollProfile.Apply(allBodies, TotalMass, out string massReport);
        foreach (var line in massReport.Split('\n')) if (line.Length > 0) L(line);

        // ---- 7. камера и управление ----
        var camGo = GameObject.Find("Main Camera");
        if (camGo == null) { camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera"; camGo.AddComponent<Camera>(); }
        var cam = camGo.GetComponent<Camera>();
        cam.fieldOfView = 45f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.11f, 0.14f);
        if (camGo.GetComponent<AudioListener>() == null) camGo.AddComponent<AudioListener>();
        var camScript = camGo.GetComponent<RagdollCamera>();
        if (camScript == null) camScript = camGo.AddComponent<RagdollCamera>();
        camScript.target = root.transform;
        camScript.distance = 3.4f;
        camScript.lookHeight = 0.9f;
        // персонаж смотрит в +Z, поэтому камера спереди — со стороны +Z.
        // yaw=180 ставит её перед лицом, а не за спиной.
        camScript.yaw = 180f;
        camScript.pitch = 8f;

        var rig = root.GetComponent<RagdollRig>();
        if (rig == null) rig = root.AddComponent<RagdollRig>();
        if (root.GetComponent<RagdollBootstrap>() == null) root.AddComponent<RagdollBootstrap>();

        // ---- МЫШЦЫ + РАВНОВЕСИЕ ----
        var mus = root.GetComponent<RoxyMuscles>();
        if (mus == null) mus = root.AddComponent<RoxyMuscles>();
        mus.bodies = allBodies;

        var bal = root.GetComponent<RoxyBalance>();
        if (bal == null) bal = root.AddComponent<RoxyBalance>();
        bal.muscles = mus;
        bal.bodies = allBodies;
        bal.leftFoot = root.transform.Find("Armature/Hips/Left leg/Left Knee/Left Foot");
        bal.rightFoot = root.transform.Find("Armature/Hips/Right leg/Right Knee/Right Foot");
        if (bal.leftFoot == null || bal.rightFoot == null)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Left Foot" && bal.leftFoot == null) bal.leftFoot = t;
                if (t.name == "Right Foot" && bal.rightFoot == null) bal.rightFoot = t;
            }
        }
        L($"[S15] равновесие: leftFoot={(bal.leftFoot != null)} rightFoot={(bal.rightFoot != null)}");
        rig.bodies = allBodies;
        rig.joints = root.GetComponentsInChildren<ConfigurableJoint>(true);
        rig.pelvis = root.transform.Find("Armature/Hips");
        rig.frozen = true;
        rig.showHud = true;

        // меш должен обновляться даже вне кадра
        foreach (var sm in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            sm.updateWhenOffscreen = true;

        // ---- 7.6 ДРАЙВЕР ФИЗИКИ ----
        //
        // В Unity FixedUpdate идёт ДО шага физики, а замер (step_order)
        // показал: «Simulate -> Step» даёт стойку 100%, а «Step -> Simulate»
        // только 24%. Поэтому физику ведёт RoxyDriver в правильном порядке.
        var driver = root.GetComponent<RoxyDriver>();
        if (driver == null) driver = root.AddComponent<RoxyDriver>();

        // НАЗНАЧИТЬ СПИННОЙ МОЗГ ДРАЙВЕРУ.
        // Без этого cord == null, Think() не вызывается, и в плеере кукла
        // падала, хотя в тестах стояла 99% (замер stand_test).
        var cordComp = root.GetComponent<RoxySpinalCord>();
        if (cordComp == null) cordComp = root.AddComponent<RoxySpinalCord>();
        driver.cord = cordComp;
        driver.balance = root.GetComponent<RoxyBalance>();
        Debug.Log($"[S15] драйвер: cord={driver.cord != null} balance={driver.balance != null}");
        driver.balance = bal;
        driver.step = 1f / 60f;
        L("[S15] драйвер физики: Simulate -> Step (правильный порядок)");

        // ---- 7.5 ВЫПУКЛЫЕ КОЛЛАЙДЕРЫ ПО ФОРМЕ МЕША ----
        //
        // Корень «части тела проваливаются под пол»: коллайдеры задавались
        // вручную по типу кости и оказались в 3-10 раз меньше своего меша.
        // Физика держит коллайдер, а глазами видно МЕШ — он и уходит под пол.
        //
        // Замер: без этого под пол уходило 8718 вершин из 51511 (глубина 43 см).
        // С выпуклыми оболочками по форме меша — 1183 вершины (глубина 8 см),
        // и ни одной кости без коллайдера.
        //
        // ВАЖНО: стопы и пальцы ног не трогаем — у них уже стоят сферы
        // подошвы по реальным нижним вершинам, это точнее оболочки.
        string fitInfo = RoxyMeshColliders.Apply(root, false);
        L($"[S15] выпуклые коллайдеры: {fitInfo}");

        // зафиксировать
        foreach (var rb in allBodies) rb.isKinematic = true;
        Physics.SyncTransforms();

        // ---- 8. сохранить как отдельную сцену ----
        Directory.CreateDirectory(Path.GetDirectoryName(DstScene.Replace('/', Path.DirectorySeparatorChar)));
        EditorSceneManager.SaveScene(scene, DstScene);
        AssetDatabase.Refresh();
        L($"[S15] сцена сохранена: {DstScene}");

        WriteReport(root, allBodies);

        if (!buildPlayer) return 0;

        Directory.CreateDirectory(OutDir);
        var opt = new BuildPlayerOptions
        {
            scenes = new[] { DstScene },
            locationPathName = Path.Combine(OutDir, ExeName),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };
        var rep = BuildPipeline.BuildPlayer(opt);
        L($"[S15] сборка: {rep.summary.result}, {rep.summary.totalSize / (1024 * 1024)} МБ");
        return rep.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1;
    }

    // ==================================================================
    //  ИНДЕКС КОСТЕЙ
    // ==================================================================

    /// <summary>
    /// Все кости-кандидаты. Служебные объекты (корень, Armature, объект меша) отбрасываются,
    /// а кости-кончики (_end) ОСТАЮТСЯ: на них сидят веса геометрии (кончик хвоста,
    /// кончики пальцев, концы ушей), значит они должны быть физичными.
    /// </summary>
    static Dictionary<string, Transform> BuildBoneIndex(GameObject root)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t == root.transform) continue;
            if (t.name == "Armature") continue;
            if (t.name == "Body") continue;            // объект SkinnedMeshRenderer
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        }
        return d;
    }

    static bool IsEndMarker(string n)
    {
        string s = n.ToLowerInvariant();
        if (s.EndsWith("_end")) return true;
        if (s.Contains("_end_")) return true;
        return false;
    }

    /// <summary>
    /// Декор и внутренняя механика, которая не должна участвовать в столкновениях.
    /// Наплечники — накладки поверх тела. Jiggle-цепочки — внутренние «мясные»
    /// кости, они физически находятся ВНУТРИ родительского объёма, поэтому любой
    /// их коллайдер вечно пересекается с телом и только дрожит.
    /// </summary>
    /// <summary>
    /// Декор и кости-маркеры, которым коллайдер не нужен.
    ///
    /// Маркеры пальцев ног (Left Toe_end, L_Toe_jnt_end_*) висят НИЖЕ плиты
    /// подошвы, и их сфера проваливается сквозь пол на 10-12 см — именно это
    /// видно в плеере как «стопа под полом». Нагрузку они не несут,
    /// поэтому коллайдер им не нужен.
    /// </summary>
    static bool IsDecoration(string n)
    {
        if (n.Contains("ShoulderPad")) return true;
        if (n.Contains("Jiggle")) return true;
        // серьги — висящее украшение, объёма для столкновений не имеют
        if (n.Contains("Ear Ring") || n.Contains("Earing")) return true;
        // кости-маркеры конца сегмента — не отдельные объёмы
        if (n.Contains("Toe_end")) return true;
        if (n.Contains("_Toe_jnt_end")) return true;

        // ВАЖНО: волосы, хвост, пальцы ног, уши НЕ декор.
        // Замер (why_probe): именно у них нет коллайдеров, и при падении
        // под пол уходит 8718 вершин меша из 51511 — это и видит заказчик.
        // Их коллайдеры подгоняются по мешу ниже (RoxyFitColliders).
        return false;
    }

    // ==================================================================
    //  ОСИ СУСТАВОВ
    // ==================================================================

    struct JointSpec
    {
        public bool hinge;
        public Vector3 axisWorld;
        public float lowX, highX;     // для hinge — сгиб; для ball — скрутка
        public float swing1, swing2;
        public string note;
    }

    /// <summary>Считает мировые оси суставов в T-позе и переводит их в локальные оси костей.</summary>
    static Dictionary<string, Vector3> ComputeAxesInTPose(Dictionary<string, Transform> idx)
    {
        var result = new Dictionary<string, Vector3>();
        foreach (var kv in idx)
        {
            var spec = SpecFor(kv.Key, kv.Value);
            var b = kv.Value;
            // локальная ось = мировая ось, выраженная в системе самой кости (в T-позе)
            Vector3 local = b.InverseTransformDirection(spec.axisWorld).normalized;
            result[kv.Key] = local;
        }
        return result;
    }

    static Vector3 ChildDir(Transform b)
    {
        // направление вдоль кости: к первому ребёнку, иначе от родителя
        foreach (Transform c in b)
            if (c.name != "Body") return (c.position - b.position).normalized;
        if (b.parent != null) return (b.position - b.parent.position).normalized;
        return Vector3.up;
    }

    static JointSpec SpecFor(string name, Transform b)
    {
        var s = new JointSpec();
        string n = name;
        bool left = n.StartsWith("Left") || n.StartsWith("L_");

        // ---------- КОЛЕНО: одна ось, только сгиб ----------
        // Целевой лимит 140°, но решатель Unity допускает перелёт в обе стороны
        // (~4° вниз, ~7° вверх), поэтому задаётся 4..131 — измеренный диапазон
        // выходит 0..140. Перелёт вниз опаснее: он и есть выгиб назад.
        if (n == "Left Knee" || n == "Right Knee")
        {
            s.hinge = true; s.axisWorld = Vector3.right;
            s.lowX = 4f; s.highX = 131f; s.note = "колено 0..140 с поправкой на перелёт решателя";
            return s;
        }
        // ---------- ЛОКОТЬ: одна ось ----------
        // Нижняя граница 6° — запас на перелёт решателя Unity (наблюдался до 6.6°),
        // иначе силовой тест ловит мнимое «выламывание».
        if (n == "Left Elbow")
        {
            s.hinge = true; s.axisWorld = Vector3.up;
            s.lowX = 6f; s.highX = 137f; s.note = "локоть L 0..145 с поправкой";
            return s;
        }
        if (n == "Right Elbow")
        {
            s.hinge = true; s.axisWorld = Vector3.down;
            s.lowX = 6f; s.highX = 137f; s.note = "локоть R 0..145 с поправкой";
            return s;
        }
        // ---------- ПАЛЬЦЫ: одна ось, только сгиб В ОДНУ СТОРОНУ ----------
        // Заказчик: «некоторые пальцы выгибаются так, как не должны».
        // Причина: диапазон был -2..90, и палец мог уйти в минус — выгнуться
        // НАЗАД, чего у человека не бывает.
        //
        // У человека фаланги гнутся только в ладонь. Поэтому диапазон
        // строго односторонний: 0..90, без отрицательных значений.
        if (IsFinger(n))
        {
            s.hinge = true;
            s.axisWorld = left ? Vector3.forward : Vector3.back;
            // 0..95: сгиб только в ладонь, назад не гнётся вообще
            s.lowX = 0f; s.highX = 95f;
            s.note = "фаланга 0..95 (только сгиб)";
            return s;
        }
        // ---------- СТОПА-ПАЛЕЦ ----------
        if (n == "Left Toe" || n == "Right Toe")
        {
            s.hinge = true; s.axisWorld = Vector3.left;
            s.lowX = -5f; s.highX = 60f; s.note = "палец ноги 0..60 вверх";
            return s;
        }
        // ---------- ЧЕЛЮСТЬ ----------
        if (n == "Jaw")
        {
            s.hinge = true; s.axisWorld = Vector3.right;
            s.lowX = -2f; s.highX = 25f; s.note = "челюсть";
            return s;
        }

        // ---------- ШАРОВЫЕ ----------
        s.hinge = false;
        s.axisWorld = ChildDir(b);          // ось X = вдоль кости (скрутка)

        if (n == "Left Arm" || n == "Right Arm")          // плечо: 3 степени свободы
        { s.lowX = -90f; s.highX = 90f; s.swing1 = 90f; s.swing2 = 90f; s.note = "плечо 3 DOF"; }
        else if (n == "Left leg" || n == "Right leg")     // бедро
        {
            // ОСЬ ПО X: вращение вокруг неё сгибает ногу ВПЕРЁД-НАЗАД.
            //
            // ЗАМЕР (mobility_full): было ChildDir(b) — направление вдоль
            // кости, то есть вертикаль (±0.02, -1.00, -0.02). Поворот
            // вокруг вертикали крутит носок, а не выносит ногу.
            //
            // Vector3.right в мире -> поворот на +25° выносит стопу
            // вперёд (замер на выровненных осях: 23.4 / 23.7 см).
            //
            // secondary НЕ задаём вручную: CreateJoints считает её как
            // Cross(ax, forward), что при ax=(1,0,0) даёт (0,1,0) — вверх,
            // перпендикулярно. Ручное вмешательство сломало бы ортогональность.
            //
            // ЗНАК: замер показал, что при Vector3.right поворот на +25°
            // давал ДОСТИГНУТЫЙ угол −13° (то есть шёл назад), а стопа при
            // этом уезжала вперёд за счёт геометрии колена. Инвертируем
            // ось, чтобы положительная цель давала положительный угол.
            s.axisWorld = Vector3.left;
            // ЛИМИТЫ С ПРАВИЛЬНЫМ ЗНАКОМ ДЛЯ ОСИ (-1,0,0).
            //
            // ЗАМЕР (limit_sat): угол насыщался ровно на 31° при цели +90°.
            // Причина: ось ИНВЕРТИРОВАНА (Vector3.left = -1,0,0), поэтому
            // положительная цель даёт ОТРИЦАТЕЛЬНЫЙ twist и упирается в lowX.
            // При лимите -180..180 угол сразу вырос до 89.9° (+57.7°).
            //
            // Значит для оси (-1,0,0):
            //   вперёд 120° = twist -120  ->  lowX = -120
            //   назад   30° = twist  +30  ->  highX =  +30
            s.lowX = -120f; s.highX = 30f;
            s.swing1 = 120f; s.swing2 = 45f;
            s.note = "бедро: ось -X, вперёд до -120 (twist), назад до +30";
        }
        else if (n == "Left Shoulder" || n == "Right Shoulder")
        { s.lowX = -15f; s.highX = 15f; s.swing1 = 20f; s.swing2 = 20f; s.note = "ключица"; }
        else if (n == "Left Hand" || n == "Right Hand")
        { s.lowX = -30f; s.highX = 30f; s.swing1 = 45f; s.swing2 = 30f; s.note = "кисть"; }
        else if (n == "Left Foot" || n == "Right Foot")
        { s.lowX = -15f; s.highX = 15f; s.swing1 = 40f; s.swing2 = 25f; s.note = "голеностоп"; }
        else if (n == "Neck")
        { s.lowX = -20f; s.highX = 20f; s.swing1 = 40f; s.swing2 = 40f; s.note = "шея 40° (анатомический предел)"; }
        else if (n == "Head")
        { s.lowX = -20f; s.highX = 20f; s.swing1 = 35f; s.swing2 = 35f; s.note = "голова 35°"; }
        else if (n == "Chest")
        { s.lowX = -15f; s.highX = 15f; s.swing1 = 25f; s.swing2 = 25f; s.note = "грудь 25°"; }
        else if (n == "Spine")
        { s.lowX = -10f; s.highX = 10f; s.swing1 = 20f; s.swing2 = 20f; s.note = "поясница 20°"; }
        else if (n == "Hips")
        { s.lowX = -10f; s.highX = 10f; s.swing1 = 15f; s.swing2 = 15f; s.note = "таз"; }
        else if (n.StartsWith("Tail"))
        { s.lowX = -20f; s.highX = 20f; s.swing1 = 30f; s.swing2 = 30f; s.note = "хвост 30°"; }
        else if (n.Contains("Ear"))
        { s.lowX = -10f; s.highX = 10f; s.swing1 = 30f; s.swing2 = 20f; s.note = "ухо"; }
        else if (n.Contains("Hair"))
        { s.lowX = -20f; s.highX = 20f; s.swing1 = 25f; s.swing2 = 25f; s.note = "волосы"; }
        else if (n.Contains("Jiggle"))
        { s.lowX = -20f; s.highX = 20f; s.swing1 = 20f; s.swing2 = 20f; s.note = "jiggle"; }
        else if (n.Contains("ShoulderPad"))
        { s.lowX = -10f; s.highX = 10f; s.swing1 = 10f; s.swing2 = 10f; s.note = "наплечник"; }

        // ---------- ГЛАЗНОЕ ЯБЛОКО: три степени свободы, как у человека ----------
        // Глаз вращается ВНУТРИ орбиты, а не висит на петле:
        //   горизонталь (отведение/приведение)  ±45°
        //   вертикаль   (вверх / вниз)          +40 / −50°
        //   торсия      (наклон)                ±15°
        // Раньше стояло ±5° по всем осям — глаз был фактически зажат в орбите.
        else if (n.EndsWith("EyeBall") || n.Contains("EyeALL"))
        {
            s.lowX = -15f; s.highX = 15f;      // торсия вокруг оси взгляда
            s.swing1 = 50f;                    // вертикаль
            s.swing2 = 45f;                    // горизонталь
            s.note = "глаз: ±45° гориз, +40/−50° верт, ±15° торсия";
        }
        // ---------- ВЕКО: только сгиб (открыт/закрыт) ----------
        else if (n.Contains("Eyelid") || n.Contains("EyeLID"))
        {
            s.hinge = true;
            s.axisWorld = Vector3.right;
            s.lowX = 0f; s.highX = 45f;
            s.note = "веко: сгиб 0..45°";
            return s;
        }
        else
        { s.lowX = -15f; s.highX = 15f; s.swing1 = 20f; s.swing2 = 20f; s.note = "прочее"; }

        return s;
    }

    static bool IsFinger(string n)
    {
        if (n.Contains("Hand")) return false;
        if (n.Contains("Index") || n.Contains("Middle") || n.Contains("Ring") ||
            n.Contains("Pinky") || n.Contains("Thumb")) return true;
        return false;
    }

    // ==================================================================
    //  ТЕЛА И КОЛЛАЙДЕРЫ
    // ==================================================================

    /// <summary>Слой рэгдолла: свои тела не сталкиваются друг с другом (держат шарниры).</summary>
    public const int RagdollLayer = 8;

    static List<Rigidbody> CreateBodies(GameObject root, Dictionary<string, Transform> idx)
    {
        var list = new List<Rigidbody>();
        float scale = 1f;
        var arm = root.transform.Find("Armature");
        if (arm != null) scale = Mathf.Max(0.0001f, arm.lossyScale.x);

        foreach (var kv in idx)
        {
            var b = kv.Value;
            var go = b.gameObject;
            go.layer = RagdollLayer;

            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.useGravity = true;
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            rb.maxDepenetrationVelocity = 1.5f;   // не даём «продавливаться» в пол
            rb.maxAngularVelocity = 20f;
            rb.sleepThreshold = 0.01f;

            // Мелкие коллайдеры (маркеры кончиков, jiggle, декор) на скорости
            // проскакивают сквозь пол за один шаг — им нужен непрерывный контроль.
            float rr = RadiusFor(kv.Key, SegmentLength(b, out _));
            if (rr < 0.015f)
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            // Стопа, кисть и пальцы — самые нижние и самые мелкие части тела.
            // Без непрерывного контроля они «вдавливаются» в пол на 1–2 см,
            // а для обучения стоянию нужна честная опора на подошву.
            if (kv.Key == "Left Foot" || kv.Key == "Right Foot")
            {
                // ContinuousDynamic обязательно: тонкая плита подошвы иначе
                // проскакивает сквозь пол за один шаг и стопа уходит на -0.3 м
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
            else if (kv.Key.Contains("Hand") || IsFinger(kv.Key))
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            list.Add(rb);

            // длина сегмента вдоль ЦЕПОЧКИ (а не до случайного jiggle-ребёнка)
            float lenW = SegmentLength(b, out Transform mainChild);
            float rW = RadiusFor(kv.Key, lenW);

            // КУДА РЕАЛЬНО ИДЁТ КОСТЬ в её собственных координатах.
            // Кости ориентированы по-разному: бедро смотрит вниз (−Y), таз — в +Z.
            // Если строить капсулу всегда вдоль +Y, у бедра она вырастает ВВЕРХ,
            // в таз, а сам сегмент остаётся без коллайдера — нога проваливается.
            Vector3 localDir = Vector3.up;
            float lenLocal = 0f;
            if (mainChild != null)
            {
                Vector3 lp = b.InverseTransformPoint(mainChild.position);
                lenLocal = lp.magnitude;
                if (lenLocal > 1e-5f) localDir = lp / lenLocal;
            }
            Vector3 midLocal = localDir * (lenLocal * 0.5f);

            // убрать старые коллайдеры
            foreach (var c in go.GetComponents<Collider>()) Object.DestroyImmediate(c);

            // Декор (наплечники, волосы, хвост, уши, серьги, пальцы ног):
            // коллайдер НЕ создаём вообще. Раньше давали микросферу 4 мм —
            // она при падении оказывалась под полом и давала ложное
            // «проваливается» (замер: FrontHairD -8.9 см, TailEND -20 см).
            // Вес эти кости не несут, столкновения им не нужны.
            if (IsDecoration(kv.Key))
                continue;

            float rL = rW / scale;
            // минимум задаём В МИРОВЫХ единицах, иначе масштаб 29.27 раздувает его.
            // 2 см — порог, ниже которого коллайдер проваливается в пол:
            // мелкая капсула на скорости проскакивает контакт.
            float minLocal = 0.020f / scale;

            // ГЛАЗ: сфера по яблоку, центр вращения — в центре яблока
            if (kv.Key.EndsWith("EyeBall"))
            {
                if (BuildEyeCollider(b, scale, root, out string einfo))
                {
                    L($"[S15] {kv.Key}: {einfo}");
                    continue;
                }
                L($"[S15] {kv.Key}: сфера не построена ({einfo}) — остаётся капсула");
            }

            // СТОПА: коробка по реальной геометрии (накрывает пятку и носок).
            bool isFoot = kv.Key == "Left Foot" || kv.Key == "Right Foot";
            if (isFoot)
            {
                var toeName = kv.Key == "Left Foot" ? "Left Toe" : "Right Toe";
                Transform toeT = null;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == toeName) { toeT = t; break; }
                if (BuildFootCollider(b, toeT, scale, root, out string finfo))
                {
                    L($"[S15] {kv.Key}: {finfo}");
                    continue;
                }
                L($"[S15] {kv.Key}: коробка не построена ({finfo}) — остаётся капсула");
            }


            // ось капсулы = доминирующая ось фактического направления кости
            int axis = DominantAxis(localDir);

            // Торс: сфера радиусом 12–13 см выпирает за силуэт и цепляет руки.
            // Капсула вдоль оси сегмента повторяет форму тела точнее.
            // ВАЖНО: длину проверяем в МИРОВЫХ единицах — в локальных масштаб 29.27
            // превращает 13 см в 0.004 и условие никогда не срабатывает.
            bool torso = kv.Key == "Hips" || kv.Key == "Spine" || kv.Key == "Chest";
            if (torso && lenW > 0.05f)
            {
                var capT = go.AddComponent<CapsuleCollider>();
                capT.direction = axis;
                capT.radius = Mathf.Max(rL * 0.72f, minLocal);
                capT.height = Mathf.Max(lenLocal, capT.radius * 2f);
                capT.center = midLocal;
                capT.material = RagdollMaterial();
            }
            // если радиус велик относительно сегмента (голова) — сфера,
            // иначе капсула вдоль кости
            else if (lenW > 0.02f && rW <= lenW * 0.5f)
            {
                var cap = go.AddComponent<CapsuleCollider>();
                cap.direction = axis;
                cap.radius = Mathf.Max(rL, minLocal);
                cap.height = Mathf.Max(lenLocal, cap.radius * 2f);
                cap.center = midLocal;
                cap.material = RagdollMaterial();
            }
            else
            {
                // сфера должна стоять на середине сегмента, а не в начале кости,
                // иначе стопа/кисть остаются без объёма на своём конце
                var sph = go.AddComponent<SphereCollider>();
                sph.radius = Mathf.Max(rL, minLocal);
                sph.center = midLocal;
                sph.material = RagdollMaterial();
            }
        }
        return list;
    }

    /// <summary>
    /// СТОПА И ПЯТКА.
    ///
    /// Кость стопы идёт от лодыжки ВНИЗ-ВПЕРЁД к носку, а пятка лежит
    /// ПОЗАДИ лодыжки. Капсула вдоль кости пятку не покрывает — из-за этого
    /// 88% геометрии стопы оставалось без коллайдера и стопа уходила под пол
    /// на 8–9 см, что делает обучение стоянию невозможным.
    ///
    /// Поэтому стопа получает КОРОБКУ, построенную по реальным вершинам меша:
    /// она накрывает и носок, и пятку, и подошву.
    /// </summary>
    /// <summary>
    /// Вершины, у которых ДОМИНИРУЮЩАЯ кость скиннинга входит в заданный набор.
    /// Радиус не годится: он захватывает голень и коробка стопы раздувается
    /// с 25 см до 42 см. Веса скиннинга дают точную принадлежность.
    /// </summary>
    static List<Vector3> CollectVertsBySkinWeights(GameObject root, HashSet<string> boneNames)
    {
        var result = new List<Vector3>();

        foreach (var sm in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (sm == null || !sm.enabled || sm.sharedMesh == null) continue;
            sm.forceMatrixRecalculationPerRender = true;

            var mesh = sm.sharedMesh;
            var bones = sm.bones;
            var weights = mesh.boneWeights;
            if (bones == null || bones.Length == 0 || weights == null || weights.Length == 0) continue;

            // индексы костей, которые нам нужны
            var wanted = new HashSet<int>();
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && boneNames.Contains(bones[i].name)) wanted.Add(i);
            if (wanted.Count == 0) continue;

            var baked = new Mesh();
            sm.BakeMesh(baked, true);
            var vs = baked.vertices;
            var m = sm.transform.localToWorldMatrix;
            int n = Mathf.Min(vs.Length, weights.Length);

            for (int i = 0; i < n; i++)
            {
                var bw = weights[i];
                int best = -1;
                float bestW = 0f;
                // ищем доминирующую кость
                if (bw.weight0 > bestW) { bestW = bw.weight0; best = bw.boneIndex0; }
                if (bw.weight1 > bestW) { bestW = bw.weight1; best = bw.boneIndex1; }
                if (bw.weight2 > bestW) { bestW = bw.weight2; best = bw.boneIndex2; }
                if (bw.weight3 > bestW) { bestW = bw.weight3; best = bw.boneIndex3; }

                if (best >= 0 && wanted.Contains(best))
                    result.Add(m.MultiplyPoint3x4(vs[i]));
            }
            Object.DestroyImmediate(baked);
        }
        return result;
    }

    /// <summary>
    /// ГЛАЗ: сфера ровно по глазному яблоку + точка вращения в его ЦЕНТРЕ.
    ///
    /// Человеческий глаз вращается внутри орбиты вокруг собственного центра.
    /// Если крутить вокруг кости (она смещена от центра яблока на 6.5 мм),
    /// глаз при повороте на 45° вылезает из орбиты на 2.5 см.
    /// Поэтому центр сферы и якорь шарнира ставятся в центр меша.
    /// </summary>
    static readonly Dictionary<string, Vector3> EyeLocalCenter = new Dictionary<string, Vector3>();

    static bool BuildEyeCollider(Transform eye, float scale, GameObject root, out string info)
    {
        info = "";
        var verts = CollectVertsBySkinWeights(root, new HashSet<string> { eye.name });
        if (verts.Count < 8) { info = $"вершин мало ({verts.Count})"; return false; }

        Vector3 c = Vector3.zero;
        foreach (var v in verts) c += v;
        c /= verts.Count;

        float r = 0f;
        foreach (var v in verts) r = Mathf.Max(r, Vector3.Distance(v, c));
        if (r < 0.005f) { info = $"радиус мал ({r:F4})"; return false; }

        Vector3 localCenter = eye.InverseTransformPoint(c);
        EyeLocalCenter[eye.name] = localCenter;

        foreach (var col in eye.gameObject.GetComponents<Collider>()) Object.DestroyImmediate(col);

        var sph = eye.gameObject.AddComponent<SphereCollider>();
        sph.center = localCenter;
        // чуть меньше габарита, чтобы яблоко не выпирало за веко
        sph.radius = (r * 0.94f) / scale;
        sph.material = RagdollMaterial();

        info = $"сфера r={r * 0.94f:F4} м, центр смещён от кости на " +
               $"{Vector3.Distance(localCenter, Vector3.zero) * scale:F4} м";
        return true;
    }

    /// <summary>
    /// СТОПА: три сферы по подошве — пятка, середина, носок.
    ///
    /// Коробка не годится: ось-выровненный бокс в локальных осях повёрнутой
    /// кости раздувается (выходило 34 см высоты), его углы уходят под пол и
    /// поднимают всю куклу. Три сферы повторяют подошву и дают ровную опору —
    /// именно то, что нужно для обучения стоянию.
    /// </summary>
    static bool BuildFootCollider(Transform foot, Transform toe, float scale, GameObject root, out string info)
    {
        info = "";
        var names = new HashSet<string> { foot.name };
        if (toe != null) names.Add(toe.name);
        var verts = CollectVertsBySkinWeights(root, names);
        if (verts.Count < 8) { info = $"?????? ???? ({verts.Count})"; return false; }

        // ??? ??????? ????? ? ??????? ??????, ????? ????????? ? ?????????
        // ??????? ????? ????? ??????????. ?????? ????? ???????? ??????? ?
        // ????????? ???????? ? ????? ???????? 0.50 x 0.14 x 0.28 ? ?
        // ???????????? ?????.
        float s = foot.lossyScale.y;
        if (s < 1e-4f) s = 1f;

        // ??????? ????? ? ????
        Vector3 wmin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 wmax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        foreach (var v in verts)
        {
            wmin = Vector3.Min(wmin, v);
            wmax = Vector3.Max(wmax, v);
        }

        float wWidth = Mathf.Max(0.04f, wmax.x - wmin.x);
        float wLength = Mathf.Max(0.04f, wmax.z - wmin.z);
        // ---- ОПОРА СТОПЫ: СФЕРЫ по мешу (не коробки) ----
        //
        // ЗАМЕР (bone_mesh.log): коробка на дочернем объекте кости ВСЕГДА
        // наклоняется вместе с костью (36..102° от вертикали), потому что
        // дочерний трансформ наследует поворот родителя. Контр-поворот,
        // записанный при сборке, физика сбивает в первом же кадре.
        //
        // СФЕРА не зависит от поворота — она круглая при любом наклоне кости.
        // Поэтому ставим НАБОР СФЕР по реальным вершинам подошвы, отдельно
        // под пятку и под пальцы (лапа двухсоставная).
        //
        // Центры берём из меша в локальных координатах кости, радиус
        // подбираем так, чтобы сферы не выступали за габарит лапы.
        foreach (var c in foot.gameObject.GetComponents<Collider>()) Object.DestroyImmediate(c);
        if (toe != null)
            foreach (var c in toe.gameObject.GetComponents<Collider>()) Object.DestroyImmediate(c);

        // убрать прежние держатели плит
        foreach (var t in foot.root.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.EndsWith("_Plate")) continue;
            if (t.GetComponent<Collider>() == null) continue;
            Object.DestroyImmediate(t.gameObject);
        }

        float sFoot = Mathf.Max(1e-4f, foot.lossyScale.y);
        const float soleR = 0.030f;          // радиус опорной сферы, м
        float rLocal = soleR / sFoot;

        // делим вершины на пятку и пальцы по позиции кости Toe
        Vector3 fwd = toe != null ? (toe.position - foot.position) : Vector3.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
        fwd.Normalize();
        float splitDist = toe != null ? Vector3.Dot(toe.position - foot.position, fwd) : 0f;

        var heelV = new List<Vector3>();
        var toeV = new List<Vector3>();
        foreach (var v in verts)
        {
            float d = Vector3.Dot(v - foot.position, fwd);
            if (d < splitDist) heelV.Add(v); else toeV.Add(v);
        }

        // ставим сферы по нижним вершинам, кластеризуя по сетке
        System.Func<List<Vector3>, Transform, int> placeSpheres = (vs, bone) =>
        {
            if (vs.Count == 0) return 0;
            float yMin = float.MaxValue;
            foreach (var v in vs) yMin = Mathf.Min(yMin, v.y);
            // берём только нижнюю четверть — это подошва
            float yCut = yMin + 0.03f;
            var cells = new Dictionary<(int, int), float>();
            foreach (var v in vs)
            {
                if (v.y > yCut) continue;
                int cx = Mathf.RoundToInt(v.x / (soleR * 1.7f));
                int cz = Mathf.RoundToInt(v.z / (soleR * 1.7f));
                var k = (cx, cz);
                if (!cells.ContainsKey(k) || v.y < cells[k]) cells[k] = v.y;
            }
            int made = 0;
            float bs = Mathf.Max(1e-4f, bone.lossyScale.y);
            foreach (var kv in cells)
            {
                float cx = kv.Key.Item1 * soleR * 1.7f;
                float cz = kv.Key.Item2 * soleR * 1.7f;
                Vector3 centerWorld = new Vector3(cx, yMin + soleR, cz);
                var sph = bone.gameObject.AddComponent<SphereCollider>();
                sph.radius = soleR / bs;
                sph.center = bone.InverseTransformPoint(centerWorld);
                sph.material = RagdollMaterial();
                made++;
            }
            return made;
        };

        int heelN = placeSpheres(heelV, foot);
        int toeN = toe != null ? placeSpheres(toeV, toe) : 0;

        info = "сфер " + (heelN + toeN) + " (пятка " + heelN + ", пальцы " + toeN +
               ") x r=" + soleR.ToString("F3") + " м, подошва Y=" + wmin.y.ToString("F4") +
               ", наклон кости " + Vector3.Angle(foot.up, Vector3.up).ToString("F0") + "°";
        return heelN > 0;
        return true;
    }

    /// <summary>Вершины меша в мире рядом с указанными костями.</summary>
    static List<Vector3> CollectVertsNear(GameObject root, Transform[] bones, float radius)
    {
        var result = new List<Vector3>();
        var pos = bones.Where(b => b != null).Select(b => b.position).ToArray();
        if (pos.Length == 0) return result;

        foreach (var sm in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (sm == null || !sm.enabled) continue;
            sm.forceMatrixRecalculationPerRender = true;
            var baked = new Mesh();
            sm.BakeMesh(baked, true);
            var vs = baked.vertices;
            var m = sm.transform.localToWorldMatrix;
            for (int i = 0; i < vs.Length; i++)
            {
                Vector3 w = m.MultiplyPoint3x4(vs[i]);
                for (int k = 0; k < pos.Length; k++)
                    if ((w - pos[k]).sqrMagnitude <= radius * radius) { result.Add(w); break; }
            }
            Object.DestroyImmediate(baked);
        }
        return result;
    }

    /// <summary>Ось капсулы (0=X, 1=Y, 2=Z), ближайшая к направлению кости.</summary>
    static int DominantAxis(Vector3 v)
    {
        float ax = Mathf.Abs(v.x), ay = Mathf.Abs(v.y), az = Mathf.Abs(v.z);
        if (ay >= ax && ay >= az) return 1;
        if (ax >= az) return 0;
        return 2;
    }

    /// <summary>
    /// Длина кости до «главного» ребёнка: продолжение цепочки, а не боковой jiggle.
    /// Из детей, идущих в ту же сторону, что и родитель→кость, берём самый длинный.
    /// </summary>
    static float SegmentLength(Transform b, out Transform mainChild)
    {
        mainChild = null;
        Vector3 inDir = Vector3.up;
        if (b.parent != null)
        {
            Vector3 d = b.position - b.parent.position;
            if (d.sqrMagnitude > 1e-8f) inDir = d.normalized;
        }

        float bestScore = float.NegativeInfinity;
        float bestLen = 0f;

        foreach (Transform c in b)
        {
            if (c.name == "Body") continue;
            Vector3 d = c.position - b.position;
            float len = d.magnitude;
            if (len < 1e-5f) continue;
            float dot = Vector3.Dot(d / len, inDir);
            float score = (dot > 0.5f) ? (1f + len) : (dot + len * 0.1f);
            if (score > bestScore) { bestScore = score; bestLen = len; mainChild = c; }
        }
        return bestLen;
    }

    static PhysicsMaterial _mat;
    static PhysicsMaterial RagdollMaterial()
    {
        if (_mat != null) return _mat;
        // Трение поднято с 0.6 до 1.0: замер (foot_motion) показал, что при
        // 0.6 стопа скользила по полу и уезжала на 2 м — кукла падала не от
        // потери равновесия, а от проскальзывания опоры. Combine=Maximum
        // вместе с трением пола 1.2/1.4 даёт сцепление, на котором стойка
        // вообще возможна.
        _mat = new PhysicsMaterial("RagdollMat")
        {
            dynamicFriction = 1.0f,
            staticFriction = 1.1f,
            bounciness = 0.0f,
            frictionCombine = PhysicsMaterialCombine.Maximum,
            bounceCombine = PhysicsMaterialCombine.Minimum,
        };
        return _mat;
    }

    /// <summary>Радиус коллайдера в метрах по типу кости.</summary>
    static float RadiusFor(string name, float lenW)
    {
        string n = name;
        // Кости-кончики — это маркеры конца сегмента, а не отдельные объёмы.
        // Если дать им полноценный радиус, они бьются с соседями по цепочке
        // (кончик пальца в ладони, кончик волоса в шее). Держим их тонкими.
        if (IsEndMarker(n)) return 0.008f;
        if (n.Contains("EyeBall")) return 0.018f;
        if (n.Contains("Eyelid") || n.Contains("EyeLID")) return 0.015f;
        if (n.Contains("Jiggle")) return 0.020f;
        if (n.Contains("Hair")) return 0.018f;
        if (n.Contains("Ear Ring") || n.Contains("Earing")) return 0.020f;
        if (n.Contains("Ear")) return 0.022f;
        if (n.StartsWith("Tail")) return 0.035f;
        if (IsFinger(n)) return 0.009f;
        if (n == "Left Toe" || n == "Right Toe") return 0.030f;
        if (n.Contains("ShoulderPad")) return 0.045f;
        if (n == "Jaw") return 0.045f;
        if (n == "Neck") return 0.058f;
        // ГОЛОВА: меш головы включает волосы и уши — его габарит
        // 0.38 x 0.36 x 0.47 м (замер fit_probe). Коллайдер r=0.10 был
        // вчетверо меньше, и при падении голова с волосами уходила под пол
        // на 43 см (9205 вершин из 51511). Ставим сферу по мешу.
        if (n == "Head") return 0.185f;
        if (n == "Chest") return 0.130f;
        if (n == "Spine") return 0.125f;
        if (n == "Hips") return 0.135f;
        if (n.Contains("Shoulder")) return 0.055f;
        if (n.Contains("Elbow")) return 0.045f;
        if (n.Contains("Hand")) return 0.038f;
        if (n.Contains("Arm")) return 0.055f;
        if (n.Contains("Knee")) return 0.060f;
        if (n.Contains("Foot")) return 0.048f;
        if (n.Contains("leg")) return 0.080f;
        return Mathf.Clamp(lenW * 0.14f, 0.015f, 0.060f);
    }

    // ==================================================================
    //  ШАРНИРЫ
    // ==================================================================

    static int CreateJoints(List<Rigidbody> bodies, Dictionary<string, Vector3> axes)
    {
        int made = 0;
        foreach (var rb in bodies)
        {
            var child = rb.transform;
            // ближайший предок с телом
            Rigidbody parentBody = null;
            var p = child.parent;
            while (p != null) { var prb = p.GetComponent<Rigidbody>(); if (prb != null) { parentBody = prb; break; } p = p.parent; }
            if (parentBody == null) continue;   // корень (Hips)

            var spec = SpecFor(child.name, child);

            var j = child.gameObject.GetComponent<ConfigurableJoint>();
            if (j == null) j = child.gameObject.AddComponent<ConfigurableJoint>();

            j.connectedBody = parentBody;
            j.autoConfigureConnectedAnchor = false;

            // ГЛАЗ: вращаем вокруг ЦЕНТРА ЯБЛОКА, а не вокруг кости.
            // Кость смещена от центра сферы на 6.5 мм — при повороте на 45°
            // это выталкивает яблоко из орбиты на 2.5 см.
            if (child.name.EndsWith("EyeBall") && EyeLocalCenter.TryGetValue(child.name, out var eyeC))
            {
                j.anchor = eyeC;
                j.connectedAnchor = parentBody.transform.InverseTransformPoint(child.TransformPoint(eyeC));
            }
            else
            {
                j.anchor = Vector3.zero;
                j.connectedAnchor = parentBody.transform.InverseTransformPoint(child.position);
            }
            j.configuredInWorldSpace = false;
            j.enableCollision = false;
            // проекция держит скелет связным под нагрузкой шаров
            j.projectionMode = JointProjectionMode.PositionAndRotation;
            j.projectionDistance = 0.01f;
            j.projectionAngle = 5f;
            j.rotationDriveMode = RotationDriveMode.XYAndZ;

            // СУДОРОГИ ПАЛЬЦЕВ.
            // Замер (tremor): у 59 шарниров пальцев maximumForce оставался
            // float.MaxValue (3.4e38) — «бесконечная» мышца. Физика бросала
            // пальцы со скоростью 69.8 рад/с: заказчик видит «распальцовку».
            //
            // Обнуление драйва НЕ помогло (стало 211 рад/с) — свободные
            // пальцы просто болтаются. Пальцам нужен УМЕРЕННЫЙ привод:
            // достаточный, чтобы держать позу, но не бесконечный.
            bool isFingerJoint = IsFinger(child.name) ||
                                 child.name.Contains("_end") ||
                                 child.name.Contains("jnt_end");
            if (isFingerJoint)
            {
                j.slerpDrive = new JointDrive
                {
                    positionSpring = 800f,
                    positionDamper = 60f,
                    maximumForce = 40f
                };
                j.targetRotation = Quaternion.identity;
            }
            else
            {
                j.slerpDrive = new JointDrive
                {
                    positionSpring = 0f,
                    positionDamper = 0f,
                    maximumForce = 0f
                };
            }

            Vector3 ax = axes.TryGetValue(child.name, out var a) ? a : Vector3.up;
            if (ax.sqrMagnitude < 1e-6f) ax = Vector3.up;
            j.axis = ax;

            // вторичная ось — любая перпендикулярная
            Vector3 sec = Vector3.Cross(ax, Vector3.forward);
            if (sec.sqrMagnitude < 0.01f) sec = Vector3.Cross(ax, Vector3.right);
            j.secondaryAxis = sec.normalized;

            // поступательные степени — жёстко
            j.xMotion = ConfigurableJointMotion.Locked;
            j.yMotion = ConfigurableJointMotion.Locked;
            j.zMotion = ConfigurableJointMotion.Locked;

            var loX = j.lowAngularXLimit;
            var hiX = j.highAngularXLimit;

            if (spec.hinge)
            {
                // ВАЖНО: положительное направление angularX у ConfigurableJoint
                // противоположно повороту вокруг child.axis — измерено числом
                // (силовой тест: лимит -2..140 пускал выгиб на 140° назад).
                // Поэтому анатомический сгиб [lo..hi] задаётся как [-hi..-lo]:
                // хотим 0..140 → ставим -140..0 (+2° — допуск на прямую конечность).
                loX.limit = -Mathf.Max(spec.highX, 0f);
                hiX.limit = -Mathf.Min(spec.lowX, 0f);
            }
            else
            {
                loX.limit = Mathf.Clamp(spec.lowX, -180f, 180f);
                hiX.limit = Mathf.Clamp(spec.highX, -180f, 180f);
            }
            j.lowAngularXLimit = loX;
            j.highAngularXLimit = hiX;

            if (spec.hinge)
            {
                // ПЕТЛЯ: только одна ось
                j.angularXMotion = ConfigurableJointMotion.Limited;
                j.angularYMotion = ConfigurableJointMotion.Locked;
                j.angularZMotion = ConfigurableJointMotion.Locked;
                var s1 = j.angularYLimit; s1.limit = 0f; j.angularYLimit = s1;
                var s2 = j.angularZLimit; s2.limit = 0f; j.angularZLimit = s2;
            }
            else
            {
                j.angularXMotion = ConfigurableJointMotion.Limited;
                j.angularYMotion = ConfigurableJointMotion.Limited;
                j.angularZMotion = ConfigurableJointMotion.Limited;
                var s1 = j.angularYLimit; s1.limit = spec.swing1; j.angularYLimit = s1;
                var s2 = j.angularZLimit; s2.limit = spec.swing2; j.angularZLimit = s2;
            }

            made++;
        }
        return made;
    }

    /// <summary>
    /// Стартовая поза куклы: руки по швам, ноги прямые.
    /// Опирается на T-позу (ноги и так прямые) и поворачивает плечи вниз
    /// вокруг мировой оси Z. Детерминированно и проверяемо числами.
    /// </summary>
    static void StandPose(GameObject root, Dictionary<string, Transform> idx)
    {
        // T-поза: левая рука смотрит в -X, правая в +X.
        // Поворот вокруг +Z: (-1,0,0) -> вниз при +90°, (1,0,0) -> вниз при -90°.
        //
        // НЕ 90°, а 88°: рука почти вертикальна, как у человека «смирно».
        // При 72° рука не вертикальна, и гравитация доворачивает её к бедру —
        // замер показал, что зазор падал с 21 см до 1.7 см за 1.5 секунды.
        float drop = 88f;

        RotateWorld(idx, "Left Arm", Quaternion.AngleAxis(drop, Vector3.forward));
        RotateWorld(idx, "Right Arm", Quaternion.AngleAxis(-drop, Vector3.forward));

        // ОТВЕДЕНИЕ НАРУЖУ: рука чуть в стороне от бедра, чтобы даже при
        // вертикальном висе кисть не касалась тела.
        RotateWorld(idx, "Left Arm", Quaternion.AngleAxis(-10f, Vector3.forward));
        RotateWorld(idx, "Right Arm", Quaternion.AngleAxis(10f, Vector3.forward));

        // локти чуть согнуты — как у человека в расслабленной стойке
        RotateWorld(idx, "Left Elbow", Quaternion.AngleAxis(6f, Vector3.up));
        RotateWorld(idx, "Right Elbow", Quaternion.AngleAxis(-6f, Vector3.up));

        // проверить результат числом: расстояние от кисти до бедра
        CheckHandClearance(idx, "Left", "Left leg");
        CheckHandClearance(idx, "Right", "Right leg");

        // проверить результат числом
        if (idx.TryGetValue("Left Shoulder", out var ls) && idx.TryGetValue("Left Hand", out var lh))
        {
            float a = Vector3.Angle(lh.position - ls.position, Vector3.down);
            L($"[S15] левая рука от вертикали вниз: {a:F1}°");
        }
        if (idx.TryGetValue("Right Shoulder", out var rs) && idx.TryGetValue("Right Hand", out var rh))
        {
            float a = Vector3.Angle(rh.position - rs.position, Vector3.down);
            L($"[S15] правая рука от вертикали вниз: {a:F1}°");
        }
        Physics.SyncTransforms();
    }

    /// <summary>
    /// Замер: насколько кисть и пальцы отстоят от бедра по горизонтали.
    /// Если меньше 4 см — рука будет задевать бедро при ходьбе и стойке.
    /// </summary>
    static void CheckHandClearance(Dictionary<string, Transform> idx, string side, string legBone)
    {
        if (!idx.TryGetValue(side + " Hand", out var hand)) return;
        if (!idx.TryGetValue(legBone, out var leg)) return;

        Vector3 h = hand.position; h.y = 0f;
        Vector3 l = leg.position; l.y = 0f;
        float gap = Vector3.Distance(h, l) * 100f;

        string verdict = gap < 4f ? "ТЕСНО (будет задевать)" : "свободно";
        L($"[S15] зазор кисть-бедро {side}: {gap:F1} см — {verdict}");
    }

    static void RotateWorld(Dictionary<string, Transform> idx, string bone, Quaternion delta)
    {
        if (!idx.TryGetValue(bone, out var t)) return;
        t.rotation = delta * t.rotation;
    }

    // ==================================================================
    //  ВСПОМОГАТЕЛЬНОЕ
    // ==================================================================

    /// <summary>Слой 8 = Ragdoll, без самоколлизий.</summary>
    static void EnsureLayers()
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0) { Debug.LogWarning("[S15] TagManager не найден"); return; }
        var so = new SerializedObject(assets[0]);
        var layers = so.FindProperty("layers");
        if (layers == null || layers.arraySize <= RagdollLayer) return;

        var el = layers.GetArrayElementAtIndex(RagdollLayer);
        if (string.IsNullOrEmpty(el.stringValue))
        {
            el.stringValue = "Ragdoll";
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            L("[S15] создан слой 8 = Ragdoll");
        }

        // Самоколлизии ВКЛЮЧЕНЫ: иначе рука проходит сквозь торс.
        // Пересечения соседних костей по цепочке гасятся точечно в рантайме
        // (RagdollRig строит список игнорируемых пар), иначе сустав не согнуть.
        Physics.IgnoreLayerCollision(RagdollLayer, RagdollLayer, false);
        L($"[S15] слой {RagdollLayer}: самоколлизии включены, соседи по цепочке игнорируются");
    }

    /// <summary>
    /// Пол: заменяет тонкий MeshCollider от Plane на толстый BoxCollider.
    /// Тонкая поверхность пропускает мелкие коллайдеры (пальцы, jiggle),
    /// из-за чего части тела оказываются под полом.
    /// </summary>
    static void FixFloor()
    {
        var floor = GameObject.Find("Floor");
        if (floor == null) { L("[S15] пол не найден — создаю"); floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.name = "Floor"; }

        var old = floor.GetComponent<Collider>();
        float sizeX = 80f, sizeZ = 80f, topY = 0f;
        if (old != null)
        {
            sizeX = old.bounds.size.x; sizeZ = old.bounds.size.z; topY = old.bounds.max.y;
            Object.DestroyImmediate(old);
        }

        var box = floor.AddComponent<BoxCollider>();
        // Толщина 3 м: тонкий пол (1 м) тонкая плита подошвы всё равно
        // проскакивает за один шаг при непрерывном контроле. Толстый пол
        // даёт запас, и стопа не уходит на -0.3 м.
        const float thickness = 3.0f;
        // размеры задаются в ЛОКАЛЬНЫХ единицах, а у Plane масштаб 8 —
        // без деления пол выходит 640 м вместо 80
        Vector3 s = floor.transform.lossyScale;
        float sx = Mathf.Max(0.0001f, Mathf.Abs(s.x));
        float sy = Mathf.Max(0.0001f, Mathf.Abs(s.y));
        float sz = Mathf.Max(0.0001f, Mathf.Abs(s.z));
        box.size = new Vector3(sizeX / sx, thickness / sy, sizeZ / sz);
        // верхняя плоскость остаётся на прежнем уровне
        box.center = new Vector3(0f, -box.size.y * 0.5f, 0f);
        floor.transform.position = new Vector3(floor.transform.position.x, topY, floor.transform.position.z);

        // ТРЕНИЕ ПОЛА.
        // Замер (foot_motion): без высокого трения стопа скользила и уезжала
        // на 2 метра назад — кукла «падала» не от потери равновесия, а от
        // проскальзывания опоры. Стойка невозможна, пока пол скользкий.
        var floorMat = new PhysicsMaterial("FloorGrip")
        {
            dynamicFriction = 1.2f,
            staticFriction = 1.4f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Maximum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };
        box.material = floorMat;

        Physics.SyncTransforms();

        L($"[S15] пол: MeshCollider → BoxCollider {sizeX:F0}×{thickness:F1}×{sizeZ:F0} м " +
          $"(bounds {box.bounds.size.x:F0}×{box.bounds.size.y:F1}×{box.bounds.size.z:F0}), верх на Y={box.bounds.max.y:F3}, " +
          $"трение {floorMat.dynamicFriction:F1}/{floorMat.staticFriction:F1}");
    }

    static void CleanRagdoll(GameObject root)
    {
        foreach (var j in root.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(j);
        foreach (var rb in root.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
        foreach (var c in root.GetComponentsInChildren<Collider>(true))
            if (c.GetComponent<SkinnedMeshRenderer>() == null) Object.DestroyImmediate(c);
        foreach (var r in root.GetComponentsInChildren<RagdollRig>(true)) Object.DestroyImmediate(r);
    }

    /// <summary>
    /// Ставит куклу подошвами на пол по низу запечённой геометрии.
    /// BakeMesh может отдавать позу с задержкой, поэтому сдвиг повторяется
    /// до сходимости — так результат не зависит от порядка обновления меша.
    /// </summary>
    static void DropToFloor(GameObject root)
    {
        Physics.SyncTransforms();
        float first = RagdollUtil.MeshMinY(root);
        if (first == float.MaxValue) return;

        float total = 0f;
        for (int iter = 0; iter < 6; iter++)
        {
            float minY = RagdollUtil.MeshMinY(root);
            if (minY == float.MaxValue) break;
            if (Mathf.Abs(minY) < 0.001f) break;
            root.transform.position += new Vector3(0f, -minY, 0f);
            total += -minY;
            Physics.SyncTransforms();
        }
        L($"[S15] пол: старт {first:F4} → суммарный сдвиг {total:F4} м, " +
          $"итог меша {RagdollUtil.MeshMinY(root):F4}, коллайдеров {RagdollUtil.ColliderMinY(root):F4}");
    }

    static void WriteReport(GameObject root, Rigidbody[] bodies)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# RAGDOLL BUILD REPORT");
        sb.AppendLine($"bodies={bodies.Length}");
        sb.AppendLine($"joints={root.GetComponentsInChildren<ConfigurableJoint>(true).Length}");
        sb.AppendLine($"totalMass={TotalMass}");
        float sum = 0f;
        foreach (var b in bodies) sum += b.mass;
        sb.AppendLine($"sumMass={sum:F4}");
        sb.AppendLine();
        sb.AppendLine("name,mass,collider,radiusWorld,lenWorld,jointType,lowX,highX,swing1,swing2");
        var ci = CultureInfo.InvariantCulture;
        float scale = root.transform.Find("Armature")?.lossyScale.x ?? 1f;

        foreach (var b in bodies)
        {
            string col = "-"; float r = 0f, len = 0f;
            var cap = b.GetComponent<CapsuleCollider>();
            var sph = b.GetComponent<SphereCollider>();
            if (cap != null) { col = "capsule"; r = cap.radius * scale; len = cap.height * scale; }
            else if (sph != null) { col = "sphere"; r = sph.radius * scale; len = r * 2f; }

            var j = b.GetComponent<ConfigurableJoint>();
            string jt = "-"; float lo = 0, hi = 0, s1 = 0, s2 = 0;
            if (j != null)
            {
                bool hinge = j.angularYMotion == ConfigurableJointMotion.Locked;
                jt = hinge ? "hinge" : "ball";
                // для петель показываем АНАТОМИЧЕСКИЙ диапазон [lo..hi],
                // а не сырые значения Unity (они инвертированы)
                float rawLo = j.lowAngularXLimit.limit;
                float rawHi = j.highAngularXLimit.limit;
                if (hinge) { lo = -rawHi; hi = -rawLo; }
                else { lo = rawLo; hi = rawHi; }
                s1 = j.angularYLimit.limit; s2 = j.angularZLimit.limit;
            }
            sb.AppendLine(string.Join(",", new[]
            {
                b.name.Replace(",", " "),
                b.mass.ToString("F4", ci),
                col,
                r.ToString("F4", ci),
                len.ToString("F4", ci),
                jt,
                lo.ToString("F1", ci), hi.ToString("F1", ci),
                s1.ToString("F1", ci), s2.ToString("F1", ci),
            }));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, sb.ToString());
        File.WriteAllText(ReportPath.Replace(".log", "_unity.log"), Log.ToString());
        L($"[S15] отчёт: {ReportPath}");
    }
}
