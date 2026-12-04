using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// СТРОИТ T-ПОЗУ на нашем скелете — версия 2.
///
/// ЧТО ИСПРАВЛЕНО против версии 1:
///  • убрана «скрутка» — она перекручивала голову и ладони
///  • направление берётся по ЦЕПОЧКЕ, а не по любой дочерней кости:
///    у головы дочерняя — челюсть, у кисти — палец; прицеливание по ним
///    выворачивало кость. Если внятной дочерней нет — кость не трогаем.
///  • кость правится только если расхождение с эталоном больше порога
///    (уже стоящие правильно голова/кисти остаются как есть)
///  • родитель обрабатывается раньше ребёнка
/// </summary>
public static class TposeBuilder2
{
    const string SrcFbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string TgtFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";
    const string ClipOut = "Assets/Roxy/Animations/ZERO_Tpose.anim";

    /// <summary>Ниже этого угла кость считается правильно стоящей.</summary>
    const float FixThresholdDeg = 12f;

    /// <summary>Кости, которые НЕ трогаем: их ориентация уже верна.</summary>
    static readonly string[] Skip = { "jaw", "eye", "eyelid", "ear", "hair", "spine", "chest", "tail", "root", "c_world", "prop" };

    [MenuItem("Roxy/Построить T-позу v2")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);

        var srcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SrcFbx);
        var tgtPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TgtFbx);
        if (srcPrefab == null || tgtPrefab == null) { Debug.LogError("нет префабов"); return; }

        var src = Instantiate(srcPrefab);
        var tgt = Instantiate(tgtPrefab);

        var log = new StringBuilder();

        try
        {
            var srcMap = Map(src);
            var tgtMap = Map(tgt);

            // пары: эталон ↔ наша
            var pairs = new List<(Transform s, Transform t, int depth)>();
            foreach (var kv in RoxyBoneMap.FbxToGlb)
            {
                if (!srcMap.TryGetValue(kv.Key, out var s)) continue;
                if (!tgtMap.TryGetValue(kv.Value, out var t)) continue;
                pairs.Add((s, t, Depth(s)));
            }
            pairs = pairs.OrderBy(p => p.depth).ToList();

            // карта «наша кость → эталонная»
            var srcOf = new Dictionary<Transform, Transform>();
            foreach (var (s, t, _) in pairs) srcOf[t] = s;

            // карта «наша кость → её дочерние в маппинге»
            var childrenOf = new Dictionary<Transform, List<Transform>>();
            foreach (var (s, t, _) in pairs)
            {
                childrenOf[t] = new List<Transform>();
                foreach (var (s2, t2, _) in pairs)
                    if (s2.parent == s) childrenOf[t].Add(t2);
            }

            log.AppendLine("=== T-ПОЗА v2 ===");
            log.AppendLine($"пар: {pairs.Count}");
            log.AppendLine();

            int fixedCount = 0, skippedAngle = 0, skippedNoChild = 0, skippedByName = 0;

            foreach (var (s, t, _) in pairs)
            {
                string low = t.name.ToLowerInvariant();
                if (Skip.Any(x => low.Contains(x))) { skippedByName++; continue; }

                // Выравнивание по направлению к дочерней кости, без скрутки.
                var kids = childrenOf.TryGetValue(t, out var list) ? list : new List<Transform>();
                if (kids.Count != 1) { skippedNoChild++; continue; }

                Transform tChild = kids[0];
                if (!srcOf.TryGetValue(tChild, out var sChild)) { skippedNoChild++; continue; }

                Vector3 srcDir = sChild.position - s.position;
                Vector3 tgtDir = tChild.position - t.position;

                if (srcDir.sqrMagnitude < 1e-8f || tgtDir.sqrMagnitude < 1e-8f)
                { skippedNoChild++; continue; }

                float angle = Vector3.Angle(tgtDir, srcDir);
                if (angle < FixThresholdDeg) { skippedAngle++; continue; }

                Quaternion align = Quaternion.FromToRotation(tgtDir.normalized, srcDir.normalized);
                t.rotation = align * t.rotation;
                fixedCount++;

                log.AppendLine($"  {t.name,-28} было {angle,5:F0}° → выровнено");
            }

            log.AppendLine();
            log.AppendLine($"исправлено костей: {fixedCount}");
            log.AppendLine($"уже стояли верно: {skippedAngle}");
            log.AppendLine($"пропущено (нет цепочки): {skippedNoChild}");
            log.AppendLine($"пропущено по имени: {skippedByName}");

            // ---- результат ----
            var resultLocal = new Dictionary<Transform, Quaternion>();
            foreach (var (_, t, _) in pairs) resultLocal[t] = t.localRotation;

            // эталон T-Pose.fbx стоит в той же точке — убираем его из кадра,
            // иначе он накладывается на нашу модель и мешает смотреть
            foreach (var r in src.GetComponentsInChildren<Renderer>())
                r.enabled = false;

            SizeTo(tgt, 1.75f);

            Render(tgt, OutDir + "/TP2_front.png", new Vector3(0f, 1.05f, 3.8f), 0f);
            Render(tgt, OutDir + "/TP2_back.png", new Vector3(0f, 1.05f, -3.8f), 0f);
            Render(tgt, OutDir + "/TP2_side.png", new Vector3(3.8f, 1.05f, 0f), 0f);
            Render(tgt, OutDir + "/TP2_hands.png", new Vector3(0.8f, 1.35f, 1.6f), 0f);
            Render(tgt, OutDir + "/TP2_head.png", new Vector3(0f, 1.55f, 1.3f), 0f);

            SaveClip(tgt, resultLocal);

            Debug.Log(log.ToString());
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

    static void Render(GameObject go, string path, Vector3 camPos, float unused)
    {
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
        camGo.transform.LookAt(new Vector3(0f, 1.05f, 0f));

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
