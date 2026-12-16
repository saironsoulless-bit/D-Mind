using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// СРАВНЕНИЕ ИСТОЧНИКОВ: где сохранились кривые для хвоста и волос.
/// Это основание для разбора, а не догадки.
/// </summary>
public static class SourceAudit
{
    const string Glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string Conv = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string Tpose = "Assets/Roxy/Model/T-Pose.fbx";

    [MenuItem("Roxy/Аудит источников")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ГДЕ СОХРАНИЛИСЬ КРИВЫЕ ХВОСТА И ВОЛОС ===");

        Audit(sb, "GLB (оригинал, glTFast)", Glb);
        Audit(sb, "FBX сконвертированный", Conv);
        Audit(sb, "T-Pose.fbx", Tpose);

        Debug.Log(sb.ToString());
    }

    static void Audit(StringBuilder sb, string label, string path)
    {
        sb.AppendLine();
        sb.AppendLine($"--- {label} ---");
        sb.AppendLine($"  путь: {path}");

        var imp = AssetImporter.GetAtPath(path);
        if (imp is ModelImporter mi)
            sb.AppendLine($"  ModelImporter, animationType={mi.animationType}, " +
                          $"exposed={mi.extraExposedTransformPaths.Length}");
        else
            sb.AppendLine($"  импортер: {imp?.GetType().Name ?? "нет"}");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab != null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            int bones = go.GetComponentsInChildren<Transform>().Length;
            int loose = go.GetComponentsInChildren<Transform>()
                          .Count(t => IsLoose(t.name));
            var smr = go.GetComponentsInChildren<SkinnedMeshRenderer>();
            int verts = smr.Sum(s => s.sharedMesh != null ? s.sharedMesh.vertexCount : 0);
            sb.AppendLine($"  костей/трансформов: {bones}, из них хвост/волосы: {loose}");
            sb.AppendLine($"  SkinnedMeshRenderer: {smr.Length}, вершин: {verts}");
            Object.DestroyImmediate(go);
        }

        var clips = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview"))
            .ToList();

        sb.AppendLine($"  клипов: {clips.Count}");
        if (clips.Count == 0) return;

        // берём один характерный клип
        var sample = clips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("walk_loop"))
                  ?? clips.First();
        var binds = AnimationUtility.GetCurveBindings(sample);
        int tail = binds.Count(b => b.path.ToLowerInvariant().Contains("tail"));
        int hair = binds.Count(b => b.path.ToLowerInvariant().Contains("hair"));
        int jaw = binds.Count(b => b.path.ToLowerInvariant().Contains("jaw"));
        int eye = binds.Count(b => b.path.ToLowerInvariant().Contains("eye"));

        sb.AppendLine($"  образец: {Short(sample.name)} ({sample.length:F2}s)");
        sb.AppendLine($"    всего кривых: {binds.Length}");
        sb.AppendLine($"    хвост={tail}  волосы={hair}  челюсть={jaw}  глаза={eye}");
    }

    static bool IsLoose(string n)
    {
        string s = n.ToLowerInvariant();
        return s.Contains("tail") || s.Contains("hair") || s.Contains("jaw") || s.Contains("eye");
    }

    static string Short(string s)
    {
        var p = s.Split('|');
        return p[p.Length - 1];
    }
}
