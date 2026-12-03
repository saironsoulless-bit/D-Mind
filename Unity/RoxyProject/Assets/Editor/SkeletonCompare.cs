using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Сравнивает скелеты FBX: T-Pose (эталон) против новых файлов.
/// Если имена/иерархия различаются, SampleAnimation на чужом скелете
/// портит позу — это и есть причина поломки.
/// </summary>
public static class SkeletonCompare
{
    [MenuItem("Roxy/Сравнить скелеты FBX")]
    public static void Run()
    {
        var sb = new StringBuilder();

        string[] files =
        {
            "Assets/Roxy/Model/T-Pose.fbx",
            "Assets/Roxy/Animations/FBX/jump.fbx",
            "Assets/Roxy/Animations/FBX/left strafe.fbx",
            "Assets/Roxy/Animations/FBX/T-Pose@Dwarf Idle.fbx",
        };

        var baseBones = new System.Collections.Generic.HashSet<string>();

        foreach (var f in files)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(f);
            if (prefab == null) { sb.AppendLine($"{f}: НЕТ"); continue; }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                var bones = go.GetComponentsInChildren<Transform>()
                              .Select(t => t.name).Distinct().ToList();

                var clips = AssetDatabase.LoadAllAssetsAtPath(f)
                    .OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview")).ToList();

                sb.AppendLine($"--- {f}");
                sb.AppendLine($"    костей={bones.Count}  клипов={clips.Count}");
                foreach (var c in clips)
                    sb.AppendLine($"      клип '{c.name}' len={c.length:F2}");

                // первый костевой путь в клипе — показывает имена из анимации
                if (clips.Count > 0)
                {
                    var binds = AnimationUtility.GetCurveBindings(clips[0]);
                    var paths = binds.Select(b => b.path).Distinct().Take(4).ToList();
                    foreach (var p in paths) sb.AppendLine($"      путь: {p}");
                }

                if (baseBones.Count == 0) baseBones = new System.Collections.Generic.HashSet<string>(bones);
                else
                {
                    int common = bones.Count(b => baseBones.Contains(b));
                    sb.AppendLine($"    общих с T-Pose: {common}/{bones.Count}");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        Debug.Log(sb.ToString());
    }
}
