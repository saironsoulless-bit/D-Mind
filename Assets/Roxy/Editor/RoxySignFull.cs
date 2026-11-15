// RoxySignFull.cs (Editor) — знак связи голеностоп→таз в ПОЛНОМ теле.
// Задаём голеностопу фиксированный таргет (без контура) и смотрим, куда
// наклоняется таз. Это разрешает противоречие min-тест (FixedJoint) vs полное тело.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxySignFull
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");
        var ctrl = root.GetComponent<RoxyStandingController>();
        if (ctrl == null) ctrl = root.AddComponent<RoxyStandingController>();
        ctrl.Kp = 0f; ctrl.Kd = 0f;   // контур ВЫКЛЮЧЕН — только фикс. таргет
  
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

        var ankles = new System.Collections.Generic.List<RoxyMuscle>();
        foreach (var m in root.GetComponentsInChildren<RoxyMuscle>(true))
            if (m.role == "anklePitch") ankles.Add(m);

        // прогрев 0.5 с (осесть)
        for (int i = 0; i < 100; i++) Physics.Simulate(Time.fixedDeltaTime);
        float upZ0 = root.transform.up.z;

        foreach (float tgt in new[] { +0.15f, -0.15f })
        {
            // сброс сцены на новый прогон
            EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
            root = GameObject.Find("Root_jnt_02");
            ctrl = root.GetComponent<RoxyStandingController>();
            ctrl.Kp = 0f; ctrl.Kd = 0f;  
 ctrl.Setup();
            Physics.gravity = new Vector3(0f, -9.81f, 0f);
            Physics.IgnoreLayerCollision(8, 8, true);
            foreach (var c in root.GetComponentsInChildren<Collider>())
                if (c is BoxCollider) c.sharedMaterial = boot;
            rootAB = root.GetComponent<ArticulationBody>();
            for (int it = 0; it < 6; it++)
            {
                float low = float.MaxValue;
                foreach (var c in root.GetComponentsInChildren<Collider>())
                    if (c.bounds.min.y < low) low = c.bounds.min.y;
                if (Mathf.Abs(low) < 0.004f) break;
                rootAB.TeleportRoot(root.transform.position - new Vector3(0f, low, 0f), root.transform.rotation);
                Physics.SyncTransforms();
            }
            ankles = new System.Collections.Generic.List<RoxyMuscle>();
            foreach (var m in root.GetComponentsInChildren<RoxyMuscle>(true))
                if (m.role == "anklePitch") ankles.Add(m);
            for (int i = 0; i < 100; i++) Physics.Simulate(Time.fixedDeltaTime);

            upZ0 = root.transform.up.z;
            foreach (var m in ankles) m.SetTarget(tgt);
            for (int i = 0; i < 200; i++) Physics.Simulate(Time.fixedDeltaTime);
            Debug.Log($"SignFull: target={tgt:+0.00;-0.00} рад → upZ {upZ0:+0.000} → {root.transform.up.z:+0.000} "
                      + $"(upZ>0 = наклон вперёд, тазY={root.transform.position.y:F3})");
        }
        EditorApplication.Exit(0);
    }
}