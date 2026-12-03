using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Диагностика материалов: что есть у FBX и что у GLB.
/// </summary>
public static class MaterialProbe
{
    [MenuItem("Roxy/Диагностика материалов")]
    public static void Probe()
    {
        Debug.Log("=== МАТЕРИАЛЫ FBX ===");
        Dump("Assets/Roxy/Model/T-Pose.fbx");

        Debug.Log("=== МАТЕРИАЛЫ GLB ===");
        Dump("Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb");

        Debug.Log("=== ТЕКСТУРЫ В ПРОЕКТЕ ===");
        var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Roxy" });
        Debug.Log($"найдено текстур: {guids.Length}");
        foreach (var g in guids.Take(20))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            Debug.Log($"  {p}  {t?.width}x{t?.height}");
        }
    }

    static void Dump(string path)
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath(path);
        var mats = assets.OfType<Material>().ToList();
        Debug.Log($"  {path}: материал-ассетов={mats.Count}");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.Log("  нет prefab"); return; }

        foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
        {
            var ms = r.sharedMaterials;
            string list = string.Join(", ", ms.Select(m => m == null ? "null" : m.name));
            Debug.Log($"  renderer '{r.name}' ({r.GetType().Name}) материалы: {list}");
            foreach (var m in ms)
            {
                if (m == null) continue;
                var tex = m.mainTexture;
                var baseMap = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                var mainTex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Debug.Log($"      '{m.name}' shader={m.shader.name} " +
                          $"mainTex={tex?.name} _BaseMap={baseMap?.name} _MainTex={mainTex?.name}");
            }
        }
    }
}
