using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Переносит на FBX-скелет все кости, которые есть только в GLB
/// (jiggle-цепочки, кончики ушей, наплечники, кончик хвоста, концевые
/// сегменты пальцев и т.д.).
///
/// Новые кости крепятся к соответствующим костям FBX и ставятся в
/// пропорциональное место, чтобы анатомия сохранилась целиком.
/// Весов на меше FBX у них нет — это структурные кости для будущего
/// риггинга и для корректной работы jiggle-логики.
/// </summary>
public class BonePorter : MonoBehaviour
{
    [Header("Мастер-скелет (FBX)")]
    public GameObject masterRig;

    [Header("Источник анатомии (GLB)")]
    public GameObject sourceRig;

    [Header("Результат")]
    public int portedCount;
    public int skippedCount;
    public readonly List<string> portedNames = new List<string>();
    public readonly List<string> missingParents = new List<string>();

    public void Port()
    {
        portedCount = 0;
        portedNames.Clear();
        missingParents.Clear();

        if (masterRig == null || sourceRig == null)
        {
            Debug.LogError("[Porter] нужны masterRig и sourceRig");
            return;
        }

        var srcIndex = BuildIndex(sourceRig);
        var mstIndex = BuildIndex(masterRig);

        // масштаб пропорций: куда ставить новые кости
        float scale = HeightOf(masterRig) / Mathf.Max(0.0001f, HeightOf(sourceRig));

        // портируем в порядке «родитель раньше ребёнка»
        var ordered = OrderByHierarchy();

        foreach (var kv in ordered)
        {
            string glbName = kv.Key;
            string fbxParentName = kv.Value;

            if (mstIndex.ContainsKey(glbName))
            {
                skippedCount++;   // уже есть в FBX
                continue;
            }

            if (!srcIndex.TryGetValue(glbName, out var srcBone))
            {
                missingParents.Add(glbName + " (нет в GLB)");
                continue;
            }

            Transform parent = ResolveParent(fbxParentName, mstIndex, srcIndex, scale);
            if (parent == null)
            {
                missingParents.Add(glbName + " (родитель " + fbxParentName + ")");
                continue;
            }

            var go = new GameObject(glbName);
            go.transform.SetParent(parent, false);

            // позиция: пропорционально от родителя GLB
            if (srcBone.parent != null && srcIndex.ContainsValue(srcBone.parent))
            {
                Vector3 deltaSrc = srcBone.position - srcBone.parent.position;
                go.transform.position = parent.position + deltaSrc * scale;
            }
            else
            {
                go.transform.position = parent.position;
            }
            go.transform.rotation = srcBone.rotation;

            mstIndex[glbName] = go.transform;
            portedNames.Add(glbName);
            portedCount++;
        }

        Debug.Log($"[Porter] перенесено костей: {portedCount}, " +
                  $"уже было: {skippedCount}, проблем: {missingParents.Count}");
        if (missingParents.Count > 0)
            Debug.LogWarning("[Porter] проблемы: " + string.Join(", ", missingParents));
    }

    Transform ResolveParent(string name, Dictionary<string, Transform> mst,
                            Dictionary<string, Transform> src, float scale)
    {
        // родитель может быть уже в FBX
        if (mst.TryGetValue(name, out var t)) return t;

        // родитель мог быть только что портирован — ищем по цепочке GLB вверх
        string cur = name;
        var guard = 0;
        while (guard++ < 32)
        {
            if (mst.TryGetValue(cur, out var found)) return found;

            if (!src.TryGetValue(cur, out var srcT)) return null;
            if (srcT.parent == null) return masterRig.transform;
            cur = srcT.parent.name;
        }
        return null;
    }

    Dictionary<string, Transform> BuildIndex(GameObject root)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }

    /// <summary>Порядок: родитель раньше ребёнка (по цепочке в GlbExtraBones).</summary>
    List<KeyValuePair<string, string>> OrderByHierarchy()
    {
        var src = RoxyBoneMap.GlbExtraBones;
        var result = new List<KeyValuePair<string, string>>();
        var visited = new HashSet<string>();

        void Visit(string name)
        {
            if (visited.Contains(name)) return;
            visited.Add(name);

            if (src.TryGetValue(name, out var parent) && src.ContainsKey(parent))
                Visit(parent);

            result.Add(new KeyValuePair<string, string>(name, parent));
        }

        foreach (var k in src.Keys.ToList()) Visit(k);
        return result;
    }

    static float HeightOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 1f;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b.size.y;
    }
}
