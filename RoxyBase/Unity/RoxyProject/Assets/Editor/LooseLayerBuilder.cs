using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Собирает ОТДЕЛЬНЫЙ КЛИП и МАСКУ для хвоста, волос, ушей, челюсти и глаз.
///
/// Зачем: Humanoid-импорт выбрасывает все кривые, кроме 38 человеческих
/// костей. Хвост/волосы/лицо остаются без данных и стоят пластиком.
///
/// Берём их кривые из GLB (он импортирован как Generic — там все 142 кости
/// целы), из клипа PepTalk_Idle, и складываем в отдельный Generic-клип.
/// В аниматоре он играет на слое с маской, поверх Humanoid-базы.
/// </summary>
public static class LooseLayerBuilder
{
    const string GlbPath = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string ModelFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string SourceClipKey = "peptalk_idle";

    const string ClipOut = "Assets/Roxy/Animations/LOOSE_Pose.anim";
    const string MaskOut = "Assets/Roxy/LOOSE_Mask.mask";

    [MenuItem("Roxy/Собрать слой хвоста и волос")]
    public static void Run()
    {
        // ---- 1. клип-источник из GLB ----
        var src = AssetDatabase.LoadAllAssetsAtPath(GlbPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview")
                              && c.name.ToLowerInvariant().Contains(SourceClipKey));

        if (src == null)
        {
            Debug.LogError($"[Loose] нет клипа с '{SourceClipKey}' в GLB");
            return;
        }
        Debug.Log($"[Loose] источник: {Short(src.name)} ({src.length:F2}s)");

        // ---- 2. пути «свободных» костей из модели ----
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var loosePaths = new HashSet<string>();
        foreach (var t in go.GetComponentsInChildren<Transform>())
        {
            if (t == go.transform) continue;
            if (!IsLoose(t.name)) continue;
            loosePaths.Add(AnimationUtility.CalculateTransformPath(t, go.transform));
        }
        Object.DestroyImmediate(go);

        Debug.Log($"[Loose] свободных костей в модели: {loosePaths.Count}");

        // ---- 3. копируем кривые ----
        var binds = AnimationUtility.GetCurveBindings(src);
        var newClip = new AnimationClip { name = "LOOSE_Pose", frameRate = 30 };
        int copied = 0;
        var usedPaths = new HashSet<string>();

        // пути GLB и модели отличаются префиксом — сопоставляем по хвосту
        var modelByKey = new Dictionary<string, string>();
        foreach (var p in loosePaths)
        {
            string k = Canonical(p);
            if (!modelByKey.ContainsKey(k)) modelByKey[k] = p;
        }

        foreach (var b in binds)
        {
            string k = Canonical(b.path);
            if (!modelByKey.TryGetValue(k, out var modelPath)) continue;

            var curve = AnimationUtility.GetEditorCurve(src, b);
            if (curve == null || curve.keys.Length == 0) continue;

            newClip.SetCurve(modelPath, b.type, b.propertyName, curve);
            copied++;
            usedPaths.Add(modelPath);
        }

        Debug.Log($"[Loose] скопировано кривых: {copied}, путей: {usedPaths.Count}");

        if (copied == 0)
        {
            Debug.LogError("[Loose] НИ ОДНОЙ кривой не совпало — пути не те совпадают");
            // подсказка: печатаем примеры путей источника
            foreach (var p in binds.Select(b => b.path).Distinct().Take(5))
                Debug.Log($"    src path: {p}");
            foreach (var p in loosePaths.Take(5))
                Debug.Log($"    model path: {p}");
            return;
        }

        // ---- 4. сохраняем клип ----
        newClip.wrapMode = WrapMode.Loop;
        AssetDatabase.DeleteAsset(ClipOut);
        AssetDatabase.CreateAsset(newClip, ClipOut);

        // ---- 5. маска ----
        var mask = new AvatarMask { name = "LOOSE_Mask" };
        var all = new List<string>(loosePaths);
        mask.transformCount = all.Count;
        for (int i = 0; i < all.Count; i++)
        {
            mask.SetTransformPath(i, all[i]);
            mask.SetTransformActive(i, true);
        }
        AssetDatabase.DeleteAsset(MaskOut);
        AssetDatabase.CreateAsset(mask, MaskOut);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[Loose] готово: клип {ClipOut}, маска {MaskOut}");
    }

    static string Canonical(string path)
{
    // отбрасываем префикс до «GLTF_created_0/», чтобы пути GLB и FBX совпали
    int i = path.IndexOf("GLTF_created_0/", System.StringComparison.Ordinal);
    if (i >= 0) return path.Substring(i);
    int j = path.LastIndexOf('/');
    return j >= 0 ? path.Substring(j + 1) : path;
}

    static bool IsLoose(string n)
    {
        string s = n.ToLowerInvariant();
        return s.Contains("tail") || s.Contains("hair") || s.Contains("ear")
            || s.Contains("jaw") || s.Contains("eye") || s.Contains("snout")
            || s.Contains("headmiddle");
    }

    static string Short(string s)
    {
        var p = s.Split('|');
        return p[p.Length - 1];
    }
}
