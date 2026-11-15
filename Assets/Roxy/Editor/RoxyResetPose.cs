// RoxyResetPose.cs (Editor) — сброс корня в ноль и проверка позы.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyResetPose
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");
        if (root == null) { Debug.Log("RP: нет корня"); EditorApplication.Exit(1); return; }

        var rootAB = root.GetComponent<ArticulationBody>();
        var head = GameObject.Find("Head_jnt_06");
        var toeL = GameObject.Find("L_Toe_jnt_057");

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;

        Debug.Log($"RP: ДО  корень={root.transform.position} rot={root.transform.rotation.eulerAngles}");
        Debug.Log($"RP: ДО  голова={head.transform.position} стопа={toeL.transform.position}");

        // корень в (0, 1.2, 0), поворот identity
        rootAB.TeleportRoot(new Vector3(0f, 1.2f, 0f), Quaternion.identity);
        Physics.SyncTransforms();
        Physics.Simulate(0.005f);
        Physics.SyncTransforms();

        Debug.Log($"RP: ПОСЛЕ корень={root.transform.position} up={root.transform.up}");
        Debug.Log($"RP: ПОСЛЕ голова={head.transform.position} (Y={head.transform.position.y:F2})");
        Debug.Log($"RP: ПОСЛЕ стопа={toeL.transform.position} (Y={toeL.transform.position.y:F2})");

        // оценить: голова выше стопы?
        float dh = head.transform.position.y - toeL.transform.position.y;
        Debug.Log($"RP: ВЫВОД голова выше стопы на {dh:F2} м → "
                  + $"{(dh > 0.8f ? "СТОИТ ВЕРТИКАЛЬНО ✓" : (dh < 0f ? "ПЕРЕВЁРНУТА !" : "ЛЕЖИТ !"))}");

        // попробовать поворот на 90° вокруг X (частая беда Z-up→Y-up)
        foreach (var q in new[] {
            Quaternion.Euler(-90f, 0f, 0f),
            Quaternion.Euler(90f, 0f, 0f),
            Quaternion.Euler(0f, 0f, 180f) })
        {
            rootAB.TeleportRoot(new Vector3(0f, 1.2f, 0f), q);
            Physics.SyncTransforms();
            Physics.Simulate(0.005f);
            Physics.SyncTransforms();
            float d = head.transform.position.y - toeL.transform.position.y;
            Debug.Log($"RP: поворот {q.eulerAngles} → голова-стопа={d:F2} м "
                      + $"{(d > 0.8f ? "✓ ВЕРТИКАЛЬНО" : "")} головаY={head.transform.position.y:F2}");
        }

        EditorApplication.Exit(0);
    }
}