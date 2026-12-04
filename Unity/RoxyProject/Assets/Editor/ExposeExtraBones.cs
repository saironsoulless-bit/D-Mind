using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Включает «Extra Transforms to Expose» для модели: Humanoid-клипы
/// начинают сохранять кривые для костей, которых нет в Human-скелете —
/// хвост, волосы, уши, челюсть, глаза, веки, jiggle-цепочки.
///
/// Без этого Humanoid-ретаргет анимирует только 38 человеческих костей,
/// а всё остальное падает в bind-позу и выглядит сломанным.
/// </summary>
public static class ExposeExtraBones
{
    const string ModelFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";

    [MenuItem("Roxy/Открыть доп. кости для Humanoid")]
    public static void Run()
    {
        var imp = AssetImporter.GetAtPath(ModelFbx) as ModelImporter;
        if (imp == null) { Debug.LogError("[Expose] не ModelImporter"); return; }

        // все кости модели
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var allBones = go.GetComponentsInChildren<Transform>()
                         .Where(t => t != go.transform)
                         .Select(t => t.name)
                         .Distinct()
                         .ToList();
        Object.DestroyImmediate(go);

        // какие уже в Human-маппинге
        var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelFbx).OfType<Avatar>().FirstOrDefault();
        var humanBones = new HashSet<string>();
        if (avatar != null && avatar.isHuman)
            foreach (var h in avatar.humanDescription.human)
                if (!string.IsNullOrEmpty(h.boneName)) humanBones.Add(h.boneName);

        // всё остальное — в expose
        var extra = allBones.Where(b => !humanBones.Contains(b)).ToList();

        // строим пути (полная иерархия)
        var prefab2 = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        var go2 = (GameObject)PrefabUtility.InstantiatePrefab(prefab2);
        var paths = new List<string>();
        foreach (var t in go2.GetComponentsInChildren<Transform>())
        {
            if (t == go2.transform) continue;
            if (humanBones.Contains(t.name)) continue;
            paths.Add(AnimationUtility.CalculateTransformPath(t, go2.transform));
        }
        Object.DestroyImmediate(go2);

        paths = paths.Distinct().ToList();

        Debug.Log($"[Expose] костей всего={allBones.Count}, " +
                  $"human={humanBones.Count}, extra={extra.Count}, путей={paths.Count}");

        imp.extraExposedTransformPaths = paths.ToArray();
        imp.SaveAndReimport();

        Debug.Log("[Expose] применено, переимпорт выполнен");
    }
}
