using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ретаргет анимаций между двумя разными скелетами Roxy.
///
/// Переносит ТОЛЬКО вращения (позиции не трогаются) — корректно работает
/// при разных пропорциях и разной rest-позе.
///
/// Формула на каждую кость (в системе координат арматуры):
///   delta      = (root^-1 · src.rotation) · restArm_src^-1
///   target.wrld= root_tgt · delta · restArm_tgt
///
/// Кости, отсутствующие в маппинге (глаза-цепочки, jiggle, IK, хвост),
/// остаются в своей rest-позе — то есть сохраняются и не ломаются.
/// </summary>
public class RetargetAnimator : MonoBehaviour
{
    [Header("Источник (риг, который двигает Animator)")]
    public GameObject sourceRig;

    [Header("Цель (мастер-скелет со всеми игровыми костями)")]
    public GameObject targetRig;

    [Header("Настройки")]
    [Tooltip("Переносить поворот таза")]
    public bool transferRoot = true;
    public bool enabledRetarget = true;

    RigRest srcRest;
    RigRest tgtRest;

    readonly List<BonePair> pairs = new List<BonePair>();
    readonly Dictionary<string, Transform> tgtBones = new Dictionary<string, Transform>();
    bool ready;

    public int PairCount => pairs.Count;

    public void Build()
    {
        ready = false;
        pairs.Clear();
        tgtBones.Clear();

        if (sourceRig == null || targetRig == null)
        {
            Debug.LogError("[Retarget] не заданы sourceRig/targetRig");
            return;
        }

        srcRest = RigRest.Capture(sourceRig);
        tgtRest = RigRest.Capture(targetRig);

        foreach (var kv in RoxyBoneMap.FbxToGlb)
        {
            if (!srcRest.bones.ContainsKey(kv.Key)) continue;
            if (!tgtRest.bones.ContainsKey(kv.Value)) continue;
            pairs.Add(new BonePair { source = kv.Key, target = kv.Value });
            tgtBones[kv.Value] = tgtRest.bones[kv.Value];
        }

        ready = true;
        Debug.Log($"[Retarget] пар: {pairs.Count}  источник={srcRest.bones.Count}  цель={tgtRest.bones.Count}");
    }

    public bool IsReady => ready;

    void LateUpdate()
    {
        if (!ready || !enabledRetarget) return;

        Quaternion srcRoot = srcRest.rootRot;
        Quaternion tgtRoot = tgtRest.rootRot;
        Quaternion invSrcRoot = Quaternion.Inverse(srcRoot);

        int applied = 0;
        foreach (var p in pairs)
        {
            if (!transferRoot && p.target.StartsWith("Root_jnt")) continue;

            Transform sb = srcRest.bones[p.source];
            if (sb == null) continue;
            Transform tb = tgtBones[p.target];
            if (tb == null) continue;

            Quaternion sArm = invSrcRoot * sb.rotation;
            Quaternion delta = sArm * Quaternion.Inverse(srcRest.restArm[p.source]);

            Quaternion tRestWorld = tgtRoot * tgtRest.restArm[p.target];
            tb.rotation = delta * tRestWorld;
            applied++;
        }

        _lastApplied = applied;
    }

    int _lastApplied;
    public int LastApplied => _lastApplied;

    public void ResetToRest()
    {
        if (tgtRest == null) return;
        foreach (var kv in tgtRest.bones)
            if (kv.Value != null) kv.Value.localRotation = tgtRest.restLocal[kv.Key];
    }

    public List<string> VerifyGameOnlyBones()
    {
        var missing = new List<string>();
        foreach (var n in RoxyBoneMap.GameOnlyBones)
            if (tgtRest == null || !tgtRest.bones.ContainsKey(n))
                missing.Add(n);
        return missing;
    }

    /// <summary>Насколько сильно разошлись кости источника от rest (0..1).</summary>
    public float SourceMotionAmount()
    {
        if (srcRest == null) return 0f;
        float maxAngle = 0f;
        foreach (var p in pairs)
        {
            Transform sb = srcRest.bones[p.source];
            if (sb == null) continue;
            float a = Quaternion.Angle(srcRest.restLocal[p.source], sb.localRotation);
            if (a > maxAngle) maxAngle = a;
        }
        return maxAngle;
    }
}
