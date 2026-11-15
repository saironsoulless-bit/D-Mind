using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

public class ShowImport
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
        if (prefab == null) { Debug.Log("Show: нет префаба"); EditorApplication.Exit(1); return; }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        root.name = "Roxanne_Imported";

        // удалить ТОЛЬКО кейтар (MAT_Keytar_0)
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string mn = smr.sharedMesh != null ? smr.sharedMesh.name : "";
            if (mn.Contains("Keytar"))
            {
                Debug.Log($"Show: удаляю кейтар [{smr.gameObject.name}] mesh={mn}");
                Object.DestroyImmediate(smr.gameObject);
            }
        }

        var after = root.GetComponentsInChildren<Transform>(true).Length;
        Debug.Log($"Show: осталось узлов={after}");

        var cam = new GameObject("MainCamera"); cam.tag = "MainCamera";
        cam.AddComponent<Camera>(); cam.AddComponent<AudioListener>();
        cam.transform.position = new Vector3(2.5f, 1.8f, 2.5f);
        cam.transform.LookAt(new Vector3(0f, 1.1f, 0f));
        new GameObject("Sun").AddComponent<Light>().type = LightType.Directional;
        GameObject.CreatePrimitive(PrimitiveType.Plane).name = "Floor";

        EditorSceneManager.SaveScene(scene, "Assets/Roxy/GltfScene.unity");
        Debug.Log("Show: сцена сохранена");
        EditorApplication.Exit(0);
    }
}