using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
public static class CutTest {
    const string P = "Assets/Roxy/Model/talking_roxy.fbx";
    public static void Run() {
        AssetDatabase.ImportAsset(P, ImportAssetOptions.ForceUpdate);
        var mi = AssetImporter.GetAtPath(P) as ModelImporter;
        var sb = new StringBuilder();
        sb.AppendLine("=== ТЕСТ КОНВЕРТАЦИИ: сколько кривых дошло ===");
        if (mi == null) { sb.AppendLine("не ModelImporter"); Debug.Log(sb.ToString()); return; }
        sb.AppendLine($"animationType = {mi.animationType}");

        var clips = AssetDatabase.LoadAllAssetsAtPath(P).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview")).ToList();
        sb.AppendLine($"клипов: {clips.Count}");

        foreach (var c in clips.OrderBy(x=>x.name)) {
            var b = AnimationUtility.GetCurveBindings(c);
            int tail = b.Count(x=>x.path.ToLowerInvariant().Contains("tail"));
            int hair = b.Count(x=>x.path.ToLowerInvariant().Contains("hair"));
            int jaw  = b.Count(x=>x.path.ToLowerInvariant().Contains("jaw"));
            int eye  = b.Count(x=>x.path.ToLowerInvariant().Contains("eye"));
            sb.AppendLine($"  {c.name,-14} {c.length,6:F2}s curves={b.Length,4}  " +
                          $"tail={tail} hair={hair} jaw={jaw} eye={eye}");
        }
        Debug.Log(sb.ToString());
    }
}
