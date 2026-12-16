using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// РЕШАЮЩИЙ ТЕСТ ДЛЯ ОДНОГО СКЕЛЕТА.
///
/// Переводим talking_roxy.fbx в Humanoid и одновременно открываем
/// «Extra Transforms to Expose» для всех костей вне мышечного набора.
/// Затем замеряем: остались ли кривые хвоста, волос, челюсти, глаз.
///
/// Если остались — Mixamo и игровые клипы играют на одном аватаре.
/// </summary>
public static class HumanoidOneSkeleton
{
    const string P = "Assets/Roxy/Model/talking_roxy.fbx";

    [MenuItem("Roxy/Тест: один скелет Humanoid+доп")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ОДИН СКЕЛЕТ: HUMANOID + ДОП. КОСТИ ===");

        var mi = AssetImporter.GetAtPath(P) as ModelImporter;
        if (mi == null) { sb.AppendLine("не ModelImporter"); Debug.Log(sb.ToString()); return; }

        // 1) Humanoid
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.SaveAndReimport();

        var avatar = AssetDatabase.LoadAllAssetsAtPath(P).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isHuman)
        {
            sb.AppendLine("АВАТАР НЕ СОЗДАН / НЕ HUMAN");
            Debug.Log(sb.ToString());
            return;
        }
        sb.AppendLine($"аватар: valid={avatar.isValid} human={avatar.isHuman}");

        var humanBones = new HashSet<string>();
        foreach (var h in avatar.humanDescription.human)
            if (!string.IsNullOrEmpty(h.boneName)) humanBones.Add(h.boneName);
        sb.AppendLine($"мышечных костей: {humanBones.Count}");

        // 2) пути всех остальных костей
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(P);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var paths = new List<string>();
        int total = 0;
        foreach (var t in go.GetComponentsInChildren<Transform>())
        {
            if (t == go.transform) continue;
            total++;
            if (humanBones.Contains(t.name)) continue;
            paths.Add(AnimationUtility.CalculateTransformPath(t, go.transform));
        }
        Object.DestroyImmediate(go);

        paths = paths.Distinct().ToList();
        sb.AppendLine($"всего трансформов: {total}, путей для Expose: {paths.Count}");

        // 3) expose + reimport
        mi.extraExposedTransformPaths = paths.ToArray();
        mi.SaveAndReimport();

        // 4) замер
        var clips = AssetDatabase.LoadAllAssetsAtPath(P).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview")).ToList();
        sb.AppendLine($"клипов после переимпорта: {clips.Count}");

        var sample = clips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("walk"))
                  ?? clips.FirstOrDefault();
        if (sample == null) { sb.AppendLine("клипов нет"); Debug.Log(sb.ToString()); return; }

        var b = AnimationUtility.GetCurveBindings(sample);
        int tail = b.Count(x => x.path.ToLowerInvariant().Contains("tail"));
        int hair = b.Count(x => x.path.ToLowerInvariant().Contains("hair"));
        int jaw = b.Count(x => x.path.ToLowerInvariant().Contains("jaw"));
        int eye = b.Count(x => x.path.ToLowerInvariant().Contains("eye"));

        sb.AppendLine();
        sb.AppendLine($"--- образец: {sample.name} ({sample.length:F2}s) ---");
        sb.AppendLine($"  всего кривых: {b.Length}");
        sb.AppendLine($"  хвост={tail}  волосы={hair}  челюсть={jaw}  глаза={eye}");
        sb.AppendLine();
        sb.AppendLine(b.Length > 200
            ? "ИТОГ: доп. кости ВЫЖИЛИ — один скелет возможен"
            : "ИТОГ: доп. кости ПОТЕРЯНЫ — Humanoid снова всё вырезал");

        Debug.Log(sb.ToString());
    }
}
