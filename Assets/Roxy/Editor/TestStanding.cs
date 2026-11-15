// TestStanding.cs  (Editor)
// Перебор параметров баланса (знак × Kp) и замер стойки — headless.
// Использование: Unity -batchmode -executeMethod TestStanding.Run
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class TestStanding
{
    // Финальная проверка: 60 секунд с лучшими параметрами перебора.
    public static void Run60()
    {
        float sec = RunOnce(+1, +1, 200f, 100f, 60f, true);
        Debug.Log($"TestStanding: ИТОГ 60 с -> {sec:F1} с");
        Debug.Log(sec >= 59.0f ? "TestStanding: РЕЗУЛЬТАТ — СТОИТ САМА 60 с" : "TestStanding: РЕЗУЛЬТАТ — ПАДАЕТ");
        EditorApplication.Exit(sec >= 59.0f ? 0 : 2);
    }

    public static void Run()
    {
        int[] signs = { -1, 1 };
        float[] kps = { 200f, 400f, 800f, 1500f };
        float bestSec = 0f;
        string bestPar = "";

        foreach (int sp in signs)
        foreach (int sr in signs)
        foreach (float kp in kps)
        {
            float sec = RunOnce(sp, sr, kp, 100f, 5f);
            Debug.Log($"TestStanding: signP={sp:+0;-#} signR={sr:+0;-#} Kp={kp} -> стойка {sec:F1} с");
            if (sec > bestSec) { bestSec = sec; bestPar = $"signP={sp} signR={sr} Kp={kp}"; }
        }
        Debug.Log($"TestStanding: ЛУЧШИЙ ПЕРЕБОР: {bestPar} -> {bestSec:F1} с из 5.0");
        EditorApplication.Exit(bestSec >= 4.9f ? 0 : 2);
    }

    static float RunOnce(int signP, int signR, float kp, float kd, float duration, bool verbose = false)
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        // НАСТРОЙКИ, КОТОРЫЕ НЕ СОХРАНЯЮТСЯ В СЦЕНЕ — каждый тест заново
        Physics.IgnoreLayerCollision(8, 8, true);   // тело не бьётся о себя
        var boot = new PhysicsMaterial{ staticFriction=10f, dynamicFriction=10f, bounciness=0f };

        var root = GameObject.Find("Root_jnt_02");
        if (root == null) return 0f;
        foreach (var c in root.GetComponentsInChildren<Collider>())
        {
            if (c is BoxCollider) c.sharedMaterial = boot;
        }
        var ctrl = root.GetComponent<RoxyStandingController>();
        if (ctrl == null) ctrl = root.AddComponent<RoxyStandingController>();
        ctrl.pitchSign = signP;
        ctrl.rollSign = signR;
        ctrl.Kp = kp;
        ctrl.Kd = kd;
        ctrl.Setup();

        Physics.simulationMode = SimulationMode.Script;
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);   // ВАЖНО: диагностика могла обнулить
        Time.fixedDeltaTime = 0.005f;

        // ОПУСТИТЬ НА ПОЛ: ArticulationBody НЕ двигается через transform.position —
        // нужен TeleportRoot, иначе тело стартует в воздухе и падает с ударом.
        var rootAB = root.GetComponent<ArticulationBody>();
        for (int iter = 0; iter < 6; iter++)
        {
            float lowest = float.MaxValue;
            foreach (var c in root.GetComponentsInChildren<Collider>())
                if (c.bounds.min.y < lowest) lowest = c.bounds.min.y;
            if (lowest >= float.MaxValue || Mathf.Abs(lowest) < 0.004f) break;
            Vector3 p = root.transform.position - new Vector3(0f, lowest, 0f);
            if (rootAB != null) rootAB.TeleportRoot(p, root.transform.rotation);
            else root.transform.position = p;
            Physics.SyncTransforms();
        }

        for (int i = 0; i < 80; i++) StepAndControl(ctrl);   // прогрев

        int best = 0, cur = 0;
        int total = (int)(duration / Time.fixedDeltaTime);
        for (int s = 0; s < total; s++)
        {
            StepAndControl(ctrl);
            float py = root.transform.position.y;
            float tilt = Mathf.Asin(Mathf.Clamp(root.transform.up.z, -1f, 1f));
            if (py >= 0.50f && Mathf.Abs(tilt) <= 0.35f) { cur++; if (cur > best) best = cur; }
            else cur = 0;
            if (py < 0.15f) break;
            if (verbose && s % 1000 == 0)
                Debug.Log($"TestStanding: t={s * Time.fixedDeltaTime:F1}s тазY={py:F3} наклон={Mathf.Rad2Deg * tilt:F1}° best={best * Time.fixedDeltaTime:F1}с");
        }
        return best * Time.fixedDeltaTime;
    }

    static void StepAndControl(RoxyStandingController ctrl)
    {
        ctrl.Step();
        Physics.Simulate(Time.fixedDeltaTime);
    }

    public static void NoControl()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");
        if (root == null) { Debug.LogError("NoControl: Root не найден"); EditorApplication.Exit(1); return; }
        Time.fixedDeltaTime = 0.005f;
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        var ankle = GameObject.Find("L_Ankle_jnt_056");
        for (int s = 0; s < 400; s++)
        {
            Physics.Simulate(Time.fixedDeltaTime);
            if (s % 50 == 0)
                Debug.Log($"NoControl: t={s * Time.fixedDeltaTime:f2}s тазY={root.transform.position.y:F3} "
                          + (ankle ? $"стопаY={ankle.transform.position.y:F3}" : ""));
        }
        EditorApplication.Exit(0);
    }
}
