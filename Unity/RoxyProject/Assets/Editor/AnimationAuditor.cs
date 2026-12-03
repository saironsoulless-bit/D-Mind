using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ПОКАДРОВАЯ ПРОВЕРКА ВСЕХ ВОЛЧЬИХ АНИМАЦИЙ.
///
/// Для каждого клипа сэмплирует кадры и меряет В МИРОВЫХ КООРДИНАТАХ:
///   1. Направление сегментов конечностей (плечо→локоть, локоть→кисть,
///      бедро→колено, колено→стопа) у источника (GLB) и у результата (FBX).
///      Если угол между ними большой — конечность смотрит не туда = поломка.
///   2. Перегиб колена/локтя в обратную сторону.
///   3. Провал ступней под пол.
///
/// Пишет отчёт в Docs/AnimationAudit.md и логирует сводку.
/// </summary>
public static class AnimationAuditor
{
    const string GlbPath = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string FbxPath = "Assets/Roxy/Model/T-Pose.fbx";
    const string OutMd = @"C:\SAIRON\Roxy\Docs\AnimationAudit.md";

    /// <summary>Связь кости источника и цели + дочерний сегмент для прицеливания.</summary>
    class LinkData
    {
        public Transform s, t;
        public Quaternion sr, tr;
        public int depth;
        public Transform sChild, tChild;
    }

    static int Depth(Transform t)
    {
        int d = 0;
        while (t.parent != null) { t = t.parent; d++; }
        return d;
    }

    // сегменты: имя FBX-кости начала -> имя FBX-кости конца
    static readonly (string from, string to, string label)[] Segments =
    {
        ("Left Shoulder", "Left Arm",   "L плечо"),
        ("Left Arm",      "Left Elbow", "L предплечье"),
        ("Left Elbow",    "Left Hand",  "L кисть"),
        ("Right Shoulder","Right Arm",  "R плечо"),
        ("Right Arm",     "Right Elbow","R предплечье"),
        ("Right Elbow",   "Right Hand", "R кисть"),
        ("Left leg",      "Left Knee",  "L бедро"),
        ("Left Knee",     "Left Foot",  "L голень"),
        ("Left Foot",     "Left Toe",   "L стопа"),
        ("Right leg",     "Right Knee", "R бедро"),
        ("Right Knee",    "Right Foot", "R голень"),
        ("Right Foot",    "Right Toe",  "R стопа"),
    };

