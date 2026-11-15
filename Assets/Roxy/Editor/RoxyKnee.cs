// RoxyKnee.cs (Editor) — в какую сторону гнётся колено (знак угла).
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyKnee
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;   // изолируем от гравитации
        Physics.IgnoreLayerCollision(8, 8, true);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.005f;

        foreach (var nm in new[] { "L_Knee_jnt_055", "R_Knee_jnt_059" })
        {
            var go = GameObject.Find(nm);
            if (go == null) { Debug.Log($"Knee: {nm} НЕТ"); continue; }
            var ab = go.GetComponent<ArticulationBody>();
            var thigh = go.transform.parent;
            var shin = go.transform.childCount > 0 ? go.transform.GetChild(0) : null;

            Debug.Log($"Knee: {nm} тип={ab.jointType} dof={ab.dofCount} "
                      + $"лимиты=[{ab.xDrive.lowerLimit:F0};{ab.xDrive.upperLimit}]");

            // фиксируем ногу, крутим колено на +30° и смотрим, куда ушла голень
            var d = ab.xDrive;
            d.stiffness = 5000f; d.damping = 100f; d.forceLimit = 500f;
            ab.xDrive = d;

            Vector3 shinBefore = shin != null ? shin.position : Vector3.zero;
            Vector3 kneePos = go.transform.position;

            // +30
            d.target = 30f; ab.xDrive = d;
            for (int i = 0; i < 60; i++) Physics.Simulate(Time.fixedDeltaTime);
            Vector3 afterPlus = shin != null ? shin.position : Vector3.zero;

            // -30
            d.target = -30f; ab.xDrive = d;
            for (int i = 0; i < 60; i++) Physics.Simulate(Time.fixedDeltaTime);
            Vector3 afterMinus = shin != null ? shin.position : Vector3.zero;

            // направление голени относительно колена
            Vector3 dirPlus = (afterPlus - kneePos).normalized;
            Vector3 dirMinus = (afterMinus - kneePos).normalized;
            Debug.Log($"Knee: {nm} +30° → голень в {dirPlus} (Z={dirPlus.z:F2})");
            Debug.Log($"Knee: {nm} -30° → голень в {dirMinus} (Z={dirMinus.z:F2})");
            Debug.Log($"Knee: {nm} ВЫВОД: гнётся {(dirPlus.z < 0 ? "НАЗАД (нужно)" : "ВПЕРЁД (нужно минус)")}");
        }
        EditorApplication.Exit(0);
    }
}