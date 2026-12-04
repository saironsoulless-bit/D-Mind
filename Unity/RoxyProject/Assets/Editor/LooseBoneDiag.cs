using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Диагностика хвоста/волос/лица: есть ли у них кривые в Humanoid-клипах
/// и меняются ли значения во времени (анимированы) или стоят (пластика).
/// </summary>
public static class LooseBoneDiag
{
    const string ModelFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";

    [MenuItem("Roxy/Диагностика хвоста и волос")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ХВОСТ / ВОЛОСЫ / ЛИЦО В КЛИПАХ ===");

        var clips = AssetDatabase.LoadAllAssetsAtPath(ModelFbx)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview"))
            .ToList();

        sb.AppendLine($"клипов: {clips.Count}");

        var idle = clips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("roxy_idle_loop"));
        var walk = clips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("roxy_walk_loop"));

        foreach (var clip in new[] { idle, walk })
        {
            if (clip == null) continue;
            sb.AppendLine();
            sb.AppendLine($"--- {Short(clip.name)} ({clip.length:F2}s) ---");

            var binds = AnimationUtility.GetCurveBindings(clip);
            sb.AppendLine($"  всего кривых: {binds.Length}");

            var groups = new (string label, System.Func<string, bool> f)[]
            {
                ("хвост", p => p.ToLowerInvariant().Contains("tail")),
                ("волосы", p => p.ToLowerInvariant().Contains("hair")),
                ("уши", p => p.ToLowerInvariant().Contains("ear")),
                ("челюсть", p => p.ToLowerInvariant().Contains("jaw")),
                ("глаза", p => p.ToLowerInvariant().Contains("eye")),
                ("тело(hips)", p => p.ToLowerInvariant().Contains("root_jnt")),
            };

            foreach (var (label, f) in groups)
            {
                var paths = binds.Where(b => f(b.path)).Select(b => b.path).Distinct().ToList();
                if (paths.Count == 0) { sb.AppendLine($"  {label,-12}: кривых НЕТ"); continue; }

                // берём первый путь и смотрим, меняется ли значение
                string p0 = paths[0];
                var cb = binds.Where(b => b.path == p0 && b.propertyName == "localRotation.w")
                              .Select(b => AnimationUtility.GetEditorCurve(clip, b))
                              .FirstOrDefault();

                float delta = 0f;
                if (cb != null && cb.keys.Length >= 2)
                    delta = Mathf.Abs(cb.keys[0].value - cb.keys[cb.keys.Length - 1].value);

                sb.AppendLine($"  {label,-12}: путей={paths.Count,-3} " +
                              $"dW={delta:F4} {(delta > 0.0005f ? "АНИМИРУЕТСЯ" : "СТОИТ")}");
            }
        }

        Debug.Log(sb.ToString());
    }

    static string Short(string s)
    {
        var p = s.Split('|');
        return p[p.Length - 1].Replace("_RIG_Glamrock_Roxy_GLTF_created", "");
    }
}
