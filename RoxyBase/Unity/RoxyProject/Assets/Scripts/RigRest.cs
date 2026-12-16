using System.Collections.Generic;
using UnityEngine;

/// <summary>Пара костей: источник -> цель.</summary>
[System.Serializable]
public class BonePair
{
    public string source;
    public string target;
}

/// <summary>
/// Снимок bind-позы рига: локальные и «арматурные» (root-relative) повороты.
/// Нужен как опорная система для ретаргета.
/// </summary>
public class RigRest
{
    public Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
    public Dictionary<string, Quaternion> restLocal = new Dictionary<string, Quaternion>();
    public Dictionary<string, Quaternion> restArm = new Dictionary<string, Quaternion>();
    public Dictionary<string, Vector3> restPos = new Dictionary<string, Vector3>();

    public Quaternion rootRot;
    public Vector3 rootPos;

    public static RigRest Capture(GameObject root)
    {
        var r = new RigRest();
        if (root == null) return r;

        r.rootRot = root.transform.rotation;
        r.rootPos = root.transform.position;

        foreach (var t in root.GetComponentsInChildren<Transform>())
        {
            if (t == root.transform) continue;
            if (r.bones.ContainsKey(t.name)) continue;

            r.bones[t.name] = t;
            r.restLocal[t.name] = t.localRotation;
            r.restArm[t.name] = Quaternion.Inverse(r.rootRot) * t.rotation;
            r.restPos[t.name] = t.position;
        }
        return r;
    }

    public List<BonePair> IdentityPairs()
    {
        var list = new List<BonePair>(bones.Count);
        foreach (var kv in bones)
            list.Add(new BonePair { source = kv.Key, target = kv.Key });
        return list;
    }
}
