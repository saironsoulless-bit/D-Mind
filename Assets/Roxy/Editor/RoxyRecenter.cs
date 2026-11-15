// RoxyRecenter.cs (Editor) — переносит ВСЮ артикуляцию в ноль и на пол.
//
// Причина бага: модель из glTF лежит не в нуле (49, 15.9, 12.9). TeleportRoot
// двигает только корень, а articulation с matchAnchors пересчитывает мировые
// позиции и возвращает тело назад. Нужно сначала сдвинуть transform ВСЕЙ
// иерархии, потом синхронизировать.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyRecenter
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;
        Physics.SyncTransforms();

        var root = GameObject.Find("Root_jnt_02");
        if (root == null) { Debug.Log("RC2: нет корня"); EditorApplication.Exit(1); return; }

        Vector3 before = root.transform.position;
        Debug.Log($"RC2: ДО корень={before}");

        // СДВИГАЕМ ВСЮ ИЕРАРХИЮ: смещение = -X, -Z и вниз по Y до пола
        float lowest = float.MaxValue;
        foreach (var c in root.GetComponentsInChildren<Collider>())
        {
            if (c == null || !c.enabled) continue;
            float y = c.bounds.min.y;
            if (float.IsNaN(y) || float.IsInfinity(y)) continue;
            if (y < lowest) lowest = y;
        }
        Debug.Log($"RC2: низ коллайдеров={lowest:F3}");

        Vector3 shift = new Vector3(-before.x, -before.y - (lowest - before.y) + 0.02f, -before.z);
        // проще: хотим корень в (0, 0.02+высота_низа_отн_корня, 0)
        float relLow = lowest - before.y;
        Vector3 target = new Vector3(0f, -relLow + 0.02f, 0f);
        Vector3 delta = target - before;
        Debug.Log($"RC2: сдвиг={delta}");

        // сдвигаем КОРЕНЬ иерархии (родителя Root_jnt_02), чтобы вся цепочка поехала
        var top = root.transform;
        while (top.parent != null) top = top.parent;
        top.position += delta;

        Physics.SyncTransforms();
        Physics.Simulate(0.005f);
        Physics.SyncTransforms();

        Debug.Log($"RC2: ПОСЛЕ корень={root.transform.position} " +
                  $"низ={(GetLowest(root) ):F3} головаY={GameObject.Find("Head_jnt_06")?.transform.position.y:F2}");

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), "Assets/Roxy/RagdollScene.unity");
        Debug.Log("RC2: сцена сохранена");
        EditorApplication.Exit(0);
    }

    static float GetLowest(GameObject root)
    {
        float lowest = float.MaxValue;
        foreach (var c in root.GetComponentsInChildren<Collider>())
        {
            if (c == null || !c.enabled) continue;
            float y = c.bounds.min.y;
            if (float.IsNaN(y) || float.IsInfinity(y)) continue;
            if (y < lowest) lowest = y;
        }
        return lowest;
    }
}