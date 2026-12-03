using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Сравнивает ОРИГИНАЛЬНУЮ людскую анимацию с тем, что запечено сейчас.
/// Показывает мировые позиции ключевых костей в обоих случаях —
/// по ним сразу видно, где тело «лежит» вместо того, чтобы стоять.
/// </summary>
public static class AnimCompare
{
    const string SrcFbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string TgtFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string BakedDir = "Assets/Roxy/Animations/Baked";
    const string SrcClipPath = "Assets/Roxy/Animations/FBX/T-Pose@Dwarf Idle.fbx";

    [MenuItem("Roxy/Сравнить оригинал и запечённое")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== СРАВНЕНИЕ ОРИГИНАЛ / ЗАПЕЧЕНО ===");

        var srcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SrcFbx);
        var tgtPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TgtFbx);

        // оригинальный клип
        var srcClip = AssetDatabase.LoadAllAssetsAtPath(SrcClipPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview"));

        // запечённый клип
        var bakedClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            BakedDir + "/H_Dwarf_Idle.anim");

        sb.AppendLine($"оригинал: {(srcClip != null ? srcClip.name + $" {srcClip.length:F2}s" : "НЕТ")}");
        sb.AppendLine($"запечено: {(bakedClip != null ? bakedClip.name + $" {bakedClip.length:F2}s" : "НЕТ")}");

        // --- ОРИГИНАЛ ---
        var src = (GameObject)PrefabUtility.InstantiatePrefab(srcPrefab);
        try
        {
            src.transform.position = Vector3.zero;
            src.transform.rotation = Quaternion.identity;

            if (srcClip != null)
            {
                srcClip.SampleAnimation(src, 0f);
                sb.AppendLine();
                sb.AppendLine("--- ОРИГИНАЛ (T-Pose.fbx, кадр 0) ---");
                DumpKeyBones(src, sb);
            }
        }
        finally { Object.DestroyImmediate(src); }

        // --- ЗАПЕЧЕНО ---
        var tgt = (GameObject)PrefabUtility.InstantiatePrefab(tgtPrefab);
        try
        {
            tgt.transform.position = Vector3.zero;
            tgt.transform.rotation = Quaternion.identity;

            if (bakedClip != null)
            {
                bakedClip.SampleAnimation(tgt, 0f);
                sb.AppendLine();
                sb.AppendLine("--- ЗАПЕЧЕНО (Roxy_Game_Textured, кадр 0) ---");
                DumpKeyBones(tgt, sb);

                // и на середине
                bakedClip.SampleAnimation(tgt, bakedClip.length * 0.5f);
                sb.AppendLine();
                sb.AppendLine("--- ЗАПЕЧЕНО (середина) ---");
                DumpKeyBones(tgt, sb);
            }
        }
        finally { Object.DestroyImmediate(tgt); }

        Debug.Log(sb.ToString());
    }

    static void DumpKeyBones(GameObject go, StringBuilder sb)
    {
        string[] keys = { "Root", "Spine", "Neck", "Head", "Ankle", "Toe", "Foot",
                          "Shoulder", "Elbow", "Wrist" };

        foreach (var k in keys)
        {
            var matches = go.GetComponentsInChildren<Transform>()
                            .Where(t => t.name.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0)
                            .Where(t => !t.name.ToLowerInvariant().Contains("ik"))
                            .Where(t => !t.name.ToLowerInvariant().Contains("jiggle"))
                            .ToList();
            if (matches.Count == 0) continue;

            foreach (var m in matches.Take(2))
            {
                Vector3 w = m.position;
                sb.AppendLine($"  {m.name,-36} world=({w.x:F2}, {w.y:F2}, {w.z:F2})");
            }
        }
    }
}
