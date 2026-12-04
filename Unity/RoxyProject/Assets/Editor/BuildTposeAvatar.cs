using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// СТРОИТ HUMANOID-АВАТАР ИЗ НАСТОЯЩЕЙ T-ПОЗЫ.
///
/// Проблема: rest-поза модели в GLB — это ZeroPos (присед, руки вверх).
/// Unity строит аватар по bind-позе, поэтому мышечный ретаргет работает
/// от кривой T-позы: клипы дают статику и выворачивают доп. кости.
///
/// Решение: выставляем скелет в T вручную (по направлениям костей из
/// T-Pose.fbx, скрутка сохраняется), затем AvatarBuilder.BuildHumanAvatar.
/// </summary>
public static class BuildTposeAvatar
{
    const string ModelFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string RefFbx = "Assets/Roxy/Model/T-Pose.fbx";
    const string AvatarPath = "Assets/Roxy/Roxy_TPose_Avatar.asset";

    [MenuItem("Roxy/Собрать аватар из T-позы")]
    public static void Run()
    {
        var modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        var refPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RefFbx);
        if (modelPrefab == null || refPrefab == null) { Debug.LogError("нет префабов"); return; }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
        var refGo = (GameObject)PrefabUtility.InstantiatePrefab(refPrefab);

        try
        {
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            refGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var modelMap = Index(go);
            var refMap = Index(refGo);

            // ---- 1. выставляем скелет модели в T ----
            // направление берём у эталона, скрутку не трогаем
            var pairs = new List<(Transform t, Transform r, int depth)>();
            foreach (var kv in RoxyBoneMap.FbxToGlb)
            {
                if (!refMap.TryGetValue(kv.Key, out var r)) continue;
                if (!modelMap.TryGetValue(kv.Value, out var t)) continue;
                pairs.Add((t, r, Depth(t)));
            }
            pairs = pairs.OrderBy(p => p.depth).ToList();

            int done = 0, skipped = 0;
            foreach (var (t, r, _) in pairs)
            {
                // дочерняя кость в модели и в эталоне
                Transform tChild = null, rChild = null;
                foreach (var p in pairs)
                    if (p.t.parent == t) { tChild = p.t; break; }
                foreach (var p in pairs)
                    if (p.r.parent == r) { rChild = p.r; break; }

                if (tChild == null || rChild == null) { skipped++; continue; }

                Vector3 srcDir = rChild.position - r.position;
                Vector3 tgtDir = tChild.position - t.position;
                if (srcDir.sqrMagnitude < 1e-9f || tgtDir.sqrMagnitude < 1e-9f) { skipped++; continue; }

                Quaternion align = Quaternion.FromToRotation(tgtDir.normalized, srcDir.normalized);
                t.rotation = align * t.rotation;
                done++;
            }
            Physics.SyncTransforms();
            Debug.Log($"[Avatar] выровнено костей: {done}, пропущено: {skipped}");

            // ---- 2. берём маппинг человека из текущего аватара ----
            var oldAvatar = AssetDatabase.LoadAllAssetsAtPath(ModelFbx).OfType<Avatar>().FirstOrDefault();
            if (oldAvatar == null || !oldAvatar.isHuman)
            {
                Debug.LogError("[Avatar] нет исходного Humanoid-маппинга");
                return;
            }

            var hd = oldAvatar.humanDescription;

            // ---- 3. скелет из ВЫСТАВЛЕННОЙ позы ----
            var all = go.GetComponentsInChildren<Transform>();
            var skeleton = new List<SkeletonBone>();
            foreach (var t in all)
            {
                skeleton.Add(new SkeletonBone
                {
                    name = t.name,
                    position = t.localPosition,
                    rotation = t.localRotation,
                    scale = t.localScale,
                });
            }
            hd.skeleton = skeleton.ToArray();

            Debug.Log($"[Avatar] human-костей={hd.human.Length}, " +
                      $"скелет={hd.skeleton.Length}");

            // ---- 4. строим аватар ----
            var avatar = AvatarBuilder.BuildHumanAvatar(go, hd);
            if (avatar == null) { Debug.LogError("[Avatar] BuildHumanAvatar вернул null"); return; }

            Debug.Log($"[Avatar] результат: valid={avatar.isValid} human={avatar.isHuman}");

            if (!avatar.isValid)
            {
                Debug.LogError("[Avatar] аватар невалиден");
                Object.DestroyImmediate(avatar);
                return;
            }

            avatar.name = "Roxy_TPose_Avatar";
            AssetDatabase.DeleteAsset(AvatarPath);
            AssetDatabase.CreateAsset(avatar, AvatarPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Avatar] сохранён: {AvatarPath}");
        }
        finally
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(refGo);
        }
    }

    static Dictionary<string, Transform> Index(GameObject g)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in g.GetComponentsInChildren<Transform>())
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
