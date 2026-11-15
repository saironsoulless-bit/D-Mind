// RoxyDiag2.cs  (Editor) — какая ось двигает револьверный сустав.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyDiag2
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Time.fixedDeltaTime = 0.005f;

        var go = GameObject.Find("L_Knee_jnt_055");
        if (go == null) { Debug.LogError("нет L_Knee"); EditorApplication.Exit(1); return; }
        var ab = go.GetComponent<ArticulationBody>();
        Debug.Log($"Diag2: jointType={ab.jointType} dofCount={ab.dofCount} "
                  + $"jointPosition0={ab.jointPosition[0]} rotation={go.transform.rotation.eulerAngles}");

        foreach (var ax in new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z })
        {
            // сброс всех драйвов
            ab.xDrive = NewDrive(); ab.yDrive = NewDrive(); ab.zDrive = NewDrive();
            for (int i = 0; i < 20; i++) Physics.Simulate(Time.fixedDeltaTime);
            float before = ab.jointPosition[0];

            var dr = NewDrive();
            dr.target = -30f;
            if (ax == ArticulationDriveAxis.X) ab.xDrive = dr;
            else if (ax == ArticulationDriveAxis.Y) ab.yDrive = dr;
            else ab.zDrive = dr;

            for (int i = 0; i < 40; i++) Physics.Simulate(Time.fixedDeltaTime);
            float after = ab.jointPosition[0];
            float vel = ab.jointVelocity[0];
            Debug.Log($"Diag2: ось={ax} до={before:F2} после={after:F2} скор={vel:F2}");
        }
        EditorApplication.Exit(0);
    }

    static ArticulationDrive NewDrive()
    {
        var d = new ArticulationDrive();
        d.stiffness = 40000f;
        d.damping = 500f;
        d.forceLimit = 2500f;
        d.lowerLimit = -140f;
        d.upperLimit = 10f;
        d.target = 0f;
        d.targetVelocity = 0f;
        d.driveType = ArticulationDriveType.Force;
        return d;
    }
}