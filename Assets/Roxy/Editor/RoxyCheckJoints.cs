// RoxyCheckJoints.cs (Editor) — проверка: куда гнётся колено/локоть.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyCheckJoints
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

        foreach (var nm in new[] { "L_Knee_jnt_055", "R_Knee_jnt_059", "L_Elbow_jnt_029" })
        {
            var go = GameObject.Find(nm);
            if (go == null) continue;
            var ab = go.GetComponent<ArticulationBody>();
            var child = go.transform.childCount > 0 ? go.transform.GetChild(0) : null;
            if (child == null) continue;

            Vector3 jp = go.transform.position;
            Vector3 p0 = child.position;

            // нажать в СТОРОНУ СГИБА (минус по найденной оси) до упора
            ArticulationDrive d = ab.xDrive;
            Vector3 limits = new Vector3(ab.xDrive.lowerLimit, ab.yDrive.lowerLimit, ab.zDrive.lowerLimit);
            Debug.Log($"Chk: {nm} лимиты X=[{ab.xDrive.lowerLimit:F0};{ab.xDrive.upperLimit:F0}] "
                      + $"Y=[{ab.yDrive.lowerLimit:F0};{ab.yDrive.upperLimit:F0}] "
                      + $"Z=[{ab.zDrive.lowerLimit:F0};{ab.zDrive.upperLimit:F0}]");

            // тянем к нижнему лимиту по каждой оси и смотрим итоговое dZ
            float bestDZ = 0f; string bestAxis = "-";
            foreach (var ax in new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z })
            {
                ab.xDrive = Clear(ab.xDrive); ab.yDrive = Clear(ab.yDrive); ab.zDrive = Clear(ab.zDrive);
                ArticulationDrive dd;
                float lo;
                if (ax == ArticulationDriveAxis.X) { dd = ab.xDrive; lo = dd.lowerLimit; }
                else if (ax == ArticulationDriveAxis.Y) { dd = ab.yDrive; lo = dd.lowerLimit; }
                else { dd = ab.zDrive; lo = dd.lowerLimit; }

                if (Mathf.Abs(lo) < 30f) continue;   // эта ось не сгиб

                ArticulationDrive t;
                if (ax == ArticulationDriveAxis.X) t = ab.xDrive; else if (ax == ArticulationDriveAxis.Y) t = ab.yDrive; else t = ab.zDrive;
                t.stiffness = 8000f; t.damping = 200f; t.forceLimit = 1500f;
                t.lowerLimit = ax == ArticulationDriveAxis.X ? ab.xDrive.lowerLimit : (ax == ArticulationDriveAxis.Y ? ab.yDrive.lowerLimit : ab.zDrive.lowerLimit);
                t.upperLimit = ax == ArticulationDriveAxis.X ? ab.xDrive.upperLimit : (ax == ArticulationDriveAxis.Y ? ab.yDrive.upperLimit : ab.zDrive.upperLimit);
                t.target = lo;
                if (ax == ArticulationDriveAxis.X) ab.xDrive = t; else if (ax == ArticulationDriveAxis.Y) ab.yDrive = t; else ab.zDrive = t;

                for (int i = 0; i < 80; i++) Physics.Simulate(Time.fixedDeltaTime);
                Vector3 p1 = child.position;
                float dz = p1.z - p0.z;
                Debug.Log($"Chk:   {ax}→{lo:F0}°: dZ={dz:+0.000;-0.000} {(dz < -0.01f ? "(НАЗАД ✓)" : (dz > 0.01f ? "(ВПЕРЁД ✗ коза)" : ""))}");
                if (Mathf.Abs(dz) > Mathf.Abs(bestDZ)) { bestDZ = dz; bestAxis = ax.ToString(); }

                ab.xDrive = Clear(ab.xDrive); ab.yDrive = Clear(ab.yDrive); ab.zDrive = Clear(ab.zDrive);
                for (int i = 0; i < 30; i++) Physics.Simulate(Time.fixedDeltaTime);
                p0 = child.position;
            }
            Debug.Log($"Chk: {nm} ИТОГ: главная ось={bestAxis} dZ={bestDZ:+0.000;-0.000} "
                      + $"{(bestDZ < -0.005f ? "ГНЁТСЯ НАЗАД ✓" : "ПРОБЛЕМА")}");
        }
        EditorApplication.Exit(0);
    }

    static ArticulationDrive Clear(ArticulationDrive d)
    {
        d.stiffness = 0f; d.damping = 0f; d.forceLimit = 0f; d.target = 0f;
        return d;
    }
}