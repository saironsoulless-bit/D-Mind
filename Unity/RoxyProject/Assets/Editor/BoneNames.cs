using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
public static class BoneNames {
    public static void Run() {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Model/talking_roxy.glb");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var all = go.GetComponentsInChildren<Transform>().Select(t=>t.name).Distinct().ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"[BN] всего имён: {all.Count}");
        foreach (var k in new[]{"shoulder","upperleg","ankle","tail","hair","jaw","eye","head","hips","spine","wrist","elbow","knee"}) {
            var m = all.Where(n=>n.ToLowerInvariant().Contains(k)).ToList();
            sb.AppendLine($"[BN] {k,-10} ({m.Count}): {string.Join(", ", m.Take(8))}");
        }
        sb.AppendLine("[BN] --- все имена ---");
        foreach (var n in all.OrderBy(x=>x)) sb.AppendLine("    " + n);
        Object.DestroyImmediate(go);
        Debug.Log(sb.ToString());
    }
}
