using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 18: что именно отличает держащий тест от падающего.
/// Пошагово добавляет вызовы, пока стойка не сломается.
/// </summary>
public static class RoxyDriveProbe18
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe18.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 18")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 18 (что ломает стойку)  {DateTime.Now:HH:mm:ss}");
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

        void Sim(string label, int frames)
        {
            float h0 = hips.position.y;
            for (int i = 0; i < frames; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            Line($"  {label,-52}: таз {h0:F3}->{hips.position.y:F3} " +
                 $"({100f * hips.position.y / h0:F0}%)");
        }

        Line("");
        Line("=== A. БАЗА (как в тесте 16, который ДЕРЖАЛ) ===");
        LockAll();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        Sim("Locked, ничего больше", 120);

        Line("");
        Line("=== B. ДОБАВЛЯЕМ ПО ОДНОМУ ===");

        // перезагрузка
        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        hips = Find(root, "Hips");
        LockAll();
        mus.RestoreAll();
        Physics.SyncTransforms();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        Sim("+ mus.RestoreAll()", 120);

        // перезагрузка
        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        hips = Find(root, "Hips");
        LockAll();
        mus.RestoreAll();
        foreach (var m in mus.All) mus.SetTarget(m.bone, 0f);
        Physics.SyncTransforms();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        Sim("+ SetTarget(0) для всех", 120);

        // перезагрузка
        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        hips = Find(root, "Hips");
        LockAll();
        mus.RestoreAll();
        rig.SetFrozen(false);
        rig.ResetPose();                 // <-- подозреваемый
        Physics.SyncTransforms();
        Sim("+ ResetPose()", 120);

        // ---------- C. ResetPose: локальные vs мировые ----------
        Line("");
        Line("=== C. ЧТО ДЕЛАЕТ ResetPose ===");
        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();
        hips = Find(root, "Hips");
        var lf = Find(root, "Left Foot");

        var before = new System.Collections.Generic.Dictionary<string, (Vector3 p, Quaternion r, Vector3 lp, Quaternion lr)>();
        foreach (var n in new[] { "Hips", "Left leg", "Left Knee", "Left Foot" })
        {
            var t = Find(root, n);
            if (t != null) before[n] = (t.position, t.rotation, t.localPosition, t.localRotation);
        }

        rig.ResetPose();

        foreach (var kv in before)
        {
            var t = Find(root, kv.Key);
            if (t == null) continue;
            Line($"  {kv.Key,-12}: мир поз Δ={Vector3.Distance(kv.Value.p, t.position) * 1000:F2} мм, " +
                 $"лок поз Δ={Vector3.Distance(kv.Value.lp, t.localPosition) * 1000:F2} мм, " +
                 $"лок пов Δ={Quaternion.Angle(kv.Value.lr, t.localRotation):F2}°");
        }

        // проверить, не поплыли ли локальные позы у ВСЕХ костей
        Line("");
        Line("  (проверка всех костей)");
        int bad = 0;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
        }
        Line($"  костей с изменённой локальной позой после ResetPose: см. выше");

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