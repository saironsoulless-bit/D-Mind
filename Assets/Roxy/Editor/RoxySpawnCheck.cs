// RoxySpawnCheck.cs (Editor) — реальная высота корня и коллайдеров в сцене.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxySpawnCheck
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");
        if (root == null) { Debug.Log("SC: нет Root_jnt_02"); EditorApplication.Exit(1); return; }

        var rootAB = root.GetComponent<ArticulationBody>();
        Debug.Log($"SC: корень pos={root.transform.position} (Y={root.transform.position.y:F3}) "
                  + $"immovable={rootAB.immovable} dofCount={rootAB.dofCount}");

        // все коллайдеры с их высотой
        int n = 0;
        float lowest = float.MaxValue;
        foreach (var c in root.GetComponentsInChildren<Collider>())
        {
            if (c == null) continue;
            Debug.Log($"SC:   {c.name} center={c.bounds.center} min.y={c.bounds.min.y:F3} size={c.bounds.size}");
            if (c.bounds.min.y < lowest) lowest = c.bounds.min.y;
            n++;
        }
        Debug.Log($"SC: коллайдеров={n} самый низкий min.y={lowest:F3}");

        // floor
        var floor = GameObject.Find("Floor");
        Debug.Log($"SC: пол={floor != null} pos={floor?.transform.position}");

        // ставим корень так, чтобы самый низкий коллайдер был на 0.02
        if (n > 0)
        {
            float delta = lowest - 0.02f;
            Debug.Log($"SC: нужно опустить корень на {delta:F3} м");
            root.transform.position -= new Vector3(0f, delta, 0f);
            Debug.Log($"SC: новая позиция корня = {root.transform.position}");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, "Assets/Roxy/RoxyScene.unity");
        Debug.Log("SC: сцена сохранена");
        EditorApplication.Exit(0);
    }
}