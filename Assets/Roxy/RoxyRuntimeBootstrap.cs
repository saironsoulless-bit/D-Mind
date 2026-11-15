// RoxyRuntimeBootstrap.cs — настройки физики при старте плеера.
//
// ДВА РЕЖИМА:
//   TrainingMode = true  → быстро (dt=0.005, без ограничения fps) для ML-обучения.
//   TrainingMode = false → реальное время (dt=0.02, 60 fps) для ПРОСМОТРА:
//                          иначе падение пролетает мгновенно и не видно.
//
// ИСТОРИЯ БАГА: здесь была строка Physics.IgnoreLayerCollision(8, 8, true),
// которая отключала самоколлизию и перебивала настройки сцены.
using UnityEngine;

public static class RoxyRuntimeBootstrap
{
    public static bool TrainingMode = false;   // ПРОСМОТР по умолчанию

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        Application.runInBackground = true;

        if (TrainingMode)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.fixedDeltaTime = 0.005f;
            Time.captureFramerate = 0;
        }
        else
        {
            // реальное время: падение видно глазами
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 60;
            Time.fixedDeltaTime = 0.02f;
            Time.captureFramerate = 0;
        }

        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Physics.simulationMode = SimulationMode.FixedUpdate;

        Debug.Log($"RoxyRuntimeBootstrap: режим={(TrainingMode ? "ОБУЧЕНИЕ" : "ПРОСМОТР")}, " +
                  $"dt={Time.fixedDeltaTime}, fps={(Application.targetFrameRate < 0 ? "макс" : Application.targetFrameRate.ToString())}");
    }
}