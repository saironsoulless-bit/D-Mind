// RoxyAxisScan.cs (Editor) — какая ось реально гнёт сустав вперёд-назад.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyAxisScan
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;
        Physics.IgnoreLayerCollision(8, 8, true);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.005f;

        foreach (var nm in new[] { "L_Knee_jnt_055", "L_Elbow_jnt_029", "L_Shoulder_jnt_028", "L_UpperLeg_jnt_054" })
        {
            var go = GameObject.Find(nm);
            if (go == null) { Debug.Log($"Axis: {nm} НЕТ"); continue; }
            var ab = go.GetComponent<ArticulationBody>();
            var child = go.transform.childCount > 0 ? go.transform.GetChild(0) : null;
            Vector3 jointPos = go.transform.position;
            Vector3 restDir = child != null ? (child.position - jointPos).normalized : Vector3.down;

            Debug.Log($"Axis: === {nm} тип={ab.jointType} restDir={restDir} ===");

            foreach (var ax in new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z })
            {
                // сброс всех
                ab.xDrive = Reset(ab.xDrive);
                ab.yDrive = Reset(ab.yDrive);
                ab.zDrive = Reset(ab.zDrive);

                ArticulationDrive d;
                if (ax == ArticulationDriveAxis.X) d = ab.xDrive;
                else if (ax == ArticulationDriveAxis.Y) d = ab.yDrive;
                else d = ab.zDrive;
                d.stiffness = 8000f; d.damping = 200f; d.forceLimit = 900f;
                d.lowerLimit = -120f; d.upperLimit = 120f; d.target = 40f;
                if (ax == ArticulationDriveAxis.X) ab.xDrive = d;
                else if (ax == ArticulationDriveAxis.Y) ab.yDrive = d;
                else ab.zDrive = d;

                Vector3 p0 = child != null ? child.position : jointPos;
                for (int i = 0; i < 80; i++) Physics.Simulate(Time.fixedDeltaTime);
                Vector3 p1 = child != null ? child.position : jointPos;

                Vector3 newDir = (p1 - jointPos).normalized;
                float moved = Vector3.Distance(p0, p1);
                // проекции смещения на мировые оси
                Vector3 delta = p1 - p0;
                Debug.Log($"Axis:   {ax}: сдвиг голени={moved:F3} м " +
                          $"dX={delta.x:+0.000;-0.000} dY={delta.y:+0.000;-0.000} dZ={delta.z:+0.000;-0.000}");

                // сброс положения
                ab.xDrive = Reset(ab.xDrive); ab.yDrive = Reset(ab.yDrive); ab.zDrive = Reset(ab.zDrive);
                for (int i = 0; i < 40; i++) Physics.Simulate(Time.fixedDeltaTime);
            }
        }
        EditorApplication.Exit(0);
    }

    static ArticulationDrive Reset(ArticulationDrive d)
    {
        d.lowerLimit = -180f; d.upperLimit = 180f;
        d.stiffness = 0f; d.damping = 0f; d.forceLimit = 0f; d.target = 0f;
        return d;
    }
}