// RoxySweepKPKD.cs (Editor) — перебор Kp × Kd для баланса через бёдра.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxySweepKPKD
{
    public static void Run()
    {
        float best = 0f; string bestPar = "";
        float[] kps = { 800f, 1500f, 3000f };
        float[] kds = { 100f, 400f, 1000f, 2500f };

        foreach (float kp in kps)
        foreach (float kd in kds)
        {
            float sec = RunOnce(+1, +1, kp, kd, 8f);
            Debug.Log($"KpKd: Kp={kp:F0} Kd={kd:F0} -> {sec:F1} с");
            if (sec > best) { best = sec; bestPar = $"Kp={kp} Kd={kd}"; }
            if (best >= 7.9f) break;
        }
        Debug.Log($"KpKd: ЛУЧШЕЕ {bestPar} -> {best:F1} с из 8.0");
        EditorApplication.Exit(best >= 7.9f ? 0 : 2);
    }

    static float RunOnce(int signP, int signR, float kp, float kd, float duration)
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        Physics.IgnoreLayerCollision(8, 8, true);
        var root = GameObject.Find("Root_jnt_02");
        if (root == null) return 0f;
        var ctrl = root.GetComponent<RoxyStandingController>();
        if (ctrl == null) ctrl = root.AddComponent<RoxyStandingController>();
        ctrl.pitchSign = signP; ctrl.rollSign = signR;
        ctrl.Kp = kp; ctrl.Kd = kd;
        ctrl.gain = 1f; ctrl.maxTarget = 0.5f;
        ctrl.Setup();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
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

        for (int i = 0; i < 60; i++) { ctrl.Step(); Physics.Simulate(Time.fixedDeltaTime); }

        int bestF = 0, cur = 0;
        int total = (int)(duration / Time.fixedDeltaTime);
        for (int s = 0; s < total; s++)
        {
            ctrl.Step(); Physics.Simulate(Time.fixedDeltaTime);
            float py = root.transform.position.y;
            float upY = root.transform.up.y;
            if (py >= 0.95f && upY >= 0.90f) { cur++; if (cur > bestF) bestF = cur; }
            else cur = 0;
            if (py < 0.5f) break;
        }
        return bestF * Time.fixedDeltaTime;
    }
}