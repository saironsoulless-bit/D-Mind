// RoxyDiagBoth.cs (Editor) — 1) гнутся ли суставы в сохранённой сцене;
// 2) есть ли коллайдер у головы и у пола, не тоньше ли он.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyDiagBoth
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.005f;

        // ── ПОЛ ──
        var floor = GameObject.Find("Floor");
        if (floor == null) Debug.Log("DB: НЕТ ПОЛА!");
        else
        {
            var fc = floor.GetComponent<Collider>();
            Debug.Log($"DB: пол={floor.name} коллайдер={fc != null} layer={floor.layer} " +
                      $"scale={floor.transform.localScale} y={floor.transform.position.y}");
            if (fc != null)
                Debug.Log($"DB: пол bounds minY={fc.bounds.min.y:F3} maxY={fc.bounds.max.y:F3}");
        }

        // ── ГОЛОВА ──
        var head = GameObject.Find("Head_jnt_06");
        var hab = head != null ? head.GetComponent<ArticulationBody>() : null;
        var hc = head != null ? head.GetComponent<Collider>() : null;
        Debug.Log($"DB: голова={head != null} коллайдер={hc != null} " +
                  (hc != null ? $"тип={hc.GetType().Name} bounds={hc.bounds}" : ""));
        if (head != null)
            Debug.Log($"DB: голова world Y={head.transform.position.y:F3} layer={head.layer} mass={(hab != null ? hab.mass : -1)}");

        // ── СУСТАВЫ: гнутся ли (в сцене, без вмешательства) ──
        foreach (var nm in new[] { "L_Knee_jnt_055", "L_Elbow_jnt_029", "L_Shoulder_jnt_028", "L_UpperLeg_jnt_054" })
        {
            var go = GameObject.Find(nm);
            if (go == null) { Debug.Log($"DB: {nm} НЕТ"); continue; }
            var ab = go.GetComponent<ArticulationBody>();
            var child = go.transform.childCount > 0 ? go.transform.GetChild(0) : null;
            if (child == null) { Debug.Log($"DB: {nm} нет ребёнка"); continue; }

            float best = 0f; string bestAx = "-";
            foreach (var ax in new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z })
            {
                var d = ax == ArticulationDriveAxis.X ? ab.xDrive : ax == ArticulationDriveAxis.Y ? ab.yDrive : ab.zDrive;
                float lo = d.lowerLimit, hi = d.upperLimit;
                if (hi - lo < 5f) continue;           // ось почти не двигается
                Vector3 p0 = child.position;
                d.target = (lo + hi) * 0.5f;
                if (ax == ArticulationDriveAxis.X) ab.xDrive = d; else if (ax == ArticulationDriveAxis.Y) ab.yDrive = d; else ab.zDrive = d;
                for (int i = 0; i < 50; i++) Physics.Simulate(Time.fixedDeltaTime);
                float mv = Vector3.Distance(p0, child.position);
                if (mv > best) { best = mv; bestAx = ax.ToString(); }
                d.target = (lo + hi) * 0.5f;
                if (ax == ArticulationDriveAxis.X) ab.xDrive = d; else if (ax == ArticulationDriveAxis.Y) ab.yDrive = d; else ab.zDrive = d;
                for (int i = 0; i < 25; i++) Physics.Simulate(Time.fixedDeltaTime);
            }
            Debug.Log($"DB: {nm} лим X=[{ab.xDrive.lowerLimit:F0};{ab.xDrive.upperLimit:F0}] " +
                      $"Y=[{ab.yDrive.lowerLimit:F0};{ab.yDrive.upperLimit:F0}] " +
                      $"Z=[{ab.zDrive.lowerLimit:F0};{ab.zDrive.upperLimit:F0}] " +
                      $"stiff={ab.xDrive.stiffness:F0} → макс сдвиг={best:F3} по {bestAx} {(best > 0.02f ? "✓ гнётся" : "✗ НЕ гнётся")}");
        }

        EditorApplication.Exit(0);
    }
}