// RoxyCrash.cs (Editor) — откуда энергия: скорости, силы, перекрытия.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyCrash
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.IgnoreLayerCollision(8, 8, true);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.005f;

        var root = GameObject.Find("Root_jnt_02");
        var rootAB = root.GetComponent<ArticulationBody>();

        Debug.Log($"Crash: root dofCount={rootAB.dofCount} jointType={rootAB.jointType} "
                  + $"immovable={rootAB.immovable} useGravity={rootAB.useGravity} mass={rootAB.mass}");

        // оседание
        for (int i = 0; i < 100; i++) Physics.Simulate(Time.fixedDeltaTime);

        // теперь по кадрам: скорости и линейный импульс
        float maxV = 0f; int maxIdx = -1;
        for (int s = 0; s < 300; s++)
        {
            Physics.Simulate(Time.fixedDeltaTime);
            var abs = root.GetComponentsInChildren<ArticulationBody>();
            float ke = 0f;
            for (int i = 0; i < abs.Length; i++)
            {
                float v = abs[i].linearVelocity.magnitude;
                ke += 0.5f * abs[i].mass * v * v;
                if (v > maxV) { maxV = v; maxIdx = i; }
            }
            if (s % 50 == 0)
            {
                string nm = (maxIdx >= 0 && abs.Length > 0) ? abs[Mathf.Min(maxIdx, abs.Length - 1)].name : "-";
                Debug.Log($"Crash: t={s * Time.fixedDeltaTime:F2}s тазY={root.transform.position.y:F3} "
                          + $"upY={root.transform.up.y:F3} энергия={ke:F1}Дж максV={maxV:F2} ({nm})");
            }
        }

        // проверка: сколько коллайдеров пересекаются
        int overlap = 0;
        var cols = root.GetComponentsInChildren<Collider>();
        for (int i = 0; i < cols.Length; i++)
            for (int j = i + 1; j < cols.Length; j++)
            {
                if (cols[i].bounds.Intersects(cols[j].bounds))
                {
                    if (!cols[i].transform.IsChildOf(cols[j].transform) && !cols[j].transform.IsChildOf(cols[i].transform))
                        overlap++;
                }
            }
        Debug.Log($"Crash: пересекающихся коллайдеров (не родитель-потомок): {overlap}");

        EditorApplication.Exit(0);
    }
}