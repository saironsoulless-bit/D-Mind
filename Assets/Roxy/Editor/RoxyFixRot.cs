// RoxyFixRot.cs (Editor) — применяет поворот к КАЖДОЙ кости (не только к корню).
// Причина: TeleportRoot меняет только корень, а локальные повороты детей
// остаются прежними, поэтому тело остаётся лежать. Нужно повернуть всю
// артикуляцию: вращать КАЖДУЮ кость вокруг корня.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyFixRot
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");
        if (root == null) { Debug.Log("FR: нет корня"); EditorApplication.Exit(1); return; }

        var head = GameObject.Find("Head_jnt_06");
        var toeL = GameObject.Find("L_Toe_jnt_057");
        var toeR = GameObject.Find("R_Toe_jnt_061");
        if (head == null || toeL == null) { Debug.Log("FR: нет Head/Toe"); EditorApplication.Exit(1); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;
        Physics.Simulate(0.005f);
        Physics.SyncTransforms();

        Vector3 footMid = (toeL.transform.position + (toeR != null ? toeR.transform.position : toeL.transform.position)) * 0.5f;
        Vector3 spine = head.transform.position - footMid;
        Debug.Log($"FR: spine={spine} (|{spine.magnitude:F2}|) головаY={head.transform.position.y:F3} стопаY={footMid.y:F3}");

        // целевой поворот: спина должна смотреть в +Y
        Quaternion fix = Quaternion.FromToRotation(spine.normalized, Vector3.up);
        Debug.Log($"FR: fix={fix.eulerAngles}");

        // ПОВОРОЧАЕМ ВСЮ АРТИКУЛЯЦИЮ: применяем fix к каждой кости вокруг корня
        var rootAB = root.GetComponent<ArticulationBody>();
        Vector3 pivot = root.transform.position;

        foreach (var b in root.GetComponentsInChildren<ArticulationBody>())
        {
            var t = b.transform;
            // новая позиция = поворот вектора от пивота
            Vector3 newPos = pivot + fix * (t.position - pivot);
            Quaternion newRot = fix * t.rotation;

            if (b == rootAB)
                b.TeleportRoot(newPos, newRot);
            else
            {
                // для дочерних: задаём целевую позицию/поворот через jointPosition нельзя,
                // поэтому двигаем transform и TeleportRoot на корне после
                t.position = newPos;
                t.rotation = newRot;
            }
        }
        Physics.SyncTransforms();

        // прогнать один шаг и посмотреть
        Physics.Simulate(0.005f);
        Physics.SyncTransforms();

        Debug.Log($"FR: после — корень={root.transform.position} up={root.transform.up} "
                  + $"головаY={head.transform.position.y:F3} стопаY={toeL.transform.position.y:F3} "
                  + $"upY={root.transform.up.y:F3}");

        EditorApplication.Exit(0);
    }
}