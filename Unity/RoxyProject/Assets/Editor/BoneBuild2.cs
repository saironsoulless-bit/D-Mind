using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СОБИРАЕТ СКЕЛЕТ FBX С ДОП. КОСТЯМИ ИЗ НОВОГО GLB.
///
/// База — T-Pose.fbx (человеческие имена, Humanoid-совместимые оси, T-поза).
/// Из talking_roxy.glb добавляются кости, которых в FBX нет:
/// хвост, волосы, уши, челюсть, глаза, jiggle-цепочки.
///
/// Маппинг строится так: берём старую таблицу RoxyBoneMap.FbxToGlb,
/// у старых GLB-имён отрезаем индексный хвост (_jnt_035_54 → _jnt)
/// и находим кость в новом GLB по этому префиксу.
/// </summary>
public static class BoneBuild2
{
    const string Fbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string Glb = "Assets/Roxy/Model/talking_roxy.glb";
    const string SaveDir = "Assets/Roxy/Model";
    const string PrefabPath = "Assets/Roxy/Model/Skeleton2.prefab";

    [MenuItem("Roxy/Собрать скелет 2")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== СБОРКА СКЕЛЕТА 2 ===");

        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Glb);
        if (fbxPrefab == null || glbPrefab == null) { Debug.LogError("[BB2] нет префабов"); return; }

        var fbx = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
        var glb = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
        fbx.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        glb.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        try
        {
            foreach (var a in glb.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.enabled = false; }
            var tpost = AssetDatabase.LoadAllAssetsAtPath(Glb).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name.ToLowerInvariant().Contains("tpost"));
            if (tpost != null) tpost.SampleAnimation(glb, 0f);

            // масштаб: приводим GLB к росту FBX
            float hF = Height(fbx), hG = Height(glb);
            sb.AppendLine($"рост FBX={hF:F3}  GLB={hG:F3}");
            if (hG > 0.01f)
            {
                float k = hF / hG;
                glb.transform.localScale *= k;
                Physics.SyncTransforms();
                sb.AppendLine($"масштаб GLB x{k:F4}");
            }

            var fbxMap = Index(fbx);
            var glbMap = Index(glb);

            // ---- пары через старую таблицу ----
            var pairs = new Dictionary<string, Transform>();   // fbxName -> glb transform
            foreach (var kv in RoxyBoneMap.FbxToGlb)
            {
                if (!fbxMap.ContainsKey(kv.Key)) continue;
                string oldGlb = kv.Value;
                string baseName = BaseName(oldGlb);

                var hit = glbMap.FirstOrDefault(g =>
                    g.Key.StartsWith(baseName, System.StringComparison.OrdinalIgnoreCase));

                if (string.IsNullOrEmpty(hit.Key))
                {
                    sb.AppendLine($"  нет пары: {kv.Key} -> {oldGlb} (база {baseName})");
                    continue;
                }
                pairs[kv.Key] = hit.Value;
            }

            sb.AppendLine($"пар собрано: {pairs.Count}");

            // ---- проверка пар по направлениям ----
            int ok = 0, bad = 0;
            foreach (var kv in pairs)
            {
                Vector3 dF = Dir(fbxMap[kv.Key]);
                Vector3 dG = Dir(kv.Value);
                float a = Vector3.Angle(dF, dG);
                if (a < 25f) ok++;
                else
                {
                    bad++;
                    if (bad <= 8)
                        sb.AppendLine($"  расхождение {kv.Key,-22} {a,6:F1}°");
                }
            }
            sb.AppendLine($"пары: совпало={ok}, расходится={bad}");

            // ---- доп. кости ----
            var matchedGlb = new HashSet<Transform>(pairs.Values);
            var extra = glbMap.Values.Where(t => !matchedGlb.Contains(t)).ToList();
            sb.AppendLine($"доп. костей в GLB: {extra.Count}");

            var byCat = extra.GroupBy(t => Category(t.name))
                             .ToDictionary(g => g.Key, g => g.Count());
            foreach (var kv in byCat.OrderByDescending(x => x.Value))
                sb.AppendLine($"    {kv.Key,-14} {kv.Value}");

            Debug.Log(sb.ToString());

            // ---- переносим доп. кости в FBX ----
            var ported = PortExtras(fbx, glb, pairs, fbxMap, glbMap, matchedGlb);
            Debug.Log($"[BB2] перенесено доп. костей: {ported}, " +
                      $"всего в FBX: {fbx.GetComponentsInChildren<Transform>().Length}");

            // ---- сохраняем префаб скелета ----
            SavePrefab(fbx);
            Debug.Log($"[BB2] сохранён: {PrefabPath}");
        }
        finally
        {
            Object.DestroyImmediate(glb);
        }
    }

    // =====================================================================

    static int PortExtras(GameObject fbx, GameObject glb, Dictionary<string, Transform> pairs,
                          Dictionary<string, Transform> fbxMap,
                          Dictionary<string, Transform> glbMap, HashSet<Transform> matched)
    {
        // соответствие GLB-трансформ -> FBX-трансформ
        var map = new Dictionary<Transform, Transform>();
        foreach (var kv in pairs) map[kv.Value] = fbxMap[kv.Key];

        int count = 0;
        bool progress = true;
        int guard = 0;

        // идём слоями: пока не останется необработанных
        while (progress && guard++ < 40)
        {
            progress = false;
            foreach (var t in glbMap.Values.Where(x => !matched.Contains(x)).ToList())
            {
                if (map.ContainsKey(t)) continue;
                if (!matched.Contains(t)) { }

                // родитель GLB должен быть уже сопоставлен
                Transform p = t.parent;
                if (p == null) continue;
                if (!map.TryGetValue(p, out var newParent)) continue;

                // создаём кость
                var bone = new GameObject(t.name);
                bone.transform.SetParent(newParent, false);
                bone.transform.position = t.position;
                bone.transform.rotation = t.rotation;

                float ls = newParent.lossyScale.x > 1e-6f ? fbx.transform.lossyScale.x : 1f;
                map[t] = bone.transform;
                matched.Add(t);
                count++;
                progress = true;
            }
        }

        Physics.SyncTransforms();
        return count;
    }

    static void SavePrefab(GameObject go)
    {
        System.IO.Directory.CreateDirectory(SaveDir);
        AssetDatabase.DeleteAsset(PrefabPath);
        PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
    }

    static string BaseName(string glbName)
    {
        // _jnt_035_54 -> _jnt
        int i = glbName.IndexOf("_jnt", System.StringComparison.Ordinal);
        return i >= 0 ? glbName.Substring(0, i + 4) : glbName;
    }

    static string Category(string n)
    {
        string s = n.ToLowerInvariant();
        if (s.Contains("tail")) return "хвост";
        if (s.Contains("hair")) return "волосы";
        if (s.Contains("ear")) return "уши";
        if (s.Contains("jaw")) return "челюсть";
        if (s.Contains("eye")) return "глаза";
        if (s.Contains("jiggle")) return "jiggle";
        if (s.Contains("ik") || s.Contains("pv")) return "IK";
        if (s.Contains("prop")) return "предметы";
        if (s.EndsWith("_end")) return "end-маркеры";
        return "прочее";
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

    static Dictionary<string, Transform> Index(GameObject g)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in g.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }
}
