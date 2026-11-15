// RoxyFingersCheck.cs (Editor) — гнутся ли пальцы и в какую сторону.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyFingersCheck
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Physics.SyncTransforms();
        Physics.Simulate(0.005f);
        Physics.SyncTransforms();

        // базис
        Vector3 headP = GameObject.Find("Head_jnt_06").transform.position;
        Vector3 fL = GameObject.Find("L_Toe_jnt_057").transform.position;
        Vector3 hR = GameObject.Find("R_UpperLeg_jnt_058").transform.position;
        Vector3 hL = GameObject.Find("L_UpperLeg_jnt_054").transform.position;
        Vector3 up = (headP - fL).normalized;
        Vector3 side = (hR - hL).normalized;
        Vector3 fwd = Vector3.Cross(up, side).normalized;

        // какие коллайдеры у кистей и пальцев?
        Debug.Log("=== КОЛЛАЙДЕРЫ КИСТЕЙ/ПАЛЬЦЕВ ===");
        foreach (var nm in new[] { "L_Wrist_jnt_030", "L_IndexA_jnt_036", "L_MiddleA_jnt_034", "L_ThumbA_jnt_038" })
        {
            var go = GameObject.Find(nm);
            if (go == null) { Debug.Log($"  {nm} НЕТ"); continue; }
            var cs = go.GetComponents<Collider>();
            Debug.Log($"  {nm}: коллайдеров={cs.Length}" +
                      (cs.Length > 0 ? " " + cs[0].GetType().Name : " ← БЕЗ КОЛЛАЙДЕРА (уйдёт под пол)"));
        }

        // пальцы: гнутся ли и куда
        Debug.Log("=== ПАЛЬЦЫ: гнутся ли ===");
        string[] fingers = { "L_IndexA_jnt_036", "L_IndexB_jnt_037", "L_MiddleA_jnt_034", "L_MiddleB_jnt_035",
                             "L_PinkyA_jnt_032", "L_ThumbA_jnt_038", "R_IndexA_jnt_050", "R_MiddleA_jnt_048" };
        foreach (var nm in fingers)
        {
            var go = GameObject.Find(nm);
            if (go == null || go.transform.childCount == 0) { Debug.Log($"  {nm}: нет"); continue; }
            var ab = go.GetComponent<ArticulationBody>();
            var child = go.transform.GetChild(0);

            // лимиты
            var lims = $"X[{ab.xDrive.lowerLimit:F0};{ab.xDrive.upperLimit:F0}] " +
                       $"Y[{ab.yDrive.lowerLimit:F0};{ab.yDrive.upperLimit:F0}] " +
                       $"Z[{ab.zDrive.lowerLimit:F0};{ab.zDrive.upperLimit:F0}]";

            // толкаем каждую ось в её БОЛЬШИЙ предел, смотрим куда ушёл кончик
            float bestMove = 0f; string bestAx = "-"; float bestFwd = 0f;
            foreach (var ax in new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z })
            {
                var d = ax == ArticulationDriveAxis.X ? ab.xDrive : ax == ArticulationDriveAxis.Y ? ab.yDrive : ab.zDrive;
                float lo = d.lowerLimit, hi = d.upperLimit;
                if (hi - lo < 5f) continue;

                Zero(ab);
                for (int i = 0; i < 15; i++) Physics.Simulate(Time.fixedDeltaTime);
                Vector3 p0 = child.position;

                var dd = d;
                dd.stiffness = 8000f; dd.damping = 200f; dd.forceLimit = 1500f;
                // толкаем к тому пределу, который по модулю больше
                dd.target = Mathf.Abs(lo) > Mathf.Abs(hi) ? lo : hi;
                if (ax == ArticulationDriveAxis.X) ab.xDrive = dd;
                else if (ax == ArticulationDriveAxis.Y) ab.yDrive = dd;
                else ab.zDrive = dd;

                for (int i = 0; i < 40; i++) Physics.Simulate(Time.fixedDeltaTime);
                Vector3 delta = child.position - p0;
                float mv = delta.magnitude;
                if (mv > bestMove) { bestMove = mv; bestAx = ax.ToString(); bestFwd = Vector3.Dot(delta, fwd); }

                Zero(ab);
                for (int i = 0; i < 15; i++) Physics.Simulate(Time.fixedDeltaTime);
            }

            string verdict = bestMove < 0.003f ? "НЕ ГНЁТСЯ"
                           : Mathf.Abs(bestFwd) > bestMove * 0.5f ? "гнётся вперёд-назад ✓"
                           : "гнётся В БОК ✗";
            Debug.Log($"  {nm,-22} лимиты {lims} → макс={bestMove:F3}м по {bestAx} {verdict}");
        }
        EditorApplication.Exit(0);
    }

    static void Zero(ArticulationBody ab)
    {
        ab.xDrive = C(ab.xDrive); ab.yDrive = C(ab.yDrive); ab.zDrive = C(ab.zDrive);
    }
    static ArticulationDrive C(ArticulationDrive d)
    { d.stiffness = 0f; d.damping = 0f; d.forceLimit = 0f; return d; }
}