using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Применяет корректные настройки проекта перед сборкой плеера.
/// </summary>
public class RoxyBuildPreprocessor : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        // Физика: стабильное поведение рэгдолла
        Physics.bounceThreshold = 1f;
        Physics.defaultSolverIterations = 6;
        Physics.defaultSolverVelocityIterations = 1;
        Physics.defaultContactOffset = 0.01f;
        Physics.sleepThreshold = 0.005f;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // Окно плеера
        PlayerSettings.productName = "Roxy Simulation";
        PlayerSettings.companyName = "SAIRON";
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.defaultIsNativeResolution = false;

        Debug.Log("[RoxyBuildPreprocessor] настройки проекта применены");
    }
}
