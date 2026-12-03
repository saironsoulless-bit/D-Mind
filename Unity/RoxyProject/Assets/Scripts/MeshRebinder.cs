using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Надевает игровой меш (с его UV и текстурами) на мастер-скелет FBX.
///
/// Зачем: у FBX-меша вообще нет текстур, а UV не совпадают с игровыми,
/// поэтому наложить игровые текстуры на FBX-меш нельзя — получается мусор.
///
/// Решение: берём меш из GLB (у него правильные UV и текстуры) и
/// ПЕРЕПРИВЯЗЫВАЕМ его к костям FBX-скелета. Скелет остаётся эталонным
/// (людским), а визуал — текстурным игровым.
///
/// Требует, чтобы BonePorter уже перенёс все кости GLB на FBX.
/// </summary>
public class MeshRebinder : MonoBehaviour
{
    [Header("Мастер-скелет (FBX)")]
    public GameObject masterRig;

    [Header("Источник меша (GLB)")]
    public GameObject sourceRig;

    [Tooltip("Скрыть оригинальный меш FBX (у него нет текстур)")]
    public bool hideOriginalFbxMesh = true;

    [Header("Результат")]
    public int reboundMeshes;
    public int mappedBones;
    public int unmappedBones;
    public readonly List<string> log = new List<string>();

    public void Rebind()
    {
        reboundMeshes = 0; mappedBones = 0; unmappedBones = 0; log.Clear();

        if (masterRig == null || sourceRig == null)
        {
            Debug.LogError("[MeshRebinder] нужны masterRig и sourceRig");
            return;
        }

        // индекс костей мастера
        var masterIndex = new Dictionary<string, Transform>();
        foreach (var t in masterRig.GetComponentsInChildren<Transform>())
            if (!masterIndex.ContainsKey(t.name)) masterIndex[t.name] = t;

        // GLB-кость -> FBX-кость (обратный маппинг + одноимённые портированные)
        var glbToFbx = new Dictionary<string, string>();
        foreach (var kv in RoxyBoneMap.FbxToGlb)
            glbToFbx[kv.Value] = kv.Key;
        foreach (var kv in RoxyBoneMap.GlbExtraBones)
            glbToFbx[kv.Key] = kv.Key;

        if (hideOriginalFbxMesh)
        {
            foreach (var r in masterRig.GetComponentsInChildren<Renderer>())
            {
                if (r.gameObject.name == "__GAME_MESH__") continue;
                r.enabled = false;
            }
        }

        // создаём контейнер для новых мешей
        var holder = new GameObject("__GAME_MESH__");
        holder.transform.SetParent(masterRig.transform, false);
        holder.transform.localPosition = Vector3.zero;
        holder.transform.localRotation = Quaternion.identity;
        holder.transform.localScale = Vector3.one;

        var srcSkins = sourceRig.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (var srcSkin in srcSkins)
        {
            if (srcSkin.sharedMesh == null) continue;

            var go = new GameObject("MESH_" + srcSkin.name);
            go.transform.SetParent(holder.transform, false);
            go.transform.position = srcSkin.transform.position;
            go.transform.rotation = srcSkin.transform.rotation;
            go.transform.localScale = Vector3.one;

            var dstSkin = go.AddComponent<SkinnedMeshRenderer>();
            dstSkin.sharedMesh = srcSkin.sharedMesh;
            dstSkin.sharedMaterials = srcSkin.sharedMaterials;
            dstSkin.rootBone = ResolveRoot(srcSkin.rootBone, masterIndex, glbToFbx);
            dstSkin.updateWhenOffscreen = true;
            dstSkin.quality = SkinQuality.Bone4;

            // новые кости
            var srcBones = srcSkin.bones;
            var newBones = new Transform[srcBones.Length];
            int mapped = 0, unmapped = 0;

            for (int i = 0; i < srcBones.Length; i++)
            {
                var sb = srcBones[i];
                if (sb == null) { newBones[i] = null; continue; }

                if (glbToFbx.TryGetValue(sb.name, out var fbxName) &&
                    masterIndex.TryGetValue(fbxName, out var fbxBone))
                {
                    newBones[i] = fbxBone;
                    mapped++;
                }
                else
                {
                    newBones[i] = null;
                    unmapped++;
                    if (log.Count < 20) log.Add($"нет пары: {sb.name}");
                }
            }

            // bind-pose: считаем в текущей (rest) позе мастера
            var bindposes = new Matrix4x4[newBones.Length];
            for (int i = 0; i < newBones.Length; i++)
            {
                if (newBones[i] == null) { bindposes[i] = Matrix4x4.identity; continue; }
                bindposes[i] = newBones[i].worldToLocalMatrix * go.transform.localToWorldMatrix;
            }

            var meshCopy = Object.Instantiate(srcSkin.sharedMesh);
            meshCopy.name = srcSkin.sharedMesh.name + "_rebound";
            meshCopy.bindposes = bindposes;

            dstSkin.sharedMesh = meshCopy;
            dstSkin.bones = newBones;

            reboundMeshes++;
            mappedBones += mapped;
            unmappedBones += unmapped;
            log.Add($"'{srcSkin.name}': костей {srcBones.Length}, сопоставлено {mapped}, без пары {unmapped}");
        }

        Debug.Log($"[MeshRebinder] мешей: {reboundMeshes}, костей сопоставлено: {mappedBones}, " +
                  $"без пары: {unmappedBones}");
        foreach (var l in log) Debug.Log("    " + l);
    }

    Transform ResolveRoot(Transform srcRoot, Dictionary<string, Transform> masterIndex,
                          Dictionary<string, string> map)
    {
        if (srcRoot == null) return masterRig.transform;
        if (map.TryGetValue(srcRoot.name, out var n) && masterIndex.TryGetValue(n, out var t))
            return t;
        return masterRig.transform;
    }
}
