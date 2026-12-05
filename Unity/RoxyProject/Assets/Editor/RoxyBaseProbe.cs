using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 21: базовая проверка после починки стопы.
/// Держится ли кукла, если всё заблокировать? Работают ли приводы?
/// </summary>
public static class RoxyBaseProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/base_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }
    static void Head(string s) { Line(""); Line("== " + s + " =="); }

    [MenuItem("Roxy/Базовая проверка стойки")]
    public static void Run()
    {
        R.Clear();
        Line($"# БАЗОВАЯ ПРОВЕРКА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        var hips = Find(root, "Hips");
        var allJoints = root.GetComponentsInChildren<ConfigurableJoint>(true);

        void LockAll()
        {
            foreach (var j in allJoints)
            {
                j.angularXMotion = ConfigurableJointMotion.Locked;
                j.angularYMotion = ConfigurableJointMotion.Locked;
                j.angularZMotion = ConfigurableJointMotion.Locked;
            }
        }

        float Run(string label, Action setup, int frames)
        {
            rig.ResetPose();
            mus.RestoreAll();
            setup?.Invoke();
            rig.SetFrozen(false);
            Physics.SyncTransforms();
            float h0 = hips.position.y;
            float maxTilt = 0f;
            for (int i = 0; i < frames; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                bal.Step(1f / 60f);
                maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
            }
            float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
            Line($"  {label,-40}: таз {pct,4:F0}%  наклон {bal.tiltFwdDeg,7:F1}°  " +
                 $"макс {maxTilt,6:F1}°  ЦМ.err {bal.comError * 100,5:F1} см");
            return pct;
        }

        Head("A. ВСЁ ЗАБЛОКИРОВАНО (2 с)");
        Run("всё Locked", LockAll, 120);

        Head("B. ВСЁ ЗАБЛОКИРОВАНО (10 с)");
        Run("всё Locked", LockAll, 600);

        Head("C. ПРИВОДЫ ДЕРЖАТ ПОЗУ (targetRotation=identity)");
        Run("приводы, цель=поза", () =>
        {
            foreach (var m in mus.All) m.joint.targetRotation = Quaternion.identity;
        }, 120);
        Run("приводы, цель=поза (10 с)", () =>
        {
            foreach (var m in mus.All) m.joint.targetRotation = Quaternion.identity;
        }, 600);

        Head("D. ТОЛЬКО ГОЛЕНОСТОП+КОЛЕНО ЗАБЛОКИРОВАНЫ");
        Run("голеностоп+колено Locked", () =>
        {
            foreach (var nm in new[] { "Left Foot", "Right Foot", "Left Knee", "Right Knee" })
            {
                var t = Find(root, nm);
                var j = t != null ? t.GetComponent<ConfigurableJoint>() : null;
                if (j == null) continue;
                j.angularXMotion = ConfigurableJointMotion.Locked;
                j.angularYMotion = ConfigurableJointMotion.Locked;
                j.angularZMotion = ConfigurableJointMotion.Locked;
            }
        }, 600);

        Head("E. СТАРТОВЫЕ УГЛЫ (что давит)");
        rig.ResetPose();
        Physics.SyncTransforms();
        bal.Step(1f / 60f);
        Line($"  ЦМ=({bal.com.x:F3},{bal.com.y:F3},{bal.com.z:F3})");
        Line($"  опора=({bal.supportCenter.x:F3},{bal.supportCenter.y:F3},{bal.supportCenter.z:F3})");
        Line($"  ЦМ-опора: X={bal.com.x - bal.supportCenter.x:F4} Z={bal.com.z - bal.supportCenter.z:F4}");
        Line($"  наклон: вперёд={bal.tiltFwdDeg:F2}° вбок={bal.tiltSideDeg:F2}°");
        Line($"  ось таза up={hips.up}");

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