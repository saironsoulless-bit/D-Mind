using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Проверяет 3 варианта математики ретаргета и печатает ошибку
/// по мировым позициям ключевых костей. Выбираем лучший по числам.
/// </summary>
public static class RetargetTest
{
    const string SrcFbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string TgtFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string SrcClipPath = "Assets/Roxy/Animations/FBX/T-Pose@Dwarf Idle.fbx";

    [MenuItem("Roxy/Тест вариантов ретаргета")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ТЕСТ ВАРИАНТОВ РЕТАРГЕТА ===");

        var srcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SrcFbx);
        var tgtPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TgtFbx);
        var clip = AssetDatabase.LoadAllAssetsAtPath(SrcClipPath)
            .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
        if (clip == null) { Debug.LogError("нет клипа"); return; }

        // эталонные позиции из ОРИГИНАЛА
        var refPos = new Dictionary<string, Vector3>();
        var srcGo = (GameObject)PrefabUtility.InstantiatePrefab(srcPrefab);
        try
        {
            srcGo.transform.position = Vector3.zero;
            srcGo.transform.rotation = Quaternion.identity;
            clip.SampleAnimation(srcGo, 0f);
            foreach (var k in new[] { "Head", "Neck", "Spine", "Left Foot", "Left Toe", "Right Foot" })
            {
                var t = FindPart(srcGo.transform, k);
                if (t != null) refPos[k] = t.position;
            }
            sb.AppendLine("эталон (оригинал):");
            foreach (var kv in refPos)
                sb.AppendLine($"  {kv.Key,-12} ({kv.Value.x:F2}, {kv.Value.y:F2}, {kv.Value.z:F2})");
        }
        finally { Object.DestroyImmediate(srcGo); }

        // связки
        var srcIdx = Index(srcPrefab);
        var tgtIdx = Index(tgtPrefab);
        var pairs = new List<(string s, string t)>();
        foreach (var kv in RoxyBoneMap.FbxToGlb)
            if (srcIdx.ContainsKey(kv.Key) && tgtIdx.ContainsKey(kv.Value))
                pairs.Add((kv.Key, kv.Value));
        var seen = new HashSet<string>();
        pairs = pairs.Where(p => seen.Add(p.t)).ToList();

        foreach (var variant in new[] { "A_world", "B_world_aim", "C_local" })
        {
            var tgtGo = (GameObject)PrefabUtility.InstantiatePrefab(tgtPrefab);
            try
            {
                tgtGo.transform.position = Vector3.zero;
                tgtGo.transform.rotation = Quaternion.identity;

                // rest-значения
                var srcRestW = new Dictionary<string, Quaternion>();
                var tgtRestW = new Dictionary<string, Quaternion>();
                var srcRestL = new Dictionary<string, Quaternion>();
                var tgtRestL = new Dictionary<string, Quaternion>();

                var srcTmp = (GameObject)PrefabUtility.InstantiatePrefab(srcPrefab);
                srcTmp.transform.position = Vector3.zero;
                srcTmp.transform.rotation = Quaternion.identity;
                foreach (var (s, t) in pairs)
                {
                    var st = FindByName(srcTmp.transform, s);
                    var tt = FindByName(tgtGo.transform, t);
                    if (st == null || tt == null) continue;
                    srcRestW[s] = st.rotation; srcRestL[s] = st.localRotation;
                    tgtRestW[t] = tt.rotation; tgtRestL[t] = tt.localRotation;
                }
                Object.DestroyImmediate(srcTmp);

                // сэмплируем оригинал
                var srcGo2 = (GameObject)PrefabUtility.InstantiatePrefab(srcPrefab);
                srcGo2.transform.position = Vector3.zero;
                srcGo2.transform.rotation = Quaternion.identity;
                clip.SampleAnimation(srcGo2, 0f);

                // дочерние пары для aiming
                var childOf = new Dictionary<string, string>();
                foreach (var (s, t) in pairs)
                {
                    var st = FindByName(srcGo2.transform, s);
                    foreach (var (s2, t2) in pairs)
                    {
                        var st2 = FindByName(srcGo2.transform, s2);
                        if (st2 != null && st != null && st2.parent == st) { childOf[t] = t2; break; }
                    }
                }

                var ordered = pairs.OrderBy(p =>
                {
                    var st = FindByName(srcGo2.transform, p.s);
                    int d = 0; var c = st; while (c != null && c.parent != null) { c = c.parent; d++; }
                    return d;
                }).ToList();

                foreach (var (s, t) in ordered)
                {
                    var st = FindByName(srcGo2.transform, s);
                    var tt = FindByName(tgtGo.transform, t);
                    if (st == null || tt == null) continue;
                    if (!srcRestW.ContainsKey(s) || !tgtRestW.ContainsKey(t)) continue;

                    if (variant == "A_world")
                    {
                        var d = st.rotation * Quaternion.Inverse(srcRestW[s]);
                        tt.rotation = d * tgtRestW[t];
                    }
                    else if (variant == "B_world_aim")
                    {
                        var d = st.rotation * Quaternion.Inverse(srcRestW[s]);
                        tt.rotation = d * tgtRestW[t];

                        if (childOf.TryGetValue(t, out var ct))
                        {
                            var sc = FindByName(srcGo2.transform, ct);
                            var tc = FindByName(tgtGo.transform, ct);
                            if (sc != null && tc != null)
                            {
                                var sd = sc.position - st.position;
                                var td = tc.position - tt.position;
                                if (sd.sqrMagnitude > 1e-8f && td.sqrMagnitude > 1e-8f)
                                    tt.rotation = Quaternion.FromToRotation(td.normalized, sd.normalized) * tt.rotation;
                            }
                        }
                    }
                    else // C_local
                    {
                        var d = st.localRotation * Quaternion.Inverse(srcRestL[s]);
                        tt.localRotation = d * tgtRestL[t];
                    }
                }
                Object.DestroyImmediate(srcGo2);

                // меряем
                sb.AppendLine();
                sb.AppendLine($"--- вариант {variant} ---");
                float total = 0f;
                foreach (var k in new[] { "Head", "Neck", "Spine", "Left Foot", "Left Toe", "Right Foot" })
                {
                    string tgtName = MapName(k);
                    var t = FindByName(tgtGo.transform, tgtName);
                    if (t == null || !refPos.ContainsKey(k)) continue;
                    var p = t.position; var r = refPos[k];
                    float err = Vector3.Distance(p, r);
                    total += err;
                    sb.AppendLine($"  {k,-12} ({p.x:F2}, {p.y:F2}, {p.z:F2})  ошибка={err:F2} м");
                }
                sb.AppendLine($"  СУММА ошибок = {total:F2} м");
            }
            finally { Object.DestroyImmediate(tgtGo); }
        }

        Debug.Log(sb.ToString());
    }

    static string MapName(string srcPart)
    {
        switch (srcPart)
        {
            case "Head": return "Head_jnt_07_12";
            case "Neck": return "Neck_jnt_06_11";
            case "Spine": return "Spine_jnt_04_9";
            case "Left Foot": return "L_Ankle_jnt_068_104";
            case "Left Toe": return "L_Toe_jnt_069_105";
            case "Right Foot": return "R_Ankle_jnt_074_113";
            default: return srcPart;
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

    static Dictionary<string, Transform> Index(GameObject prefab)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var d = new Dictionary<string, Transform>();
        foreach (var t in go.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        Object.DestroyImmediate(go);
        return d;
    }
}
