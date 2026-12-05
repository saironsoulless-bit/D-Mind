using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 14: ломает ли ResetPose() стойку.
/// Тест 11 (без ResetPose) держал стойку, тест 13 (с ResetPose) — упал.
/// </summary>
public static class RoxyDriveProbe14
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe14.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 14")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 14 (ResetPose)  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        var hips = Find(root, "Hips");
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");

        void LockAll()
        {
            foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
            {
                j.angularXMotion = ConfigurableJointMotion.Locked;
                j.angularYMotion = ConfigurableJointMotion.Locked;
                j.angularZMotion = ConfigurableJointMotion.Locked;
            }
        }

        void Sim(string label, int frames)
        {
            rig.SetFrozen(false);
            Physics.SyncTransforms();
            float h0 = hips.position.y;
            float minH = h0;
            for (int i = 0; i < frames; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                minH = Mathf.Min(minH, hips.position.y);
            }
            Line($"  {label,-40}: таз {h0:F4}->{hips.position.y:F4} (мин {minH:F4}) " +
                 $"стопа L {lf.position.y:F4}");
        }

        Line("");
        Line("=== A. БЕЗ ResetPose (сразу после загрузки) ===");
        LockAll();
        Sim("всё Locked, без ResetPose", 120);

        // ---------- B. С ResetPose ----------
        Line("");
        Line("=== B. С ResetPose ===");
        // перезагрузить сцену, чтобы вернуть исходное состояние
        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();
        hips = Find(root, "Hips");
        lf = Find(root, "Left Foot");
        rf = Find(root, "Right Foot");

        Line($"  до ResetPose: таз Y={hips.position.y:F4}, стопа L Y={lf.position.y:F4}");
        rig.ResetPose();
        Line($"  после ResetPose: таз Y={hips.position.y:F4}, стопа L Y={lf.position.y:F4}");

        // проверить растяжение шарниров после ResetPose
        float maxSep = 0f; string worst = "-";
        foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
        {
            if (j.connectedBody == null) continue;
            Vector3 a = j.transform.TransformPoint(j.anchor);
            Vector3 b = j.connectedBody.transform.TransformPoint(j.connectedAnchor);
            float d = Vector3.Distance(a, b);
            if (d > maxSep) { maxSep = d; worst = j.name; }
        }
        Line($"  РАСТЯЖЕНИЕ шарниров после ResetPose: {maxSep:F4} м ({worst})");

        LockAll();
        Sim("всё Locked, после ResetPose", 120);

        // ---------- C. сравнить позу ----------
        Line("");
        Line("=== C. ПОЗА ДО/ПОСЛЕ ===");
        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();
        hips = Find(root, "Hips");
        lf = Find(root, "Left Foot");

        var before = new System.Collections.Generic.Dictionary<string, (Vector3, Quaternion)>();
        foreach (var n in new[] { "Hips", "Left leg", "Left Knee", "Left Foot", "Spine", "Chest" })
        {
            var t = Find(root, n);
            if (t != null) before[n] = (t.position, t.rotation);
        }
        rig.ResetPose();
        foreach (var kv in before)
        {
            var t = Find(root, kv.Key);
            if (t == null) continue;
            Line($"  {kv.Key,-12}: позиция Δ={Vector3.Distance(kv.Value.Item1, t.position) * 1000:F3} мм, " +
                 $"поворот Δ={Quaternion.Angle(kv.Value.Item2, t.rotation):F3}°");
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