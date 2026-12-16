using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРОВЕРКА КЛОНА И КЛИПА — замер, а не осмотр глазами.
///
/// Отвечает на три вопроса заказчика:
///   1. Клон работает: кости совпадают с Roxy, клип зациклен, едет 1.15 м/с;
///   2. Клип НЕ ломает лимиты суставов (если ломает — сообщить какие);
///   3. Амплитуда клипа влезает в то, что привод вообще способен задать
///      (SetTarget2D ограничен ±45°, а у сустава свои лимиты).
///
/// ПОЧЕМУ ЭТО ВАЖНО СЧИТАТЬ, А НЕ СМОТРЕТЬ.
/// Если клип требует от колена 90°, а привод упирается в 60°, то
/// poseReward физически недостижим в этой части цикла: политика будет
/// вечно получать штраф за «несоответствие эталону», которое невозможно
/// исправить. Это ровно тот случай, когда обучение выглядит рабочим,
/// но не может сойтись.
/// </summary>
public static class RoxyCloneCheck
{
    const string ScenePath = "Assets/Scenes/Stage18_Clone.unity";
    const string ReportPath = @"C:\SAIRON\RoxyBase\Docs\clone_check.log";

    static readonly StringBuilder Log = new StringBuilder();
    static void L(string s) { Log.AppendLine(s); Debug.Log("[CLONECHK] " + s); }

