// RoxySanity.cs (Editor) — проверка трёх проблем: пол, голова-волчок, гнутся ли суставы.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxySanity
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.005f;

        var root = GameObject.Find("Root_jnt_02");
        var head = GameObject.Find("Head_jnt_06");
        var toeL = GameObject.Find("L_Toe_jnt_057");
        var kneeL = GameObject.Find("L_Knee_jnt_055");
        var elbowL = GameObject.Find("L_Elbow_jnt_029");

        // ── 1. ПОЗА ──
        float dh = head.transform.position.y - toeL.transform.position.y;
        Debug.Log($"Sanity: ПОЗА головаY={head.transform.position.y:F2} стопаY={toeL.transform.position.y:F2} " +
                  $"разница={dh:F2} {(dh > 1.0f ? "✓ вертикально" : "✗ ЛЕЖИТ")}");

        // ── 2. НЕ УХОДИТ ЛИ ПОД ПОЛ / НЕ ЛЕТАЕТ ──
        float y0 = root.transform.position.y;
        float minY = y0, maxY = y0;
        float maxHeadAngVel = 0f;
        for (int s = 0; s < 200; s++)
        {
            Physics.Simulate(Time.fixedDeltaTime);
            float y = root.transform.position.y;
            minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            var hab = head.GetComponent<ArticulationBody>();
            if (hab != null)
            {
                float av = hab.angularVelocity.magnitude;
                if (av > maxHeadAngVel) maxHeadAngVel = av;
            }
        }
        Debug.Log($"Sanity: ВЫСОТА таза: старт={y0:F2} min={minY:F2} max={maxY:F2} " +
                  $"{(minY > 0.5f ? "✓ не ушла под пол" : "✗ ПРОВАЛИЛАСЬ")}");
        Debug.Log($"Sanity: ГОЛОВА макс угл.скорость={maxHeadAngVel:F1} рад/с " +
                  $"{(maxHeadAngVel < 15f ? "✓ не волчок" : "✗ ВОЛЧОК")}");

        // ── 3. ГНУТСЯ ЛИ КОЛЕНО И ЛОКОТЬ (подать цель в пределах лимитов) ──
        CheckBend("колено L", kneeL, kneeL.transform.childCount > 0 ? kneeL.transform.GetChild(0) : null, 40f);
        CheckBend("локоть L", elbowL, elbowL.transform.childCount > 0 ? elbowL.transform.GetChild(0) : null, 40f);

        EditorApplication.Exit(0);
    }

    static void CheckBend(string label, GameObject j, Transform child, float deg)
    {
        if (j == null || child == null) { Debug.Log($"Sanity: ГИБ {label} — нет объекта"); return; }
        var ab = j.GetComponent<ArticulationBody>();

        // перебрать оси: какая реально двигает ребёнка
        float bestMove = 0f; string bestAx = "-";
        foreach (var ax in new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z })
        {
            var d = ax == ArticulationDriveAxis.X ? ab.xDrive : ax == ArticulationDriveAxis.Y ? ab.yDrive : ab.zDrive;
            float lo = d.lowerLimit, hi = d.upperLimit;
            Vector3 p0 = child.position;

            d.target = Mathf.Clamp((lo + hi) * 0.5f + deg, lo, hi);
            if (ax == ArticulationDriveAxis.X) ab.xDrive = d; else if (ax == ArticulationDriveAxis.Y) ab.yDrive = d; else ab.zDrive = d;

            for (int i = 0; i < 60; i++) Physics.Simulate(Time.fixedDeltaTime);
            float mv = Vector3.Distance(p0, child.position);

            if (mv > bestMove) { bestMove = mv; bestAx = ax.ToString(); }

            // вернуть
            d.target = (lo + hi) * 0.5f;
            if (ax == ArticulationDriveAxis.X) ab.xDrive = d; else if (ax == ArticulationDriveAxis.Y) ab.yDrive = d; else ab.zDrive = d;
            for (int i = 0; i < 30; i++) Physics.Simulate(Time.fixedDeltaTime);
        }
        Debug.Log($"Sanity: ГИБ {label}: подвижность={bestMove:F3} м по оси {bestAx} " +
                  $"{(bestMove > 0.02f ? "✓ ГНЁТСЯ" : "✗ НЕ ГНЁТСЯ")}");
    }
}