using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Диагностика сэмплирования клипов: проверяет, реально ли клип
/// меняет позу рига, и какие пути биндингов он ожидает.
/// </summary>
public static class ClipProbe
{
    public static void Probe(GameObject rig, AnimationClip clip, string tag)
    {
        if (rig == null || clip == null)
        {
            Debug.Log($"[Probe:{tag}] rig или clip == null");
            return;
        }

        // снимок до
        var before = new Dictionary<Transform, Quaternion>();
        foreach (var t in rig.GetComponentsInChildren<Transform>())
            before[t] = t.localRotation;

        clip.SampleAnimation(rig, 0f);
        int changedAt0 = CountChanged(before);

        clip.SampleAnimation(rig, clip.length * 0.5f);
        int changedMid = CountChanged(before);

        Debug.Log($"[Probe:{tag}] clip='{clip.name}' len={clip.length:F2}s " +
                  $"legacy={clip.legacy} humanMotion={clip.humanMotion} " +
                  $"изменено костей: t=0 -> {changedAt0}, t=mid -> {changedMid} " +
                  $"всего костей {before.Count}");

        // первые 5 путей биндингов
        var bindings = AnimationUtility_GetCurveBindings(clip);
        if (bindings != null && bindings.Count > 0)
        {
            Debug.Log($"[Probe:{tag}] кривых: {bindings.Count}");
            for (int i = 0; i < Mathf.Min(6, bindings.Count); i++)
            {
                var b = bindings[i];
                bool found = rig.transform.Find(b.path) != null;
                Debug.Log($"[Probe:{tag}]   path='{b.path}' prop={b.propertyName} найдено={found}");
            }
        }
        else
        {
            Debug.LogWarning($"[Probe:{tag}] кривых не найдено (нет AnimationUtility в runtime?)");
        }
    }

    // В runtime AnimationUtility недоступен; вытаскиваем через рефлексию, если есть
    static List<EditorCurveBindingLite> AnimationUtility_GetCurveBindings(AnimationClip clip)
    {
        var result = new List<EditorCurveBindingLite>();
#if UNITY_EDITOR
        foreach (var b in UnityEditor.AnimationUtility.GetCurveBindings(clip))
            result.Add(new EditorCurveBindingLite { path = b.path, propertyName = b.propertyName });
#else
        // В билде недоступно — вернём пусто, но счётчик изменённых костей уже информативен
#endif
        return result;
    }

    struct EditorCurveBindingLite
    {
        public string path;
        public string propertyName;
    }

    static int CountChanged(Dictionary<Transform, Quaternion> before)
    {
        int n = 0;
        foreach (var kv in before)
        {
            if (kv.Key == null) continue;
            if (Quaternion.Angle(kv.Value, kv.Key.localRotation) > 0.5f) n++;
        }
        return n;
    }
}
