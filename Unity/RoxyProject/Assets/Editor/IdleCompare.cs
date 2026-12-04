using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// СРАВНЕНИЕ IDLE: старый GLB против нового GLB.
/// Имена костей различаются индексами (_jnt_079_122 vs _jnt_079_127),
/// поэтому сопоставляем по базовому имени (всё до «_jnt» включительно).
/// </summary>
public static class IdleCompare
{
    const string OldGlb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string NewGlb = "Assets/Roxy/Model/talking_roxy.glb";

    [MenuItem("Roxy/Сравнить IDLE старый и новый")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== IDLE: СТАРЫЙ GLB vs НОВЫЙ GLB ===");

        var oldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OldGlb);
        var newPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NewGlb);
        if (oldPrefab == null || newPrefab == null) { sb.AppendLine("нет префабов"); Debug.Log(sb.ToString()); return; }

        var oldGo = (GameObject)PrefabUtility.InstantiatePrefab(oldPrefab);
        var newGo = (GameObject)PrefabUtility.InstantiatePrefab(newPrefab);

        try
        {
            oldGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            newGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var a in oldGo.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.enabled = false; }
            foreach (var a in newGo.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.enabled = false; }

            var oldClips = AssetDatabase.LoadAllAssetsAtPath(OldGlb).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview")).ToList();
            var newClips = AssetDatabase.LoadAllAssetsAtPath(NewGlb).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview")).ToList();

            sb.AppendLine($"клипов: старый={oldClips.Count}, новый={newClips.Count}");

            // IDLE с обеих сторон
            // именно Roxy_Idle_LOOP, а не Raceway/Peptalk/Sleep-варианты
            var oldIdle = oldClips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("roxy_idle_loop"))
                       ?? oldClips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("idle_loop"))
                       ?? oldClips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("idle"));
            var newIdle = newClips.FirstOrDefault(c => c.name.ToLowerInvariant().Replace(" ", "") == "idle")
                       ?? newClips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("idle"));

            sb.AppendLine($"старый Idle: {(oldIdle != null ? oldIdle.name : "НЕТ")}");
            sb.AppendLine($"новый  Idle: {(newIdle != null ? newIdle.name : "НЕТ")}");
            if (oldIdle == null || newIdle == null) { Debug.Log(sb.ToString()); return; }

            oldIdle.SampleAnimation(oldGo, 0f);
            newIdle.SampleAnimation(newGo, 0f);
            Physics.SyncTransforms();

            // индексы по базовому имени
            var oldMap = BaseIndex(oldGo);
            var newMap = BaseIndex(newGo);

            sb.AppendLine($"костей: старый={oldMap.Count}, новый={newMap.Count}");
            var common = oldMap.Keys.Intersect(newMap.Keys).ToList();
            sb.AppendLine($"общих базовых имён: {common.Count}");

            // выравнивание по росту
            float hO = Height(oldGo), hN = Height(newGo);
            sb.AppendLine($"рост: старый={hO:F3}, новый={hN:F3}");

            int ok = 0, warn = 0, bad = 0;
            var worst = new List<(string name, float ang)>();

            foreach (var k in common)
            {
                float ang = Vector3.Angle(Dir(oldMap[k]), Dir(newMap[k]));
                if (ang < 15f) ok++;
                else if (ang < 45f) { warn++; worst.Add((k, ang)); }
                else { bad++; worst.Add((k, ang)); }
            }

            sb.AppendLine();
            sb.AppendLine($"направления: OK={ok}, терпимо={warn}, расходится={bad} из {common.Count}");

            sb.AppendLine();
            sb.AppendLine("--- ХУЖЕ ВСЕГО ---");
            foreach (var (n, a) in worst.OrderByDescending(x => x.ang).Take(12))
                sb.AppendLine($"  {n,-30} {a,6:F1}°");

            // где хвост и волосы
            sb.AppendLine();
            sb.AppendLine("--- ХВОСТ / ВОЛОСЫ / ЛИЦО ---");
            foreach (var k in common.Where(k => k.ToLowerInvariant().Contains("tail")
                                             || k.ToLowerInvariant().Contains("hair")
                                             || k.ToLowerInvariant().Contains("jaw")
                                             || k.ToLowerInvariant().Contains("eye")).OrderBy(x => x))
            {
                float ang = Vector3.Angle(Dir(oldMap[k]), Dir(newMap[k]));
                sb.AppendLine($"  {k,-30} {ang,6:F1}°");
            }

            Debug.Log(sb.ToString());
        }
        finally
        {
            Object.DestroyImmediate(oldGo);
            Object.DestroyImmediate(newGo);
        }
    }

    static Dictionary<string, Transform> BaseIndex(GameObject go)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in go.GetComponentsInChildren<Transform>())
        {
            if (t == go.transform) continue;
            string b = Base(t.name);
            if (!d.ContainsKey(b)) d[b] = t;
        }
        return d;
    }

    static string Base(string n)
    {
        int i = n.IndexOf("_jnt", System.StringComparison.Ordinal);
        return i >= 0 ? n.Substring(0, i + 4) : n;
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
}
