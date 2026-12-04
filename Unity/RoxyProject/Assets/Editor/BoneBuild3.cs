using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// СБОРКА СКЕЛЕТА 2 (исправленная).
///
/// Отличия от первой версии:
///  1. Пары FBX↔GLB ищутся ПО ПОЛОЖЕНИЮ, а не только по префиксу имени:
///     среди костей GLB с подходящей базой берётся ближайшая к кости FBX.
///     Это убирает перепутывание таза, головы и глаз.
///  2. Доп. кости цепляются к ближайшему СУЩЕСТВУЮЩЕМУ предку, если их
///     родитель — обёртка GLTF/C_World, которой в FBX нет. Раньше такие
///     кости просто терялись.
/// </summary>
public static class BoneBuild3
{
    const string Fbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string Glb = "Assets/Roxy/Model/talking_roxy.glb";
    const string PrefabPath = "Assets/Roxy/Model/Skeleton3.prefab";

    [MenuItem("Roxy/Собрать скелет 3 (по положению)")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== СБОРКА СКЕЛЕТА 3 ===");

        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Glb);
        if (fbxPrefab == null || glbPrefab == null) { Debug.LogError("[BB3] нет префабов"); return; }

        var fbx = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
        var glb = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
        fbx.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        glb.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        try
        {
            foreach (var a in glb.GetComponentsInChildren<Animator>(true))
            { a.runtimeAnimatorController = null; a.enabled = false; }
            foreach (var a in fbx.GetComponentsInChildren<Animator>(true))
            { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }

            var tpost = AssetDatabase.LoadAllAssetsAtPath(Glb).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name.ToLowerInvariant().Contains("tpost"));
            if (tpost != null) tpost.SampleAnimation(glb, 0f);
            else Debug.LogWarning("[BB3] TPost не найден");

            // ---- выравнивание роста ----
            float hF = Height(fbx), hG = Height(glb);
            sb.AppendLine($"рост FBX={hF:F3} GLB={hG:F3}");
            if (hG > 0.01f) { glb.transform.localScale *= hF / hG; Physics.SyncTransforms(); }

            // выравнивание по низу и центру
            Vector3 dF = new Vector3(0f, -MinY(fbx), 0f);
            Vector3 dG = new Vector3(0f, -MinY(glb), 0f);
            fbx.transform.position += dF;
            glb.transform.position += dG;
            Physics.SyncTransforms();

            var fbxMap = Index(fbx);
            var glbMap = Index(glb);

            // ---- пары по положению ----
            var pairs = new Dictionary<string, Transform>();
            var used = new HashSet<Transform>();
            int byName = 0, byPos = 0;

            foreach (var kv in RoxyBoneMap.FbxToGlb.OrderBy(k => Depth(fbxMap, k.Key)))
            {
                if (!fbxMap.TryGetValue(kv.Key, out var fbxBone)) continue;
                string baseName = BaseName(kv.Value);

                var cands = glbMap
                    .Where(g => g.Key.StartsWith(baseName, System.StringComparison.OrdinalIgnoreCase))
                    .Where(g => !used.Contains(g.Value))
                    .ToList();

                if (cands.Count == 0) continue;

                // ближайшая по положению
                var best = cands
                    .OrderBy(g => (g.Value.position - fbxBone.position).sqrMagnitude)
                    .First();

                pairs[kv.Key] = best.Value;
                used.Add(best.Value);
                if (cands.Count > 1) byPos++; else byName++;
            }

            sb.AppendLine($"пар: {pairs.Count} (однозначных={byName}, выбрано по положению={byPos})");

            // ---- проверка ----
            int ok = 0, bad = 0;
            var badList = new List<(string, float)>();
            foreach (var kv in pairs)
            {
                float a = Vector3.Angle(Dir(fbxMap[kv.Key]), Dir(kv.Value));
                if (a < 25f) ok++;
                else { bad++; badList.Add((kv.Key, a)); }
            }
            sb.AppendLine($"проверка направления: OK={ok}, расходится={bad}");
            foreach (var (n, a) in badList.OrderByDescending(x => x.Item2).Take(8))
                sb.AppendLine($"    {n,-24} {a,6:F1}°");

            Debug.Log(sb.ToString());

            // ---- перенос доп. костей ----
            var map = new Dictionary<Transform, Transform>();
            foreach (var kv in pairs) map[kv.Value] = fbxMap[kv.Key];

            int ported = 0, orphan = 0;
            var pending = glbMap.Values.Where(t => !map.ContainsKey(t)).ToList();
            bool progress = true;
            int guard = 0;

            while (progress && guard++ < 60)
            {
                progress = false;
                foreach (var t in pending.ToList())
                {
                    if (map.ContainsKey(t)) continue;

                    // ищем ближайшего предка, уже перенесённого
                    Transform ancestor = t.parent;
                    Transform newParent = null;
                    var chain = new List<Transform>();
                    while (ancestor != null)
                    {
                        chain.Add(ancestor);
                        if (map.TryGetValue(ancestor, out newParent)) break;
                        ancestor = ancestor.parent;
                    }
                    if (newParent == null) continue;

                    var bone = new GameObject(t.name);
                    bone.transform.SetParent(newParent, false);
                    bone.transform.position = t.position;
                    bone.transform.rotation = t.rotation;

                    map[t] = bone.transform;
                    ported++;
                    progress = true;
                    pending.Remove(t);
                }
            }

            // остались без предка — цепляем к корню
            foreach (var t in pending.ToList())
            {
                if (map.ContainsKey(t)) continue;
                var bone = new GameObject(t.name);
                bone.transform.SetParent(fbx.transform, false);
                bone.transform.position = t.position;
                bone.transform.rotation = t.rotation;
                map[t] = bone.transform;
                orphan++;
                pending.Remove(t);
            }

            Physics.SyncTransforms();
            Debug.Log($"[BB3] доп. костей: перенесено={ported}, к корню={orphan}, " +
                      $"всего в скелете={fbx.GetComponentsInChildren<Transform>().Length}");

            AssetDatabase.DeleteAsset(PrefabPath);
            PrefabUtility.SaveAsPrefabAsset(fbx, PrefabPath);
            AssetDatabase.Refresh();
            Debug.Log($"[BB3] сохранён: {PrefabPath}");
        }
        finally
        {
            Object.DestroyImmediate(glb);
            Object.DestroyImmediate(fbx);
        }
    }

    // =====================================================================

    static string BaseName(string glbName)
    {
        int i = glbName.IndexOf("_jnt", System.StringComparison.Ordinal);
        return i >= 0 ? glbName.Substring(0, i + 4) : glbName;
    }

    static int Depth(Dictionary<string, Transform> map, string name)
    {
        if (!map.TryGetValue(name, out var t)) return 0;
        int d = 0;
        while (t.parent != null) { t = t.parent; d++; }
        return d;
    }

    static Vector3 Dir(Transform t)
    {
        foreach (Transform c in t)
        {
            Vector3 d = c.position - t.position;
            if (d.sqrMagnitude > 1e-8f) return d.normalized;
        }
        return Vector3.up;
    }

    static float Height(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 0f;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b.size.y;
    }

    static float MinY(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 0f;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b.min.y;
    }

    static Dictionary<string, Transform> Index(GameObject g)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in g.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }
}
