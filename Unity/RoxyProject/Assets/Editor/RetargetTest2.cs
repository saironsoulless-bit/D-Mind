using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ищет РАБОЧУЮ математику ретаргета: перебирает варианты и печатает
/// суммарную ошибку по мировым позициям ключевых костей.
/// </summary>
public static class RetargetTest2
{
    const string SrcFbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string TgtFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string SrcClipPath = "Assets/Roxy/Animations/FBX/T-Pose@Dwarf Idle.fbx";

    static readonly string[] Keys = { "Head", "Neck", "Spine", "Left Foot", "Left Toe", "Right Foot" };

    [MenuItem("Roxy/Тест ретаргета 2")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ТЕСТ РЕТАРГЕТА 2 ===");

        var srcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SrcFbx);
        var tgtPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TgtFbx);
        var clip = AssetDatabase.LoadAllAssetsAtPath(SrcClipPath)
            .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));

        // эталон из оригинала
        var refPos = new Dictionary<string, Vector3>();
        var srcA = Instantiate(srcPrefab);
        try
        {
            clip.SampleAnimation(srcA, 0f);
            foreach (var k in Keys)
            {
                var t = FindPart(srcA.transform, k);
                if (t != null) refPos[k] = t.position;
            }
        }
        finally { Object.DestroyImmediate(srcA); }

        // связки
        var srcB = Instantiate(srcPrefab);
        var tgtB = Instantiate(tgtPrefab);
        var pairs = new List<(string s, string t)>();
        try
        {
            foreach (var kv in RoxyBoneMap.FbxToGlb)
            {
                var st = FindByName(srcB.transform, kv.Key);
                var tt = FindByName(tgtB.transform, kv.Value);
                if (st != null && tt != null) pairs.Add((kv.Key, kv.Value));
            }
        }
        finally { Object.DestroyImmediate(srcB); Object.DestroyImmediate(tgtB); }

        var seen = new HashSet<string>();
        pairs = pairs.Where(p => seen.Add(p.t)).ToList();

        foreach (var variant in new[] { "A_srcdepth", "B_tgtdepth", "C_local_left", "D_local_right", "E_aim_tgtdepth" })
        {
            var tgtGo = Instantiate(tgtPrefab);
            var srcGo = Instantiate(srcPrefab);
            try
            {
                // rest
                var srcRestW = new Dictionary<string, Quaternion>();
                var tgtRestW = new Dictionary<string, Quaternion>();
                var srcRestL = new Dictionary<string, Quaternion>();
                var tgtRestL = new Dictionary<string, Quaternion>();

                foreach (var (s, t) in pairs)
                {
                    var st = FindByName(srcGo.transform, s);
                    var tt = FindByName(tgtGo.transform, t);
                    srcRestW[s] = st.rotation; tgtRestW[t] = tt.rotation;
                    srcRestL[s] = st.localRotation; tgtRestL[t] = tt.localRotation;
                }

                clip.SampleAnimation(srcGo, 0f);

                // порядок
                IEnumerable<(string s, string t)> ordered;
                if (variant == "A_srcdepth")
                    ordered = pairs.OrderBy(p => Depth(FindByName(srcGo.transform, p.s)));
                else
                    ordered = pairs.OrderBy(p => Depth(FindByName(tgtGo.transform, p.t)));

                var childMap = new Dictionary<string, string>();
                foreach (var (s, t) in pairs)
                {
                    var st = FindByName(srcGo.transform, s);
                    foreach (var (s2, t2) in pairs)
                    {
                        var st2 = FindByName(srcGo.transform, s2);
                        if (st2 != null && st != null && st2.parent == st) { childMap[t] = t2; break; }
                    }
                }

                foreach (var (s, t) in ordered)
                {
                    var st = FindByName(srcGo.transform, s);
                    var tt = FindByName(tgtGo.transform, t);

                    switch (variant)
                    {
                        case "C_local_left":
                            tt.localRotation = (st.localRotation * Quaternion.Inverse(srcRestL[s])) * tgtRestL[t];
                            break;
                        case "D_local_right":
                            tt.localRotation = tgtRestL[t] * (Quaternion.Inverse(srcRestL[s]) * st.localRotation);
                            break;
                        default:
                            tt.rotation = (st.rotation * Quaternion.Inverse(srcRestW[s])) * tgtRestW[t];
                            if (variant == "E_aim_tgtdepth" && childMap.TryGetValue(t, out var ct))
                            {
                                var sc = FindByName(srcGo.transform, ct);
                                var tc = FindByName(tgtGo.transform, ct);
                                if (sc != null && tc != null)
                                {
                                    var sd = sc.position - st.position;
                                    var td = tc.position - tt.position;
                                    if (sd.sqrMagnitude > 1e-8f && td.sqrMagnitude > 1e-8f)
                                        tt.rotation = Quaternion.FromToRotation(td.normalized, sd.normalized) * tt.rotation;
                                }
                            }
                            break;
                    }
                }

                sb.AppendLine();
                sb.AppendLine($"--- {variant} ---");
                float total = 0f;
                foreach (var k in Keys)
                {
                    var t = FindByName(tgtGo.transform, MapName(k));
                    if (t == null || !refPos.ContainsKey(k)) continue;
                    float err = Vector3.Distance(t.position, refPos[k]);
                    total += err;
                    sb.AppendLine($"  {k,-11} ({t.position.x:F2}, {t.position.y:F2}, {t.position.z:F2})  err={err:F2}");
                }
                sb.AppendLine($"  СУММА = {total:F2} м");
            }
            finally { Object.DestroyImmediate(tgtGo); Object.DestroyImmediate(srcGo); }
        }

        Debug.Log(sb.ToString());
    }

    static GameObject Instantiate(GameObject prefab)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.position = Vector3.zero;
        go.transform.rotation = Quaternion.identity;
        return go;
    }

    static int Depth(Transform t)
    {
        int d = 0;
        while (t != null && t.parent != null) { t = t.parent; d++; }
        return d;
    }

    static string MapName(string k)
    {
        switch (k)
        {
            case "Head": return "Head_jnt_07_12";
            case "Neck": return "Neck_jnt_06_11";
            case "Spine": return "Spine_jnt_04_9";
            case "Left Foot": return "L_Ankle_jnt_068_104";
            case "Left Toe": return "L_Toe_jnt_069_105";
            case "Right Foot": return "R_Ankle_jnt_074_113";
            default: return k;
        }
    }

    static Transform FindPart(Transform root, string part)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (t.name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0) return t;
        return null;
    }

    static Transform FindByName(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (t.name == name) return t;
        return null;
    }
}
