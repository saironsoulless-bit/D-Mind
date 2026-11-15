// RoxySlide.cs (Editor) — скользит ли стопа при балансе через бёдра.
// Если стопа едет по полу, момент бедра уходит в проскальзывание, а не в наклон.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxySlide
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");
        var ctrl = root.GetComponent<RoxyStandingController>();
        if (ctrl == null) ctrl = root.AddComponent<RoxyStandingController>();
        ctrl.pitchSign = +1; ctrl.rollSign = +1; ctrl.Kp = 1500f; ctrl.Kd = 100f;
        ctrl.gain = 1f; ctrl.maxTarget = 0.5f;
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

        var footL = GameObject.Find("L_Toe_jnt_057").transform;
        var footR = GameObject.Find("R_Toe_jnt_061").transform;
        var ankleL = GameObject.Find("L_Ankle_jnt_056").transform;
        Vector3 footL0 = footL.position, footR0 = footR.position;

        for (int s = 0; s < 300; s++)
        {
            ctrl.Step();
            Physics.Simulate(Time.fixedDeltaTime);
            if (s % 60 == 0)
                Debug.Log($"Slide: t={s * Time.fixedDeltaTime:F2}s "
                          + $"тазY={root.transform.position.y:F3} upZ={root.transform.up.z:+0.000} "
                          + $"стопаL_X={footL.position.x:+0.000}({footL.position.x - footL0.x:+0.000}) "
                          + $"стопаL_Z={footL.position.z:+0.000}({footL.position.z - footL0.z:+0.000}) "
                          + $"голенY={ankleL.position.y:F3}");
        }
        EditorApplication.Exit(0);
    }
}