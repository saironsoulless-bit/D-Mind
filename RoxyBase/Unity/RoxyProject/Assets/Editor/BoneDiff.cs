using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Сравнивает наборы костей T-Pose.fbx и нашей модели.
/// Показывает: совпавшие по маппингу, только в FBX, только в модели.
/// </summary>
public static class BoneDiff
{
    [MenuItem("Roxy/Сравнить кости FBX и модели")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== КОСТИ: T-Pose.fbx vs Roxy_Game_Textured.fbx ===");

        var fbxNames = Names("Assets/Roxy/Model/T-Pose.fbx");
        var mdlNames = Names("Assets/Roxy/Model/Roxy_Game_Textured.fbx");

        sb.AppendLine($"в T-Pose.fbx : {fbxNames.Count}");
        sb.AppendLine($"в модели     : {mdlNames.Count}");
        sb.AppendLine($"пар в маппинге: {RoxyBoneMap.FbxToGlb.Count}");
        sb.AppendLine();

        var fbxSet = new HashSet<string>(fbxNames);
        var mdlSet = new HashSet<string>(mdlNames);

        // пары, которые реально находятся
        int ok = 0;
        var missingFbx = new List<string>();
        var missingMdl = new List<string>();

        foreach (var kv in RoxyBoneMap.FbxToGlb)
        {
            bool a = fbxSet.Contains(kv.Key);
            bool b = mdlSet.Contains(kv.Value);
            if (a && b) { ok++; continue; }
            if (!a) missingFbx.Add(kv.Key);
            if (!b) missingMdl.Add(kv.Value);
        }

        sb.AppendLine($"--- МАППИНГ ---");
        sb.AppendLine($"совпало пар: {ok}");
        sb.AppendLine($"нет в FBX:   {missingFbx.Count}");
        foreach (var n in missingFbx.Take(15)) sb.AppendLine($"    {n}");
        sb.AppendLine($"нет в модели: {missingMdl.Count}");
        foreach (var n in missingMdl.Take(15)) sb.AppendLine($"    {n}");
        sb.AppendLine();

        // кости модели, которых НЕТ в FBX вообще
        var mappedTargets = new HashSet<string>(RoxyBoneMap.FbxToGlb.Values);
        var modelOnly = mdlNames.Where(n => !mappedTargets.Contains(n)).ToList();

        sb.AppendLine($"--- ТОЛЬКО В МОДЕЛИ ({modelOnly.Count}) ---");
        foreach (var n in modelOnly.Take(40)) sb.AppendLine($"    {n}");

        sb.AppendLine();
        sb.AppendLine($"--- ВСЕ КОСТИ T-Pose.fbx ({fbxNames.Count}) ---");
        foreach (var n in fbxNames) sb.AppendLine($"    {n}");

        Debug.Log(sb.ToString());
    }

    static List<string> Names(string path)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) return new List<string>();

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        try
        {
            return go.GetComponentsInChildren<Transform>()
                     .Select(t => t.name)
                     .Distinct()
                     .OrderBy(n => n)
                     .ToList();
        }
        finally { Object.DestroyImmediate(go); }
    }
}
