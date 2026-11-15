// RoxyAlign.cs (Editor) — ставит тело вертикально в ноль и на пол.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyAlign
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");
        if (root == null) { Debug.Log("Align: нет Root_jnt_02"); EditorApplication.Exit(1); return; }

        var rootAB = root.GetComponent<ArticulationBody>();
        var rootT = root.transform;

        Debug.Log($"Align: до — корень={rootT.position} up={rootT.up}");

        // 1. Определить, вдоль какой МИРОВОЙ оси идёт тело (голова vs стопы).
        var head = GameObject.Find("Head_jnt_06");
        var toeL = GameObject.Find("L_Toe_jnt_057");
        var toeR = GameObject.Find("R_Toe_jnt_061");
        if (head == null || toeL == null) { Debug.Log("Align: нет Head/Toe"); EditorApplication.Exit(1); return; }

        Vector3 footMid = (toeL.transform.position + (toeR != null ? toeR.transform.position : toeL.transform.position)) * 0.5f;
        Vector3 spine = (head.transform.position - footMid);
        Debug.Log($"Align: голова={head.transform.position} стопа={footMid} вектор тело={spine} (длина {spine.magnitude:F2})");

        // 2. Повернуть тело так, чтобы этот вектор смотрел в МИРОВОЙ +Y
        Quaternion fix = Quaternion.FromToRotation(spine.normalized, Vector3.up);
        Quaternion newRot = fix * rootT.rotation;

        Debug.Log($"Align: поворот коррекции={fix.eulerAngles}");

        // 3. Поставить в ноль по XZ и на пол по Y
        Vector3 target = new Vector3(0f, rootT.position.y, 0f);
        if (rootAB != null) rootAB.TeleportRoot(target, newRot);
        else { rootT.position = target; rootT.rotation = newRot; }
        Physics.SyncTransforms();

        // прогнать один шаг, чтобы bounds обновились
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;
        Physics.Simulate(0.005f);
        Physics.SyncTransforms();

        // 4. Опустить на пол: самый низкий коллайдер → y=0.02
        for (int it = 0; it < 6; it++)
        {
            float lowest = float.MaxValue;
            foreach (var c in root.GetComponentsInChildren<Collider>())
                if (c != null && c.bounds.min.y < lowest) lowest = c.bounds.min.y;
            if (lowest == float.MaxValue) break;
            float d = lowest - 0.02f;
            if (Mathf.Abs(d) < 0.005f) break;
            Vector3 p = rootT.position - new Vector3(0f, d, 0f);
            if (rootAB != null) rootAB.TeleportRoot(p, rootT.rotation); else rootT.position = p;
            Physics.SyncTransforms();
        }

        // 5. обнулить скорости
        foreach (var b in root.GetComponentsInChildren<ArticulationBody>())
        {
            b.linearVelocity = Vector3.zero;
            b.angularVelocity = Vector3.zero;
        }

        // после проверки — вернуть гравитацию
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.simulationMode = SimulationMode.FixedUpdate;

        Debug.Log($"Align: после — корень={rootT.position} up={rootT.up} "
                  + $"головаY={head.transform.position.y:F3} стопаY={toeL.transform.position.y:F3}");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, "Assets/Roxy/RoxyScene.unity");
        Debug.Log("Align: сцена сохранена");
        EditorApplication.Exit(0);
    }
}