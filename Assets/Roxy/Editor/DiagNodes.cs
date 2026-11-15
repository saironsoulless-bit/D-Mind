// DiagNodes.cs (Editor) — вывести ВСЕ имена узлов в иерархии .glb
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

public class DiagNodes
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

        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            Debug.Log($"Diag: [{t.childCount} детей] {t.name}");

        EditorApplication.Exit(0);
    }
}