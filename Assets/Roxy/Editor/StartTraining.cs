// StartTraining.cs (Editor) — входит в Play Mode и держит редактор живым,
// чтобы mlagents-learn мог подключиться по gRPC (порт 5004).
// Запуск: Unity -batchmode -nographics -projectPath ... -executeMethod StartTraining.Run
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class StartTraining
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);

        // КРИТИЧНО: в batchmode окно не в фокусе, и при runInBackground=false
        // Unity приостанавливает игровой цикл → Academy не отвечает тренеру.
        Application.runInBackground = true;

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.005f;
        Physics.IgnoreLayerCollision(8, 8, true);

        Debug.Log("StartTraining: вхожу в Play Mode, ждём тренер на :5004");
        EditorApplication.EnterPlaymode();
    }
}