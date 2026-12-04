using System.Linq;
using UnityEditor;
using UnityEngine;
public static class M2Diag {
    public static void Run() {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Model/Roxy_Master2.fbx");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(p);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Debug.Log($"[M2D] root scale={go.transform.localScale}");
        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) {
            var b = smr.bounds;
            Debug.Log($"  SMR {smr.name}: bounds size={b.size} center={b.center} " +
                      $"rootBone={(smr.rootBone!=null?smr.rootBone.name:"null")}");
        }
        var hips = go.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="Hips");
        if (hips!=null) Debug.Log($"  Hips world={hips.position} lossy={hips.lossyScale}");
        Object.DestroyImmediate(go);
    }
}