    [MenuItem("Roxy/Аудит всех волчьих анимаций")]
    public static void Audit()
    {
        var report = new StringBuilder();
        report.AppendLine("# Покадровый аудит анимаций");
        report.AppendLine();
        report.AppendLine("Проверка в мировых координатах: сравниваются направления");
        report.AppendLine("сегментов конечностей у источника (GLB) и результата (FBX).");
        report.AppendLine("Ретаргет с ПРИЦЕЛИВАНИЕМ (как в плеере).");
        report.AppendLine();
        report.AppendLine("Порог поломки: расхождение направления > **25°**.");
        report.AppendLine();

        // ---- загрузка ----
        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (glbPrefab == null || fbxPrefab == null)
        {
            Debug.LogError("[Audit] не найдены префабы");
            return;
        }

        var src = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
        var dst = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
        try
        {
            src.transform.position = Vector3.zero;
            src.transform.rotation = Quaternion.identity;
            dst.transform.position = Vector3.zero;
            dst.transform.rotation = Quaternion.identity;
            src.transform.localScale = Vector3.one * 0.01f;

            NormalizeHeight(src, 1.75f);
            NormalizeHeight(dst, 1.75f);

            var srcIdx = Index(src);
            var dstIdx = Index(dst);

            // rest-повороты для переноса + связи сегментов для прицеливания
            var links = new List<LinkData>();
            var byDstName = new Dictionary<string, LinkData>();
            foreach (var kv in RoxyBoneMap.FbxToGlb)
            {
                if (!srcIdx.TryGetValue(kv.Value, out var s)) continue;
                if (!dstIdx.TryGetValue(kv.Key, out var t)) continue;

                var ld = new LinkData
                {
                    s = s, t = t,
                    sr = s.rotation, tr = t.rotation,
                    depth = Depth(t),
                };
                links.Add(ld);
                byDstName[kv.Key] = ld;
            }

            // связываем дочерние сегменты
            foreach (var ld in links)
            {
                foreach (var kv in RoxyBoneMap.FbxToGlb)
                {
                    if (!dstIdx.TryGetValue(kv.Key, out var cand)) continue;
                    if (cand.parent != ld.t) continue;
                    if (byDstName.TryGetValue(kv.Key, out var cl))
                    {
                        ld.tChild = cand;
                        ld.sChild = cl.s;
                        break;
                    }
                }
            }

            var ordered = links.OrderBy(x => x.depth).ToList();
            Debug.Log($"[Audit] пар костей: {links.Count}, с сегментами: " +
                      $"{links.Count(x => x.tChild != null)}");

            var clips = AssetDatabase.LoadAllAssetsAtPath(GlbPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview") && !c.name.ToLowerInvariant().Contains("_add"))
                .OrderBy(c => c.name).ToList();
            Debug.Log($"[Audit] клипов к проверке: {clips.Count}");

            var rows = new List<(string clip, float maxDirErr, string worstSeg, int worstFrame,
                                 float maxKneeFlip, float minFootY, bool broken)>();

            int done = 0;
            foreach (var clip in clips)
            {
                float len = clip.length;
                if (len < 0.02f) continue;

                float dt = 1f / 30f;
                int frames = Mathf.Clamp(Mathf.CeilToInt(len / dt), 2, 120);

                float maxDir = 0f, maxKnee = 0f, minFoot = float.MaxValue;
                string worstSeg = "";
                int worstFrame = 0;

                for (int fi = 0; fi < frames; fi++)
                {
                    float time = len * fi / (frames - 1f);

                    // 1. ставим источник на кадр
                    clip.SampleAnimation(src, time);

                    // 2. переносим мировые повороты + прицеливаем сегменты
                    foreach (var ld in ordered)
                    {
                        Quaternion delta = ld.s.rotation * Quaternion.Inverse(ld.sr);
                        ld.t.rotation = delta * ld.tr;

                        if (ld.sChild != null && ld.tChild != null)
                        {
                            Vector3 sd = ld.sChild.position - ld.s.position;
                            Vector3 td = ld.tChild.position - ld.t.position;
                            if (sd.sqrMagnitude > 1e-8f && td.sqrMagnitude > 1e-8f)
                            {
                                sd.Normalize(); td.Normalize();
                                ld.t.rotation = Quaternion.FromToRotation(td, sd) * ld.t.rotation;
                            }
                        }
                    }

                    // 3. меряем направления сегментов
                    foreach (var (fromN, toN, label) in Segments)
                    {
                        if (!srcIdx.TryGetValue(RoxyBoneMap.FbxToGlb[fromN], out var sA)) continue;
                        if (!srcIdx.TryGetValue(RoxyBoneMap.FbxToGlb[toN], out var sB)) continue;
                        if (!dstIdx.TryGetValue(fromN, out var tA)) continue;
                        if (!dstIdx.TryGetValue(toN, out var tB)) continue;

                        Vector3 dSrc = (sB.position - sA.position).normalized;
                        Vector3 dDst = (tB.position - tA.position).normalized;
                        if (dSrc.sqrMagnitude < 1e-6f || dDst.sqrMagnitude < 1e-6f) continue;

                        float ang = Vector3.Angle(dSrc, dDst);
                        if (ang > maxDir) { maxDir = ang; worstSeg = label; worstFrame = fi; }
                    }

                    // 4. перегиб колена (голень не должна уходить вперёд)
                    maxKnee = Mathf.Max(maxKnee, KneeHyperext(dstIdx, "Left"));
                    maxKnee = Mathf.Max(maxKnee, KneeHyperext(dstIdx, "Right"));

                    // 5. провал ступней
                    foreach (var footN in new[] { "Left Toe", "Right Toe", "Left Foot", "Right Foot" })
                        if (dstIdx.TryGetValue(footN, out var f))
                            minFoot = Mathf.Min(minFoot, f.position.y);
                }

                bool broken = maxDir > 25f || minFoot < -0.05f;
                rows.Add((clip.name, maxDir, worstSeg, worstFrame, maxKnee, minFoot, broken));

                done++;
                if (done % 20 == 0) Debug.Log($"[Audit] {done}/{clips.Count}...");
            }

            // ---- отчёт ----
            int brokenCount = rows.Count(r => r.broken);
            report.AppendLine($"**Всего клипов:** {rows.Count}  |  **Сломано:** {brokenCount}");
            report.AppendLine();

            report.AppendLine("## Сломанные клипы (расхождение > 25° или ступни под полом)");
            report.AppendLine();
            report.AppendLine("| Клип | Макс. ошибка | Худший сегмент | Кадр | Ступни Y |");
            report.AppendLine("|---|---|---|---|---|");
            foreach (var r in rows.Where(x => x.broken).OrderByDescending(x => x.maxDirErr).Take(40))
                report.AppendLine($"| `{Shorten(r.clip, 46)}` | **{r.maxDirErr:F1}°** | {r.worstSeg} | {r.worstFrame} | {r.minFootY:F3} |");

            report.AppendLine();
            report.AppendLine("## Лучшие клипы");
            report.AppendLine();
            report.AppendLine("| Клип | Макс. ошибка | Худший сегмент | Ступни Y |");
            report.AppendLine("|---|---|---|---|");
            foreach (var r in rows.Where(x => !x.broken).OrderBy(x => x.maxDirErr).Take(15))
                report.AppendLine($"| `{Shorten(r.clip, 46)}` | {r.maxDirErr:F1}° | {r.worstSeg} | {r.minFootY:F3} |");

            Directory.CreateDirectory(Path.GetDirectoryName(OutMd));
            File.WriteAllText(OutMd, report.ToString(), new UTF8Encoding(false));

            Debug.Log($"[Audit] ГОТОВО. Клипов={rows.Count} сломано={brokenCount} " +
                      $"средняя ошибка={rows.Average(r => r.maxDirErr):F1}° " +
                      $"макс={rows.Max(r => r.maxDirErr):F1}°");
            Debug.Log($"[Audit] отчёт: {OutMd}");

            AuditHuman();
        }
        finally
        {
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(dst);
        }
    }

    // -------------------------------------------------------------
    // Проверка ЛЮДСКИХ анимаций: наклон корпуса, ноги под полом
    // -------------------------------------------------------------
    [MenuItem("Roxy/Аудит людских анимаций (наклон)")]
    public static void AuditHuman()
    {
        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (fbxPrefab == null) { Debug.LogError("[AuditHuman] нет FBX"); return; }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
        try
        {
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            NormalizeHeight(go, 1.75f);

            var idx = Index(go);
            var clips = new List<AnimationClip>();
            var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/Roxy/Animations/FBX" });
            foreach (var g in guids)
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview"))
                        if (!clips.Any(x => x.name == c.name)) clips.Add(c);
            }

            var report = new StringBuilder();
            report.AppendLine();
            report.AppendLine("## Людские анимации: наклон корпуса и посадка на пол");
            report.AppendLine();
            report.AppendLine("«Наклон» — угол между осью таз→голова и вертикалью (0° = стоит прямо).");
            report.AppendLine();
            report.AppendLine("| Клип | Наклон таз→голова | Мин. Y ступней | Мин. Y меша | Статус |");
            report.AppendLine("|---|---|---|---|---|");

            foreach (var clip in clips.OrderBy(c => c.name))
            {
                float len = clip.length;
                if (len < 0.02f) continue;

                int frames = Mathf.Clamp(Mathf.CeilToInt(len / (1f / 30f)), 2, 90);
                float maxTilt = 0f, minFoot = float.MaxValue, minMesh = float.MaxValue;
                float hipsY0 = float.NaN;

                for (int fi = 0; fi < frames; fi++)
                {
                    float t = len * fi / (frames - 1f);
                    clip.SampleAnimation(go, t);
                    Physics.SyncTransforms();

                    if (idx.TryGetValue("Hips", out var hips) && idx.TryGetValue("Head", out var head))
                    {
                        Vector3 axis = (head.position - hips.position).normalized;
                        float tilt = Vector3.Angle(axis, Vector3.up);
                        if (tilt > 90f) tilt = 180f - tilt;   // вниз головой тоже наклон
                        maxTilt = Mathf.Max(maxTilt, tilt);
                        if (float.IsNaN(hipsY0)) hipsY0 = hips.position.y;
                    }

                    foreach (var fn in new[] { "Left Toe", "Right Toe", "Left Foot", "Right Foot" })
                        if (idx.TryGetValue(fn, out var f))
                            minFoot = Mathf.Min(minFoot, f.position.y);

                    foreach (var r in go.GetComponentsInChildren<Renderer>())
                        if (r.enabled && r.bounds.size.y > 0.01f)
                            minMesh = Mathf.Min(minMesh, r.bounds.min.y);
                }

                bool badTilt = maxTilt > 25f;
                bool sunk = minMesh < -0.05f;
                string status = (badTilt ? "НАКЛОН " : "") + (sunk ? "ПОД ПОЛОМ" : "");
                if (status.Trim().Length == 0) status = "ок";

                report.AppendLine($"| `{Shorten(clip.name, 30)}` | {maxTilt:F1}° | " +
                                  $"{minFoot:F3} | {minMesh:F3} | {status} |");

                Debug.Log($"[AuditHuman] {clip.name}: tilt={maxTilt:F1}° " +
                          $"minFoot={minFoot:F3} minMesh={minMesh:F3} {status}");
            }

            File.AppendAllText(OutMd, report.ToString(), new UTF8Encoding(false));
            Debug.Log("[AuditHuman] отчёт дописан");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    static float KneeHyperext(Dictionary<string, Transform> dst, string side)
    {
        string upper = side + " leg", knee = side + " Knee", foot = side + " Foot";
        if (!dst.TryGetValue(upper, out var a)) return 0f;
        if (!dst.TryGetValue(knee, out var b)) return 0f;
        if (!dst.TryGetValue(foot, out var c)) return 0f;

        Vector3 thigh = (b.position - a.position).normalized;
        Vector3 shin = (c.position - b.position).normalized;
        // нормальный изгиб: угол между бедром и голенью в сагиттальной плоскости
        float ang = Vector3.Angle(thigh, shin);
        // если голень уходит вперёд сильнее, чем на 155° от бедра — перегиб
        return ang > 155f ? ang - 155f : 0f;
    }

    static void NormalizeHeight(GameObject go, float h)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        if (b.size.y < 1e-4f) return;
        go.transform.localScale *= h / b.size.y;
        Physics.SyncTransforms();
        rs = go.GetComponentsInChildren<Renderer>();
        b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0f, -b.min.y, 0f);
        Physics.SyncTransforms();
    }

    static Dictionary<string, Transform> Index(GameObject go)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in go.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }

    static string Shorten(string s, int n) => s.Length <= n ? s : s.Substring(0, n) + "…";
}
