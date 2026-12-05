using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 17: виноват ли регулятор равновесия.
/// Сравнивает падение с включённым и выключенным RoxyBalance.
/// </summary>
public static class RoxyDriveProbe17
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe17.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 17")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 17 (виноват ли регулятор)  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        var hips = Find(root, "Hips");

        void LockAll()
        {
            foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
            {
                j.angularXMotion = ConfigurableJointMotion.Locked;
                j.angularYMotion = ConfigurableJointMotion.Locked;
                j.angularZMotion = ConfigurableJointMotion.Locked;
            }
        }

        float Run(string label, bool lockJoints, bool balance, bool muscles, int frames)
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            if (lockJoints) LockAll();
            bal.enabledBalance = balance;
            foreach (var m in mus.All) mus.SetTarget(m.bone, 0f);
            Physics.SyncTransforms();

            float h0 = hips.position.y;
            for (int i = 0; i < frames; i++)
            {
                if (balance) bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
            Line($"  {label,-46}: таз {h0:F3}->{hips.position.y:F3} ({pct:F0}%) " +
                 $"наклон={bal.tiltFwdDeg:F1}°");
            return pct;
        }

        Line("");
        Line("=== 2 СЕКУНДЫ ===");
        Run("Locked, БЕЗ регулятора", true, false, false, 120);
        Run("Locked, С регулятором", true, true, false, 120);
        Run("Мышцы, БЕЗ регулятора", false, false, true, 120);
        Run("Мышцы, С регулятором", false, true, true, 120);

        Line("");
        Line("=== 10 СЕКУНД ===");
        Run("Locked, БЕЗ регулятора", true, false, false, 600);
        Run("Мышцы, БЕЗ регулятора", false, false, true, 600);
        Run("Мышцы, С регулятором", false, true, true, 600);

        // ---------- параметры регулятора ----------
        Line("");
        Line("=== ПАРАМЕТРЫ РЕГУЛЯТОРА ===");
        Line($"  kp={bal.kp} kd={bal.kd} tiltGain={bal.tiltGain}");
        Line($"  maxAnkle={bal.maxAnkleDeg} maxHip={bal.maxHipDeg}");
        Line($"  ankleGain={bal.ankleGain} hipGain={bal.hipGain}");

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