using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Проверка сконвертированного FBX: кости, анимации, текстуры.
/// </summary>
public static class ConvertedProbe
{
    const string Path = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";

    [MenuItem("Roxy/Проверить сконвертированный FBX")]
    public static void Probe()
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath(Path);
        var clips = assets.OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
        var mats = assets.OfType<Material>().ToList();
        var texs = assets.OfType<Texture2D>().ToList();

        Debug.Log("=== СКОНВЕРТИРОВАННЫЙ FBX ===");
        Debug.Log($"анимаций: {clips.Count}");
        Debug.Log($"материалов: {mats.Count}");
        Debug.Log($"текстур внутри: {texs.Count}");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
        if (prefab == null) { Debug.LogError("prefab не загрузился"); return; }

        var skins = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        int bones = 0;
        foreach (var s in skins) if (s.bones != null) bones = Mathf.Max(bones, s.bones.Length);
        Debug.Log($"мешей: {skins.Length}, костей в скине: {bones}");

        foreach (var s in skins)
        {
            Debug.Log($"  меш '{s.name}': verts={s.sharedMesh?.vertexCount} " +
                      $"материалов={s.sharedMaterials.Length}");
            foreach (var m in s.sharedMaterials)
            {
                if (m == null) { Debug.Log("    материал: null"); continue; }
                var t = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : m.mainTexture;
                var bt = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                Debug.Log($"    '{m.name}' shader={m.shader.name} " +
                          $"mainTex={t?.name ?? "НЕТ"} baseMap={bt?.name ?? "НЕТ"}");
            }
        }

        foreach (var t in texs.Take(12))
            Debug.Log($"  текстура: {t.name} {t.width}x{t.height}");

        Debug.Log("--- первые анимации ---");
        foreach (var c in clips.Take(8))
            Debug.Log($"  {c.name} ({c.length:F2}s)");
    }
}
