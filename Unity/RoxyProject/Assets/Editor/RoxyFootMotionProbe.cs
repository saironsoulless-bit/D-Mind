using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОВЕДЕНИЕ СТОПЫ ПРИ СТОЙКЕ.
///
/// Даже с полностью заблокированными суставами кукла падает (замер: 31%).
/// Значит опора не держит. Смотрим на стопу покадрово: смещается ли она,
/// вращается ли, остаётся ли на полу.
/// </summary>
public static class RoxyFootMotionProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/foot_motion.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Движение стопы")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДВИЖЕНИЕ СТОПЫ (все суставы Locked)  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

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
        mus.PrepareForStance();
        bal.enabledBalance = false;
        bal.useDirectTorque = false;
        bal.ResetState();
        foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
        {
            j.angularXMotion = ConfigurableJointMotion.Locked;
            j.angularYMotion = ConfigurableJointMotion.Locked;
            j.angularZMotion = ConfigurableJointMotion.Locked;
        }
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        Line("");
        Line("кадр | таз Y | стопаL Y | стопаL Z | стопаL rot° | ЦМ.z | сфер подошвы minY");

        var lfrb = lf.GetComponent<Rigidbody>();
        var rfrb = rf.GetComponent<Rigidbody>();
        float h0 = hips.position.y;

        for (int i = 0; i <= 300; i++)
        {
            if (i > 0)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                bal.Step(1f / 60f);
            }
            if (i % 20 == 0)
            {
                // наклон стопы от вертикали
                float tilt = Vector3.Angle(lf.up, Vector3.up);
                // низ сфер подошвы
                float minY = float.MaxValue;
                foreach (var c in lf.GetComponents<SphereCollider>())
                    minY = Mathf.Min(minY, c.bounds.min.y);

                Line($"{i,4} | {hips.position.y:F3} | {lf.position.y:F4} | {lf.position.z:F4} | " +
                     $"{tilt,8:F1}° | {bal.com.z,6:F3} | {(minY == float.MaxValue ? -99 : minY):F4}");
            }
        }

        Line("");
        Line($"ИТОГ: таз={100f * hips.position.y / h0:F0}%");
        Line($"стопа L сместилась: X={lf.position.x:F3} Y={lf.position.y:F3} Z={lf.position.z:F3}");
        Line($"скорость стопы: {lfrb.linearVelocity.magnitude:F3} м/с, " +
             $"угловая {lfrb.angularVelocity.magnitude:F3} рад/с");
        Line($"масса стопы: {lfrb.mass:F3} кг, таза: {hips.GetComponent<Rigidbody>().mass:F3} кг");
        Line($"сфер подошвы на L: {lf.GetComponents<SphereCollider>().Length}");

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