    static readonly string[] MotorJoints =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    [MenuItem("RoxyClone/Проверить Клона и клип")]
    public static void Check()
    {
        Log.Clear();
        L($"# ПРОВЕРКА КЛОНА И КЛИПА {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var cloneGO = GameObject.Find("ROXY_CLONE");
        var live = GameObject.Find("ROXY_MASTER");
        if (cloneGO == null) { L("НЕТ ROXY_CLONE"); Finish(1); return; }
        if (live == null) { L("НЕТ ROXY_MASTER"); Finish(1); return; }

        var clone = cloneGO.GetComponent<RoxyClone>();
        var motion = cloneGO.GetComponent<KinematicRootMotion>();
        if (clone == null) { L("НЕТ RoxyClone"); Finish(1); return; }

        clone.sourceRoot = live.transform;
        clone.Build();

        // КЛИП: по умолчанию сглаженный (если он собран), иначе исходный.
        // Путь можно задать через -clip <path>.
        string clipArg = null;
        var argv = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < argv.Length - 1; i++) if (argv[i] == "-clip") clipArg = argv[i + 1];

        const string smoothPath = "Assets/Roxy/Clips/CLONE_Walk_Smooth.anim";
        string usePath = clipArg;
        if (string.IsNullOrEmpty(usePath))
        {
            // ИСХОДНЫЙ клип, а не сглаженный.
            // ЗАМЕР: сглаживание окном 5/9/15 уменьшало плечи только
            // 25.0 -> 24.3 -> 23.6 -> 23.5°, то есть насыщается: это не пик,
            // а постоянное смещение позы плеча относительно позы покоя.
            // При этом окно 15 ломало шов петли. Клип менять не нужно:
            // плечи агентом не управляются (шаг 2 — только ноги), а колено
            // лечится расширением размаха КОМАНДЫ, а не правкой анимации.
            usePath = "Assets/Roxy/Clips/CLONE_Walk_Loop.anim";
        }

        var chosen = AssetDatabase.LoadAssetAtPath<AnimationClip>(usePath);
        if (chosen != null) { clone.walkClip = chosen; L($"использую клип: {usePath}"); }
        else L($"клип не загружен: {usePath} (остаётся исходный)");

        // ---- 1. КОСТИ И КЛИП ----
        var animator = clone.animator;
        L($"Animator: {(animator != null)}");
        if (animator == null) { Finish(1); return; }

        L($"клип: {(clone.walkClip != null ? clone.walkClip.name : "НЕТ")}, " +
          $"длина {(clone.walkClip != null ? clone.walkClip.length : 0f):F3} с, " +
          $"зациклен={IsLooping(clone.walkClip)}");
        L($"кость-сопоставление с живой Roxy: {clone.MatchedBones} из {clone.BoneCount}");

        if (motion != null)
            L($"движение Клона: speed={motion.speed:F2} м/с, direction={motion.direction}, " +
              $"loopDistance={motion.loopDistance}, moving={motion.moving}");

        var cloneRoot = animator.transform;
        var liveRoot = live.transform;

        // ---- 2. СЭМПЛИРОВАНИЕ КЛИПА: амплитуда по 12 моторным суставам ----
        L("");
        L("## АМПЛИТУДА КЛИПА ПРОТИВ ЛИМИТОВ СУСТАВОВ");
        L("bone | maxDelta_deg | jointLimit_deg | driveCap_deg | verdict");

        if (clone.walkClip == null) { L("клипа нет — нечего мерить"); Finish(1); return; }

        // поза покоя Клона = текущая (после Build он в стойке)
        var restClone = new Dictionary<string, Quaternion>();
        foreach (var n in MotorJoints)
        {
            var t = FindBone(cloneRoot, n);
            if (t != null) restClone[n] = t.localRotation;
        }

        // лимиты суставов живой Roxy
        var muscles = live.GetComponent<RoxyMuscles>();
        muscles.EnsureInit();
        var limits = new Dictionary<string, float>();
        var axes = new Dictionary<string, Vector3>();
        foreach (var m in muscles.All)
        {
            var j = m.joint;
            if (j == null) continue;
            float maxAng = Mathf.Max(
                Mathf.Abs(j.lowAngularXLimit.limit),
                Mathf.Abs(j.highAngularXLimit.limit));
            float y = Mathf.Abs(j.angularYLimit.limit);
            float z = Mathf.Abs(j.angularZLimit.limit);
            limits[m.bone] = Mathf.Max(maxAng, Mathf.Max(y, z));
            axes[m.bone] = m.axisLocal;
        }

        var keep = new Dictionary<Transform, Quaternion>();
        foreach (var t in cloneRoot.GetComponentsInChildren<Transform>(true)) keep[t] = t.localRotation;

        var maxDelta = new Dictionary<string, float>();
        foreach (var n in MotorJoints) maxDelta[n] = 0f;

        const int steps = 48;
        for (int i = 0; i <= steps; i++)
        {
            float time = clone.walkClip.length * i / steps;
            clone.walkClip.SampleAnimation(cloneRoot.gameObject, time);

            foreach (var n in MotorJoints)
            {
                var t = FindBone(cloneRoot, n);
                if (t == null || !restClone.ContainsKey(n)) continue;
                float a = Quaternion.Angle(restClone[n], t.localRotation);
                if (a > maxDelta[n]) maxDelta[n] = a;
            }
        }

        foreach (var kv in keep) kv.Key.localRotation = kv.Value;

        int violations = 0;
        foreach (var n in MotorJoints)
        {
            float md = maxDelta[n];
            float lim = limits.ContainsKey(n) ? limits[n] : -1f;
            const float driveCap = 45f;   // SetTarget2D: fwd/side клампятся в ±45°
            bool violates = lim > 0f && md > lim + 0.5f;
            bool driveShort = md > driveCap + 0.5f;
            if (violates) violations++;
            L($"{n} | {md:F1} | {(lim > 0f ? lim.ToString("F1") : "нет")} | {driveCap:F0} | " +
              $"{(violates ? "ЛОМАЕТ ЛИМИТ" : (driveShort ? "шире привода (±45°)" : "ок"))}");
        }

        L("");
        L($"ИТОГО: суставов с нарушением лимита = {violations}");

        // ---- 3. ДВИЖЕНИЕ: 1.15 м/с и зацикленность ----
        L("");
        L("## ДВИЖЕНИЕ И ЗАЦИКЛЕННОСТЬ");
        if (motion != null)
        {
            // KinematicRootMotion двигает объект в Update() на speed*deltaTime.
            // В batchmode без графики Update идёт, но проверить шаг можно и
            // расчётом: важна НАСТРОЙКА скорости, а не факт кадра.
            L($"настройка движения: speed={motion.speed:F3} м/с (номинал позы Клона 1.15), " +
              $"moving={motion.moving}, loopDistance={motion.loopDistance:F1} м, " +
              $"направление={motion.direction}");
            L($"за один цикл клипа ({(clone.walkClip != null ? clone.walkClip.length : 0f):F2} с) " +
              $"Клон проходит {motion.speed * (clone.walkClip != null ? clone.walkClip.length : 0f):F3} м");
        }
        else L("KinematicRootMotion ОТСУТСТВУЕТ — Клон не поедет");

        // шов петли: первая и последняя поза
        float seam = 0f;
        clone.walkClip.SampleAnimation(cloneRoot.gameObject, 0f);
        var first = new Dictionary<string, Quaternion>();
        foreach (var n in MotorJoints)
        {
            var t = FindBone(cloneRoot, n);
            if (t != null) first[n] = t.localRotation;
        }
        clone.walkClip.SampleAnimation(cloneRoot.gameObject, clone.walkClip.length - 1e-4f);
        foreach (var n in MotorJoints)
        {
            var t = FindBone(cloneRoot, n);
            if (t != null && first.ContainsKey(n))
                seam = Mathf.Max(seam, Quaternion.Angle(first[n], t.localRotation));
        }
        foreach (var kv in keep) kv.Key.localRotation = kv.Value;

        L($"шов петли: максимальный разрыв позы между кадром 0 и концом = {seam:F2}° " +
          $"(меньше 2° => петля гладкая)");

        L("");
        L($"ВЕРДИКТ: Клон {(clone.MatchedBones >= MotorJoints.Length ? "сопоставлен" : "НЕ полностью сопоставлен")}, " +
          $"клип {(seam < 2f ? "зациклен" : "шов заметен")}, " +
          $"нарушений лимитов {violations}");

        Finish(violations == 0 ? 0 : 2);
    }

    static bool IsLooping(AnimationClip clip)
    {
        if (clip == null) return false;
        var s = AnimationUtility.GetAnimationClipSettings(clip);
        return s.loopTime;
    }

    static Transform FindBone(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name == name) return t;
        return null;
    }

    static void Finish(int code)
    {
        System.IO.Directory.CreateDirectory(@"C:\SAIRON\RoxyBase\Docs");
        System.IO.File.WriteAllText(ReportPath, Log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }
}
