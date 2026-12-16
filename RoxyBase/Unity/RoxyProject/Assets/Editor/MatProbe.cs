using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
public static class MatProbe {
    [MenuItem("Roxy/Материалы FBX")]
    public static void Run() {
        var sb = new StringBuilder();
        foreach (var path in new[]{
            "Assets/Roxy/Model/T-Pose.fbx",
            "Assets/Roxy/Model/Roxy_Game_Textured.fbx"}) {
            sb.AppendLine("=== " + path);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                sb.AppendLine("  SMR: " + smr.name + " submeshes=" + smr.sharedMaterials.Length);
                foreach (var m in smr.sharedMaterials) {
                    sb.AppendLine("    mat: " + (m != null ? m.name : "NULL"));
                    if (m != null && m.mainTexture != null)
                        sb.AppendLine("       tex: " + m.mainTexture.name);
                }
            }
            Object.DestroyImmediate(go);
        }
        Debug.Log(sb.ToString());
    }
}
