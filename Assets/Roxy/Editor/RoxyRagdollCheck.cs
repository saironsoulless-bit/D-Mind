// RoxyRagdollCheck.cs (Editor) — проверка расслабленного тела: не вывёртывается ли.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;

public class RoxyRagdollCheck
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.005f;

        var root = GameObject.Find("Root_jnt_02");
        var abs = root.GetComponentsInChildren<ArticulationBody>();

        // 1. СИМУЛЯЦИЯ 5 секунд — расслабленное тело падает
        float maxSpeed = 0f;
        for (int s = 0; s < 1000; s++)
        {
            Physics.Simulate(Time.fixedDeltaTime);
            foreach (var b in abs)
            {
                float v = b.linearVelocity.magnitude;
                if (v > maxSpeed) maxSpeed = v;
            }
        }
        Debug.Log($"RC: через 5 с: тазY={root.transform.position.y:F3} upY={root.transform.up.y:F3} " +
                  $"макс скорость за прогон={maxSpeed:F1} м/с");

        // 2. НЕ ВЫШЛИ ЛИ СУСТАВЫ ЗА ЛИМИТЫ
        int over = 0, total = 0;
        var worst = new List<string>();
        foreach (var b in abs)
        {
            if (b.jointType == ArticulationJointType.FixedJoint) continue;
            var jp = b.jointPosition;
            var lim = new[] {
                new Vector2(b.xDrive.lowerLimit, b.xDrive.upperLimit),
                new Vector2(b.yDrive.lowerLimit, b.yDrive.upperLimit),
                new Vector2(b.zDrive.lowerLimit, b.zDrive.upperLimit) };

            for (int i = 0; i < jp.dofCount && i < 3; i++)
            {
                total++;
                float deg = jp[i] * Mathf.Rad2Deg;
                if (deg < lim[i].x - 5f || deg > lim[i].y + 5f)
                {
                    over++;
                    if (worst.Count < 8)
                        worst.Add($"{b.name}[{i}]={deg:F0}° вне [{lim[i].x:F0};{lim[i].y:F0}]");
                }
            }
        }
        Debug.Log($"RC: суставов проверено={total}, ВНЕ лимитов={over} " +
                  $"{(over == 0 ? "✓ упоры держат" : "✗ вывёртывается")}");
        foreach (var w in worst) Debug.Log($"RC:   {w}");

        // 3. не разлетелось ли тело (габарит)
        Bounds bnd = new Bounds(root.transform.position, Vector3.zero);
        bool first = true;
        foreach (var b in abs)
        {
            if (first) { bnd = new Bounds(b.transform.position, Vector3.zero); first = false; }
            else bnd.Encapsulate(b.transform.position);
        }
        Debug.Log($"RC: габарит тела по костям: {bnd.size} (норма ~1.7×0.5×2.0)");

        EditorApplication.Exit(0);
    }
}