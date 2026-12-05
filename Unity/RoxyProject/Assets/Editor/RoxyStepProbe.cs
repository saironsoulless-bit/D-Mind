using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ШАГ КАК СПОСОБ ВОССТАНОВЛЕНИЯ.
///
/// Тяжёлый удар отрывает ногу (замер: стопа R поднимается на 21.8 см) и
/// регулятор насыщается на пределе ±14°, не успевая вернуть ЦМ.
///
/// Человек в такой ситуации делает ШАГ. Проверяем: если при большом
/// отклонении перенести опору под ЦМ (сдвинуть стопу), удержится ли кукла.
///
/// Здесь пробуем программно двигать стопу к ЦМ при насыщении регулятора.
/// </summary>
public static class RoxyStepProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/step_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Шаг при ударе")]
    public static void Run()
    {
        R.Clear();
        Line($"# ШАГ ПРИ УДАРЕ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("режим | 1кг | 2кг | 3кг | 4кг");

        foreach (var mode in new[] { "без шага", "шаг к ЦМ", "шаг + присед" })
        {
            var res = new float[4];
            for (int k = 0; k < 4; k++)
            {
                float mass = 1f + k;
                res[k] = RunOne(mass, 8f, mode);
            }
            Line($"{mode,-12} | {res[0],4:F0} | {res[1],4:F0} | {res[2],4:F0} | {res[3],4:F0}");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static float RunOne(float mass, float speed, string mode)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");

        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        for (int i = 0; i < 60; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        float h0 = hips.position.y;

        var target = Find(root, "Chest");
        Vector3 from = target.position + new Vector3(0f, 0f, -1.2f);
        Vector3 dir = (target.position - from).normalized;
        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.transform.position = from;
        ball.transform.localScale = Vector3.one * Mathf.Max(0.15f, mass * 0.2f);
        var brb = ball.AddComponent<Rigidbody>();
        brb.mass = mass;
        brb.linearVelocity = dir * speed;
        brb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        for (int i = 0; i < 480; i++)
        {
            bal.Step(1f / 60f);

            // ШАГ: если ЦМ ушёл далеко, подтянуть стопу к нему
            if (mode != "без шага" && bal.comError > 0.10f)
            {
                Vector3 comFlat = new Vector3(bal.com.x, 0f, bal.com.z);
                foreach (var foot in new[] { lf, rf })
                {
                    var rb = foot.GetComponent<Rigidbody>();
                    if (rb == null) continue;
                    Vector3 fp = new Vector3(foot.position.x, 0f, foot.position.z);
                    Vector3 need = (comFlat - fp);
                    need.y = 0f;
                    if (need.magnitude > 0.15f)
                    {
                        rb.WakeUp();
                        rb.AddForce(need.normalized * 250f, ForceMode.Force);
                    }
                }
            }

            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        UnityEngine.Object.DestroyImmediate(ball);
        return pct;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}