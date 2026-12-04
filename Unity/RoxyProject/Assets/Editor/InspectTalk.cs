using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
public static class InspectTalk {
    public static void Run() {
        string p = "Assets/Roxy/Model/talking_roxy.glb";
        AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
        var sb = new StringBuilder();
        sb.AppendLine("=== talking_roxy.glb ===");
        if (prefab == null) { sb.AppendLine("НЕ ИМПОРТИРОВАН"); Debug.Log(sb.ToString()); return; }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var all = go.GetComponentsInChildren<Transform>();
        sb.AppendLine($"трансформов: {all.Length}");
        var smr = go.GetComponentsInChildren<SkinnedMeshRenderer>();
        sb.AppendLine($"SMR: {smr.Length}, вершин: {smr.Sum(s=>s.sharedMesh!=null?s.sharedMesh.vertexCount:0)}");
        sb.AppendLine($"материалов: {smr.SelectMany(s=>s.sharedMaterials).Where(m=>m!=null).Count()}");

        var av = go.GetComponentsInChildren<Animator>();
        foreach (var a in av) sb.AppendLine($"Animator: avatar={(a.avatar!=null?a.avatar.name:"нет")} ctrl={(a.runtimeAnimatorController!=null?a.runtimeAnimatorController.name:"нет")}");

        string[] keys = {"Hips","Spine","Head","Left Arm","Left Hand","Left Foot","Tail 1","Back Hair 1","Jaw"};
        sb.AppendLine("--- поиск костей ---");
        foreach (var k in keys)
            sb.AppendLine($"  {k,-14}: {(all.Any(t=>t.name.Equals(k,System.StringComparison.OrdinalIgnoreCase))?"ЕСТЬ":"нет")}");

        var clips = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>()
            .Where(c=>!c.name.StartsWith("__preview")).ToList();
        sb.AppendLine($"--- клипов: {clips.Count} ---");
        foreach (var c in clips.OrderBy(c=>c.name)) {
            var b = AnimationUtility.GetCurveBindings(c);
            sb.AppendLine($"  {c.length,7:F2}s curves={b.Length,4}  {c.name}");
        }
        Object.DestroyImmediate(go);
        Debug.Log(sb.ToString());
    }
}
