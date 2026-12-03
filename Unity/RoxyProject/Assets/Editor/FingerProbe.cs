using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Проверка: анимируют ли людские FBX-клипы пальцы.
/// </summary>
public static class FingerProbe
{
    [MenuItem("Roxy/Проверить пальцы в FBX")]
    public static void Probe()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ПАЛЬЦЫ В ЛЮДСКИХ КЛИПАХ ===");

        var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/Roxy/Animations/FBX" });
        foreach (var g in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(g);
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(o is AnimationClip c) || c.name.StartsWith("__preview")) continue;

                var bindings = AnimationUtility.GetCurveBindings(c);
                int fingerCurves = bindings.Count(b =>
                    b.path.ToLowerInvariant().Contains("index") ||
                    b.path.ToLowerInvariant().Contains("pinky") ||
                    b.path.ToLowerInvariant().Contains("thumb") ||
                    b.path.ToLowerInvariant().Contains("middle") ||
                    b.path.ToLowerInvariant().Contains("ring"));

                sb.AppendLine($"{c.name,-34} кривых={bindings.Length,5}  пальцевых={fingerCurves,4}  len={c.length:F2}");
            }
        }

        Debug.Log(sb.ToString());
    }
}
