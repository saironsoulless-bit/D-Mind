// RoxyHipTest.cs  (Editor) — доходит ли момент с БЕДРА до корпуса в полном теле.
// Бедро связано с тазом напрямую (не через цепочку ног), поэтому гипотеза:
// момент бедра должен наклонять таз эффективнее, чем голеностоп.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyHipTest
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");
        var ctrl = root.GetComponent<RoxyStandingController>();
        if (ctrl == null) ctrl = root.AddComponent<RoxyStandingController>();
        ctrl.Kp = 0f; ctrl.Kd = 0f;   // контур выкл — только фикс. таргет
  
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
        var hipR = GameObject.Find("R_UpperLeg_jnt_058").GetComponent<ArticulationBody>();

        for (int i = 0; i < 100; i++) Physics.Simulate(Time.fixedDeltaTime);
        float upZ0 = root.transform.up.z;
        Debug.Log($"HipTest: после оседания upZ={upZ0:F3} тазY={root.transform.position.y:F3} "
                  + $"бедро dof={hipL.dofCount} тип={hipL.jointType}");

        // момент на оба бедра по X (наклон вперёд-назад)
        for (int i = 0; i < 200; i++)
        {
            hipL.AddRelativeTorque(Vector3.right * 80f);
            hipR.AddRelativeTorque(Vector3.right * 80f);
            Physics.Simulate(Time.fixedDeltaTime);
        }
        Debug.Log($"HipTest: момент 80 Н·м на бёдра → upZ {upZ0:F3} → {root.transform.up.z:F3} "
                  + $"тазY={root.transform.position.y:F3}");

        // таргет бедра +0.3 рад по оси X
        var d = hipL.xDrive;
        d.target = 0.3f * Mathf.Rad2Deg; hipL.xDrive = d;
        d = hipR.xDrive; d.target = 0.3f * Mathf.Rad2Deg; hipR.xDrive = d;
        upZ0 = root.transform.up.z;
        for (int i = 0; i < 200; i++) Physics.Simulate(Time.fixedDeltaTime);
        Debug.Log($"HipTest: target бедра +17° → upZ {upZ0:F3} → {root.transform.up.z:F3} "
                  + $"бедроQ={hipL.jointPosition[0] * Mathf.Rad2Deg:F1}°");
        EditorApplication.Exit(0);
    }
}