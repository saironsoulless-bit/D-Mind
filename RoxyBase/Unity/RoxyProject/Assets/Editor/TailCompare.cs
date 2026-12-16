using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ЗАМЕР ХВОСТА: оригинал GLB против нашего клипа.
/// Снимаем мировые позиции костей хвоста относительно таза и сравниваем
/// в долях длины хвоста — чтобы разница масштаба не мешала.
/// </summary>
public static class TailCompare
{
    const string Glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string Fbx = "Assets/Roxy/Model/T-Pose.fbx";

    [MenuItem("Roxy/Замер хвоста GLB vs наш")]
    public static void Run()
    {
        var sb = new StringBuilder();

        var src = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>(Glb));
        var tgt = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
        src.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        tgt.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        foreach (var a in src.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.enabled = false; }
        foreach (var a in tgt.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }
        Physics.SyncTransforms();

        // порт доп. костей как при сборке
        var glbMap0 = Index(src);
        var fbxMap0 = Index(tgt);
        float hF = H(tgt), hG = H(src);
        float k = (hF > 0.01f && hG > 0.01f) ? hF / hG : 1f;

        var f2g = new System.Collections.Generic.Dictionary<Transform, Transform>();
        foreach (var kv in RoxyBoneMap.FbxToGlb)
            if (fbxMap0.TryGetValue(kv.Key, out var f) && glbMap0.TryGetValue(kv.Value, out var g)) f2g[f] = g;
        var g2f = new System.Collections.Generic.Dictionary<Transform, Transform>();
        foreach (var kv in f2g) if (!g2f.ContainsKey(kv.Value)) g2f[kv.Value] = kv.Key;

        foreach (var kv in RoxyBoneMap.GlbExtraBones)
        {
            if (!glbMap0.TryGetValue(kv.Key, out var g)) continue;
            Transform aG = g.parent, aF = null;
            while (aG != null) { if (g2f.TryGetValue(aG, out var fnd)) { aF = fnd; break; } aG = aG.parent; }
            if (aF == null) continue;
            Vector3 off = (g.position - aG.position) * k;
            var bone = new GameObject(kv.Key);
            bone.transform.SetParent(aF, false);
            bone.transform.position = aF.position + off;
            bone.transform.rotation = aF.rotation;
        }
        Physics.SyncTransforms();

        // сравнение по нескольким клипам
        foreach (var pair in new (string srcKey, string tgtName)[]
        {
            ("roxy_idle_loop", "W_Roxy_Idle_LOOP"),
            ("roxy_walk_loop", "W_Roxy_Walk_LOOP"),
            ("roxy_run_loop",  "W_Roxy_Run_LOOP"),
        })
        {
            var sc = AssetDatabase.LoadAllAssetsAtPath(Glb).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name.ToLowerInvariant().Contains(pair.srcKey));
            var tc = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                "Assets/Roxy/Animations/WolfMaster/" + pair.tgtName + ".anim");
            if (sc == null || tc == null) { sb.AppendLine($"[TC] нет клипа {pair.tgtName}"); continue; }

            sb.AppendLine();
            sb.AppendLine($"=== {pair.tgtName} ===");

            var sAll = src.GetComponentsInChildren<Transform>();
            var tAll = tgt.GetComponentsInChildren<Transform>();
            var names = new (string s, string t)[]
            {
                ("TailBase_jnt","Tail 1"), ("TailB_jnt","Tail 2"), ("TailC_jnt","Tail 3"),
                ("TailD_jnt","Tail 4"), ("TailE_jnt","Tail 5"),
                ("TailF_jnt","TailF_jnt"), ("TailEND_jnt","TailEND_jnt")
            };

            foreach (var t in new[] { 0.0f, 0.25f, 0.5f, 0.75f })
            {
                sc.SampleAnimation(src, sc.length * t);
                tc.SampleAnimation(tgt, tc.length * t);
                Physics.SyncTransforms();

                // позиция кончика относительно базы, в долях длины
                var sBase = sAll.FirstOrDefault(x => x.name.StartsWith("TailBase_jnt"));
                var sTip = sAll.FirstOrDefault(x => x.name.StartsWith("TailEND_jnt"));
                var tBase = tAll.FirstOrDefault(x => x.name.StartsWith("Tail 1"));
                var tTip = tAll.FirstOrDefault(x => x.name.StartsWith("TailEND_jnt"));
                if (sBase == null || sTip == null || tBase == null || tTip == null) { sb.AppendLine("  нет костей"); break; }

                Vector3 ds = sTip.position - sBase.position;
                Vector3 dt = tTip.position - tBase.position;
                float ang = Vector3.Angle(ds, dt);
                sb.AppendLine($"  t={t:F2}  угол база→кончик={ang:F1}°  " +
                              $"srclen={ds.magnitude:F3} tgtlen={dt.magnitude:F3}");
            }
        }

        Object.DestroyImmediate(src);
        Object.DestroyImmediate(tgt);
        Debug.Log(sb.ToString());
    }

    static float H(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 0f;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b.size.y;
    }

    static System.Collections.Generic.Dictionary<string, Transform> Index(GameObject g)
    {
        var d = new System.Collections.Generic.Dictionary<string, Transform>();
        foreach (var t in g.GetComponentsInChildren<Transform>())
            if (t != g.transform && !d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }
}
