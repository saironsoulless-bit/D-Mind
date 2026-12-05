using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// КАКОЙ ЗНАК МОМЕНТА ДЕРЖИТ СТОЙКУ.
///
/// Замеряем поведение при фиксированном моменте к стопам: держится ли стойка
/// и остаётся ли стопа на полу. Это калибровка знака для регулятора.
/// </summary>
public static class RoxySignProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/sign_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Калибровка знака")]
    public static void Run()
    {
        R.Clear();
        Line($"# КАЛИБРОВКА ЗНАКА  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("момент Н·м | таз % | наклон кон | макс наклон | подъём стопы");

        foreach (float tq in new[] { 0f, 40f, -40f, 80f, -80f, 150f, -150f, 300f, -300f })
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = GameObject.Find("ROXY_MASTER");
            var rig = root.GetComponent<RagdollRig>();
            var mus = root.GetComponent<RoxyMuscles>();
            var bal = root.GetComponent<RoxyBalance>();
            rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
            var hips = Find(root, "Hips");
            var lf = Find(root, "Left Foot");

            rig.SetFrozen(true);
            mus.PrepareForStance();
            bal.enabledBalance = false;      // только прямой момент, без ПД
            bal.useDirectTorque = false;     // момент задаём сами
            bal.ResetState();
            rig.SetFrozen(false);
            Physics.SyncTransforms();

            var lfrb = lf.GetComponent<Rigidbody>();
            var rfrb = Find(root, "Right Foot").GetComponent<Rigidbody>();
            float h0 = hips.position.y;
            float maxTilt = 0f, maxLift = 0f;
            float foot0 = lf.position.y;

            for (int i = 0; i < 300; i++)
            {
                lfrb.WakeUp(); rfrb.WakeUp();
                lfrb.AddTorque(Vector3.right * tq, ForceMode.Force);
                rfrb.AddTorque(Vector3.right * tq, ForceMode.Force);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                bal.Step(1f / 60f);
                maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
                maxLift = Mathf.Max(maxLift, lf.position.y - foot0);
            }

            float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
            Line($"{tq,9:F0} | {pct,5:F0} | {bal.tiltFwdDeg,10:F1}° | {maxTilt,10:F1}° | {maxLift * 100,10:F1} см");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}