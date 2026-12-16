using System.Linq;
using UnityEditor;
using UnityEngine;
public static class UvProbe {
    public static void Run() {
        foreach (var (path,label) in new[]{
            ("Assets/Roxy/Model/T-Pose.fbx","T-Pose.fbx"),
            ("Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb","GLB")}) {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Debug.Log($"[UV] === {label} ===");
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                var m = smr.sharedMesh;
                if (m == null) continue;
                int sub = smr.sharedMaterials.Length;
                Debug.Log($"[UV] {smr.name}: verts={m.vertexCount} submeshes={m.subMeshCount} " +
                          $"uv0={m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)} " +
                          $"uv1={m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1)} " +
                          $"uv2={m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2)} " +
                          $"uv3={m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord3)}");
                for (int i = 0; i < m.subMeshCount && i < smr.sharedMaterials.Length; i++) {
                    var mat = smr.sharedMaterials[i];
                    Debug.Log($"      sub[{i}] tris={m.GetTriangles(i).Length/3} mat={(mat!=null?mat.name:"NULL")} " +
                              $"tex={(mat!=null&&mat.mainTexture!=null?mat.mainTexture.name:"нет")}");
                }
            }
            Object.DestroyImmediate(go);
        }
    }
}
