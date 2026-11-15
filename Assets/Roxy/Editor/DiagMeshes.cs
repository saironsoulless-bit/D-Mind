// DiagMeshes.cs (Editor) — имена всех мешей в импорте
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

public class DiagMeshes
{
    public static void Run()
    {
        var assets = AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/Roxy" });
        GameObject prefab = null;
        foreach (var g in assets)
        {
            var path = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileName(path).Contains("Roxanne"))
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        if (prefab == null) { Debug.Log("Diag: нет префаба"); EditorApplication.Exit(1); return; }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);

        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string rootBone = smr.rootBone != null ? smr.rootBone.name : "null";
            string meshName = smr.sharedMesh != null ? smr.sharedMesh.name : "null";
            int verts = smr.sharedMesh != null ? smr.sharedMesh.vertexCount : 0;
            int bones = smr.bones != null ? smr.bones.Length : 0;
            Debug.Log($"DiagMesh: [{smr.gameObject.name}] mesh=\"{meshName}\" verts={verts} bones={bones} rootBone={rootBone}");
        }

        // так же для обычных MeshRenderer
        foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = mr.GetComponent<MeshFilter>();
            string meshName = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "null";
            Debug.Log($"DiagMesh: (MR) [{mr.gameObject.name}] mesh=\"{meshName}\"");
        }

        EditorApplication.Exit(0);
    }
}