using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТАБИЛИЗАЦИЯ ПОД УДАРАМИ.
///
/// Кукла стоит. Проверяем, выдерживает ли она удар шаром разной силы
/// и возвращается ли в стойку. Мерим:
///   • осталась ли высота
///   • вернулась ли ошибка ЦМ к нулю
///   • за сколько секунд восстановилась
/// </summary>
public static class RoxyImpactProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/impact_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Удары")]
    public static void Run()
    {
        R.Clear();
        Line($"# УДАРЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("удар | масса | скорость | таз до | таз мин | таз после | ЦМ после | восстановление");

        foreach (var (mass, speed, aim) in new[] {
            (0.5f, 6f, "chest"),
            (1f, 8f, "chest"),
            (2f, 10f, "chest"),
            (1f, 8f, "head"),
            (2f, 10f, "head"),
            (1f, 8f, "hips") })
        {
            RunOne(mass, speed, aim);
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void RunOne(float mass, float speed, string aim)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        // поставить в стойку
        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        // дать устояться 1 с
        for (int i = 0; i < 60; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        float hStand = hips.position.y;
        float comErrBefore = bal.comError;

        // удар: шар влетает в цель
        var target = Find(root, aim == "head" ? "Head" : aim == "hips" ? "Hips" : "Chest");
        Vector3 from = target.position + new Vector3(0f, 0f, -1.2f);
        Vector3 dir = (target.position - from).normalized;

        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "TestBall";
        ball.transform.position = from;
        ball.transform.localScale = Vector3.one * Mathf.Max(0.15f, mass * 0.2f);
        var brb = ball.AddComponent<Rigidbody>();
        brb.mass = mass;
        brb.linearVelocity = dir * speed;
        brb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        float hMin = hStand;
        float comAfter = 0f;
        int recoverFrame = -1;

        for (int i = 0; i < 480; i++)   // 8 секунд
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            hMin = Mathf.Min(hMin, hips.position.y);

            // восстановление = ЦМ вернулся в пределы 4 см и высота > 90%
            if (recoverFrame < 0 && i > 30 &&
                bal.comError < 0.04f && hips.position.y > hStand * 0.90f)
                recoverFrame = i;
        }

        float hAfter = hips.position.y;
        comAfter = bal.comError;
        UnityEngine.Object.DestroyImmediate(ball);

        string rec = recoverFrame < 0 ? "НЕ ВОССТАНОВИЛСЯ" : $"{recoverFrame / 60f:F2} с";
        Line($"{aim,-6} | {mass,5:F1} | {speed,8:F1} | {hStand:F3} | {hMin:F3} | " +
             $"{hAfter:F3} | {comAfter * 100,7:F1} см | {rec}");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}