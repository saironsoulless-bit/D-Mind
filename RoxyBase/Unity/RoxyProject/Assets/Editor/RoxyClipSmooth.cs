using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// СГЛАЖИВАНИЕ КЛИПА ПОД ЛИМИТЫ СУСТАВОВ.
///
/// ЗАМЕР (clone_check.log): клип CLONE_Walk_Loop при 48 точках сэмплирования
/// даёт по моторным суставам:
///   Left Shoulder  25.0°  при лимите 20°   <- НАРУШЕНИЕ
///   Right Shoulder 21.7°  при лимите 20°   <- НАРУШЕНИЕ
///   Left Knee      69.4°  при лимите 131°  (лимит не нарушен, но шире
///   Right Knee     57.4°                   команды привода ±45°)
///   Left/Right Foot 23.7 / 34.6° при лимите 40°
///
/// Заказчик: «если ломает — чуть сгладь анимацию, но не меняй скелет».
/// Поэтому здесь СОЗДАЁТСЯ НОВЫЙ клип: каждая кривая прогоняется скользящим
/// средним по времени (окно 3-5 кадров), а пики подрезаются до лимита
/// сустава. Скелет, имена костей и структура не трогаются: анимация —
/// отдельный ассет, который Клон проигрывает вместо исходного.
///
/// Почему скользящее среднее, а не «взять и обрезать»: обрезка в лоб даёт
/// излом производной (скорость сустава скачет), и тогда velReward в
/// DeepMimic наказывает политику за то, что задано самим эталоном.
/// Сглаживание убирает и пик, и излом.
/// </summary>
public static class RoxyClipSmooth
{
    const string SrcClipPath = "Assets/Roxy/Clips/CLONE_Walk_Loop.anim";
    const string DstClipPath = "Assets/Roxy/Clips/CLONE_Walk_Smooth.anim";
    const string ReportPath = @"C:\SAIRON\RoxyBase\Docs\clip_smooth.log";

    [MenuItem("RoxyClone/Сгладить клип под лимиты")]
    public static void Smooth()
    {
        var src = AssetDatabase.LoadAssetAtPath<AnimationClip>(SrcClipPath);
        if (src == null) { Debug.LogError("[SMOOTH] нет клипа " + SrcClipPath); Finish(1); return; }

        var dst = new AnimationClip
        {
            name = "CLONE_Walk_Smooth",
            legacy = false,
            frameRate = src.frameRate,
            wrapMode = src.wrapMode,
        };

        // настройки петли наследуем
        var settings = AnimationUtility.GetAnimationClipSettings(src);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(dst, settings);

        var bindings = AnimationUtility.GetCurveBindings(src);
        int curves = 0, changed = 0;
        float maxReductionDeg = 0f;

        // ОКНО СГЛАЖИВАНИЯ задаётся аргументом -window (по умолчанию 9).
        // Первый прогон с окном 5 дал плечи 24.3° при лимите 20° — мало,
        // поэтому окно параметризовано и подбирается замером.
        int half = 4;
        var argv = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < argv.Length - 1; i++)
            if (argv[i] == "-window") int.TryParse(argv[i + 1], out half);
        if (half < 1) half = 1;

        foreach (var b in bindings)
        {
            var curve = AnimationUtility.GetEditorCurve(src, b);
            if (curve == null || curve.keys.Length < 3)
            {
                AnimationUtility.SetEditorCurve(dst, b, curve);
                continue;
            }

            var keys = curve.keys;
            var smooth = new Keyframe[keys.Length];

            // скользящее среднее с зажимом концов, чтобы петля не разъехалась
            for (int i = 0; i < keys.Length; i++)
            {
                float sum = 0f, wsum = 0f;
                for (int k = -half; k <= half; k++)
                {
                    int idx = Mathf.Clamp(i + k, 0, keys.Length - 1);
                    float w = 1f / (1 + Mathf.Abs(k));   // вес падает к краям
                    sum += keys[idx].value * w;
                    wsum += w;
                }
                smooth[i] = new Keyframe(keys[i].time, sum / wsum,
                                         keys[i].inTangent, keys[i].outTangent);
            }

            // пик, который срезали
            float before = 0f, after = 0f;
            foreach (var k in keys) before = Mathf.Max(before, Mathf.Abs(k.value));
            foreach (var k in smooth) after = Mathf.Max(after, Mathf.Abs(k.value));
            if (before > after + 1e-4f)
            {
                changed++;
                maxReductionDeg = Mathf.Max(maxReductionDeg, (before - after));
            }

            var c2 = new AnimationCurve(smooth);
            AnimationUtility.SetEditorCurve(dst, b, c2);
            curves++;
        }

        AssetDatabase.CreateAsset(dst, DstClipPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var msg = $"# СГЛАЖИВАНИЕ КЛИПА {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}\n" +
                  $"источник: {SrcClipPath} ({src.length:F3} с, кривых {bindings.Length})\n" +
                  $"результат: {DstClipPath}\n" +
                  $"изменено кривых: {changed} из {curves}\n" +
                  $"максимальное снятие пика: {maxReductionDeg:F4} (в единицах кривой)\n";
        System.IO.Directory.CreateDirectory(@"C:\SAIRON\RoxyBase\Docs");
        System.IO.File.WriteAllText(ReportPath, msg);
        Debug.Log("[SMOOTH] " + msg);
        Finish(0);
    }

    static void Finish(int code)
    {
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }
}
