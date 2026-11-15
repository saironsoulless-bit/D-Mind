// RoxyHipTrace.cs  (Editor) — по кадрам: pitch, таргет бедра, угол бедра, тазY.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyHipTrace
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");
        var ctrl = root.GetComponent<RoxyStandingController>();
        if (ctrl == null) ctrl = root.AddComponent<RoxyStandingController>();
        ctrl.pitchSign = +1; ctrl.rollSign = +1; ctrl.Kp = 400f; ctrl.Kd = 100f;
        ctrl.gain = 1.0f; ctrl.maxTarget = 0.5f;
        ctrl.Setup();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.IgnoreLayerCollision(8, 8, true);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.005f;

        var boot = new PhysicsMaterial { staticFriction = 10f, dynamicFriction = 10f, bounciness = 0f };
        foreach (var c in root.GetComponentsInChildren<Collider>())
            if (c is BoxCollider) c.sharedMaterial = boot;

        var rootAB = root.GetComponent<ArticulationBody>();
        for (int it = 0; it < 6; it++)
        {
            float low = float.MaxValue;
            foreach (var c in root.GetComponentsInChildren<Collider>())
                if (c.bounds.min.y < low) low = c.bounds.min.y;
            if (Mathf.Abs(low) < 0.004f) break;
            rootAB.TeleportRoot(root.transform.position - new Vector3(0f, low, 0f), root.transform.rotation);
            Physics.SyncTransforms();
        }

        var hipL = GameObject.Find("L_UpperLeg_jnt_054").GetComponent<ArticulationBody>();
        var kneeL = GameObject.Find("L_Knee_jnt_055").GetComponent<ArticulationBody>();

        for (int s = 0; s < 260; s++)
        {
            ctrl.Step();
            Physics.Simulate(Time.fixedDeltaTime);
            if (s % 20 == 0)
                Debug.Log($"HipTrace: t={s * Time.fixedDeltaTime:F2}s "
                          + $"upZ={root.transform.up.z:+0.000} тазY={root.transform.position.y:F3} "
                          + $"hipTarget={hipL.xDrive.target:+0.0}° hipQ={hipL.jointPosition[0] * Mathf.Rad2Deg:+0.0}° "
                          + $"kneeQ={kneeL.jointPosition[0] * Mathf.Rad2Deg:+0.0}° "
                          + $"скорость_таз={rootAB.linearVelocity.y:F2}");
        }
        EditorApplication.Exit(0);
    }
}