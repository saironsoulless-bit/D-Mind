using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПЕРЕНОС ХВОСТА И ВОЛОС ИЗ Stage 2.
///
/// Эталон берём из GLB_Body прямо в сцене Stage 2 — там он стоит в T-позе.
/// Переносим НАПРАВЛЕНИЯ сегментов (нормированные), поэтому разница
/// масштабов между GLB и нашей моделью не мешает.
///
/// Результат — клип-поза LOOSE_Pose для слоя поверх Humanoid.
/// </summary>
public static class LooseFromStage2
{
    const string ScenePath = "Assets/Scenes/Stage02_TposeCompare.unity";
    const string ModelFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string ClipOut = "Assets/Roxy/Animations/LOOSE_Pose.anim";
    const string MaskOut = "Assets/Roxy/LOOSE_Mask.mask";

    [MenuItem("Roxy/Перенести хвост и волосы из Stage 2")]
    public static void Run()
    {
        // ---- эталон из Stage 2 ----
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var glbRoot = GameObject.Find("GLB_Body");
        if (glbRoot == null) { Debug.LogError("[S2Loose] нет GLB_Body"); return; }

        var glbMap = Index(glbRoot);
        Debug.Log($"[S2Loose] GLB_Body: трансформов {glbMap.Count}");

        // ---- наша модель ----
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        var mdl = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        mdl.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var mdlMap = Index(mdl);

        try
        {
            // ---- пары свободных костей ----
            var loose = mdlMap.Keys.Where(IsLoose).Where(n => glbMap.ContainsKey(n)).ToList();
            // порядок: от корня к кончику
            loose = loose.OrderBy(n => Depth(mdlMap[n])).ToList();
            Debug.Log($"[S2Loose] пар для переноса: {loose.Count}");

            if (loose.Count == 0) { Debug.LogError("[S2Loose] нет пар"); return; }

            // ---- прицеливаем по направлению к дочерней кости ----
            int aimed = 0, noChild = 0;
            foreach (var n in loose)
            {
                Transform m = mdlMap[n], g = glbMap[n];

                // дочерняя кость внутри набора (для направления сегмента)
                Transform mChild = null, gChild = null;
                foreach (var c in loose)
                {
                    if (mChild == null && mdlMap[c].parent == m) mChild = mdlMap[c];
                    if (gChild == null && glbMap[c].parent == g) gChild = glbMap[c];
                }

                if (mChild == null || gChild == null) { noChild++; continue; }

                Vector3 dirG = (gChild.position - g.position).normalized;
                Vector3 dirM = (mChild.position - m.position).normalized;
                if (dirG.sqrMagnitude < 1e-8f || dirM.sqrMagnitude < 1e-8f) { noChild++; continue; }

                Quaternion fix = Quaternion.FromToRotation(dirM, dirG);
                m.rotation = fix * m.rotation;
                Physics.SyncTransforms();
                aimed++;
            }
            Debug.Log($"[S2Loose] прицелено: {aimed}, без дочерней: {noChild}");

            // ---- записываем локальные повороты ----
            var result = new Dictionary<Transform, Quaternion>();
            foreach (var n in loose) result[mdlMap[n]] = mdlMap[n].localRotation;

            // ---- замер остаточного расхождения ----
            var sb = new StringBuilder();
            sb.AppendLine("=== ПОСЛЕ ПЕРЕНОСА: направление сегментов ===");
            sb.AppendLine($"{"кость",-32} {"угол°",8}  вывод");
            int ok = 0, bad = 0;
            foreach (var n in loose)
            {
                Transform m = mdlMap[n], g = glbMap[n];
                Transform mChild = null, gChild = null;
                foreach (var c in loose)
                {
                    if (mChild == null && mdlMap[c].parent == m) mChild = mdlMap[c];
                    if (gChild == null && glbMap[c].parent == g) gChild = glbMap[c];
                }
                if (mChild == null || gChild == null) continue;

                float ang = Vector3.Angle(gChild.position - g.position,
                                          mChild.position - m.position);
                if (ang < 10f) ok++; else bad++;
                sb.AppendLine($"{n,-32} {ang,7:F1}  {(ang < 10f ? "OK" : "*** КРИВО ***")}");
            }
            sb.AppendLine($"ИТОГО: OK={ok}, КРИВО={bad}");
            Debug.Log(sb.ToString());

            // ---- клип ----
            var clip = new AnimationClip { name = "LOOSE_Pose", frameRate = 30 };
            foreach (var kv in result)
            {
                string path = AnimationUtility.CalculateTransformPath(kv.Key, mdl.transform);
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

            // ---- маска ----
            var paths = result.Keys
                .Select(t => AnimationUtility.CalculateTransformPath(t, mdl.transform))
                .Distinct().ToList();

            var mask = new AvatarMask { name = "LOOSE_Mask" };
            mask.transformCount = paths.Count;
            for (int i = 0; i < paths.Count; i++)
            {
                mask.SetTransformPath(i, paths[i]);
                mask.SetTransformActive(i, true);
            }
            AssetDatabase.DeleteAsset(MaskOut);
            AssetDatabase.CreateAsset(mask, MaskOut);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[S2Loose] готово: клип + маска, путей={paths.Count}");
        }
        finally
        {
            Object.DestroyImmediate(mdl);
        }
    }

    static bool IsLoose(string n)
    {
        string s = n.ToLowerInvariant();
        return s.Contains("tail") || s.Contains("hair");
    }

    static int Depth(Transform t)
    {
        int d = 0;
        while (t.parent != null) { t = t.parent; d++; }
        return d;
    }

    static Dictionary<string, Transform> Index(GameObject g)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in g.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }
}
