using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТРОИТ T-ПОЗУ на нашем скелете.
///
/// Задача: при конвертации GLB→FBX rest-поза сломалась (стала «zero pos» —
/// присед с растопыренными пальцами). Настоящая T-поза есть у T-Pose.fbx.
///
/// Метод: для каждой пары костей (RoxyBoneMap) доворачиваем НАШУ кость так,
/// чтобы её направление на дочернюю кость и её «верх» совпали с эталоном.
/// Обход от корня к листьям — чтобы родитель встал раньше ребёнка.
///
/// Результат сохраняется как клип ZERO_Tpose и рендерится в PNG.
/// </summary>
public static class TposeBuilder
{
    const string SrcFbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string TgtFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";
    const string ClipOut = "Assets/Roxy/Animations/ZERO_Tpose.anim";

    [MenuItem("Roxy/Построить T-позу на нашем скелете")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);

        var srcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SrcFbx);
        var tgtPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TgtFbx);
        if (srcPrefab == null || tgtPrefab == null) { Debug.LogError("нет префабов"); return; }

        var src = Instantiate(srcPrefab);
        var tgt = Instantiate(tgtPrefab);

        var sb = new StringBuilder();

        try
        {
            // ---- карта костей ----
            var srcMap = Map(src);
            var tgtMap = Map(tgt);

            var pairs = new List<(Transform s, Transform t, int depth)>();
            foreach (var kv in RoxyBoneMap.FbxToGlb)
            {
                if (!srcMap.TryGetValue(kv.Key, out var s)) continue;
                if (!tgtMap.TryGetValue(kv.Value, out var t)) continue;
                pairs.Add((s, t, Depth(s)));
            }

            // родитель раньше ребёнка
            pairs = pairs.OrderBy(p => p.depth).ToList();

            sb.AppendLine($"=== ПОСТРОЕНИЕ T-ПОЗЫ ===");
            sb.AppendLine($"пар: {pairs.Count}");

            // ---- дочерние пары для прицеливания ----
            var childOf = new Dictionary<Transform, Transform>();
            foreach (var (s, t, _) in pairs)
            {
                foreach (var (s2, t2, _) in pairs)
                {
                    if (s2.parent != s) continue;
                    childOf[t] = t2;
                    break;
                }
            }

            // запоминаем rest нашей модели, чтобы потом записать клип
            var resultLocal = new Dictionary<Transform, Quaternion>();

            // ---- доворачиваем кости ----
            int aimed = 0, twisted = 0;

            foreach (var (s, t, _) in pairs)
            {
                // направление на дочернюю кость в эталоне
                if (!childOf.TryGetValue(t, out var tChild)) continue;

                // ищем соответствующую дочернюю в эталоне
                Transform sChild = null;
                foreach (var (s2, t2, _) in pairs)
                    if (t2 == tChild) { sChild = s2; break; }

                if (sChild == null) continue;

                // ---- 1. направление кости ----
                Vector3 srcDir = sChild.position - s.position;
                Vector3 tgtDir = tChild.position - t.position;

                if (srcDir.sqrMagnitude < 1e-8f || tgtDir.sqrMagnitude < 1e-8f) continue;

                Quaternion align = Quaternion.FromToRotation(tgtDir.normalized, srcDir.normalized);
                t.rotation = align * t.rotation;
                aimed++;

                // ---- 2. скрутка вокруг оси кости ----
                // проектируем «верх» обеих костей на плоскость, перпендикулярную оси
                Vector3 axis = srcDir.normalized;

                Vector3 srcUp = Vector3.ProjectOnPlane(s.up, axis);
                Vector3 tgtUp = Vector3.ProjectOnPlane(t.up, axis);

                if (srcUp.sqrMagnitude > 1e-6f && tgtUp.sqrMagnitude > 1e-6f)
                {
                    Quaternion twist = Quaternion.FromToRotation(tgtUp.normalized, srcUp.normalized);
                    t.rotation = twist * t.rotation;
                    twisted++;
                }
            }

            sb.AppendLine($"довёрнуто по направлению: {aimed}");
            sb.AppendLine($"довёрнуто по скрутке: {twisted}");

            // ---- фиксируем результат ----
            foreach (var (_, t, _) in pairs)
                resultLocal[t] = t.localRotation;

            // ---- печать ключевых костей ----
            sb.AppendLine();
            sb.AppendLine("--- КЛЮЧЕВЫЕ КОСТИ ПОСЛЕ ПОСТРОЕНИЯ ---");
            foreach (var n in new[] { "Root_jnt_03_8", "Spine_jnt_04_9", "Head_jnt_07_12",
                                      "TailBase_jnt_079_122", "HairB_jnt_028_45",
                                      "L_IndexA_jnt_043_65", "L_Ankle_jnt_068_104" })
            {
                if (!tgtMap.TryGetValue(n, out var b)) continue;
                var q = b.localRotation;
                var wp = b.position;
                sb.AppendLine($"  {n,-26} world=({wp.x:F2},{wp.y:F2},{wp.z:F2}) " +
                              $"rot=({q.x:F2},{q.y:F2},{q.z:F2},{q.w:F2})");
            }

            // ---- размер и рендер ----
            SizeTo(tgt, 1.75f);

            Render(tgt, OutDir + "/TP_new_front.png", new Vector3(0f, 1.1f, 3.7f));
            Render(tgt, OutDir + "/TP_new_back.png", new Vector3(0f, 1.1f, -3.7f));
            Render(tgt, OutDir + "/TP_new_side.png", new Vector3(3.7f, 1.1f, 0f));

            // ---- сохраняем клип ----
            SaveClip(tgt, resultLocal);

            Debug.Log(sb.ToString());
            Debug.Log($"[TP] снимки: {OutDir}/TP_new_*.png");
            Debug.Log($"[TP] клип: {ClipOut}");
        }
        finally
        {
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(tgt);
        }
    }

    // =====================================================================

    static void SaveClip(GameObject go, Dictionary<Transform, Quaternion> local)
    {
        var clip = new AnimationClip { name = "ZERO_Tpose", frameRate = 30 };

        foreach (var kv in local)
        {
            if (kv.Key == null) continue;
            string path = AnimationUtility.CalculateTransformPath(kv.Key, go.transform);
            var q = kv.Value;

            clip.SetCurve(path, typeof(Transform), "localRotation.x",
                new AnimationCurve(new Keyframe(0f, q.x), new Keyframe(1f, q.x)));
            clip.SetCurve(path, typeof(Transform), "localRotation.y",
                new AnimationCurve(new Keyframe(0f, q.y), new Keyframe(1f, q.y)));
            clip.SetCurve(path, typeof(Transform), "localRotation.z",
                new AnimationCurve(new Keyframe(0f, q.z), new Keyframe(1f, q.z)));
            clip.SetCurve(path, typeof(Transform), "localRotation.w",
                new AnimationCurve(new Keyframe(0f, q.w), new Keyframe(1f, q.w)));
        }

        AssetDatabase.DeleteAsset(ClipOut);
        AssetDatabase.CreateAsset(clip, ClipOut);
        AssetDatabase.SaveAssets();
    }

    static void Render(GameObject go, string path, Vector3 camPos)
    {
        // свет
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.25f;
        sunGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 40f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
        camGo.transform.position = camPos;
        camGo.transform.LookAt(new Vector3(0f, 0.95f, 0f));

        const int W = 1000, H = 1000;
        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        File.WriteAllBytes(path, tex.EncodeToPNG());

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(sunGo);
    }

    static void SizeTo(GameObject go, float height)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        if (b.size.y < 1e-4f) return;

        go.transform.localScale *= height / b.size.y;
        Physics.SyncTransforms();

        rs = go.GetComponentsInChildren<Renderer>();
        b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0f, -b.min.y, 0f);
        Physics.SyncTransforms();
    }

    static GameObject Instantiate(GameObject prefab)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        return go;
    }

    static Dictionary<string, Transform> Map(GameObject go)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in go.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }

    static int Depth(Transform t)
    {
        int d = 0;
        while (t.parent != null) { t = t.parent; d++; }
        return d;
    }
}
