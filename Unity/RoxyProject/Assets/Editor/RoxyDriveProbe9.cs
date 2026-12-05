using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 9: куда именно уходит кукла при падении.
/// Проверяет, остаётся ли цепочка «стопа→колено→бедро→таз» собранной.
/// </summary>
public static class RoxyDriveProbe9
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe9.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 9")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 9 (куда падает)  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        var hips = Find(root, "Hips");
        var lLeg = Find(root, "Left leg");
        var lKnee = Find(root, "Left Knee");
        var lFoot = Find(root, "Left Foot");
        var floor = GameObject.Find("Floor");
        var fcol = floor != null ? floor.GetComponent<Collider>() : null;
        Line($"пол: {(fcol != null ? fcol.GetType().Name : "НЕТ")}, верх Y={fcol?.bounds.max.y:F3}");

        // заблокировать ноги
        foreach (var bone in new[] { "Left Foot", "Right Foot", "Left Knee", "Right Knee", "Left leg", "Right leg" })
        {
            var t = Find(root, bone);
            var j = t != null ? t.GetComponent<ConfigurableJoint>() : null;
            if (j == null) continue;
            j.angularXMotion = ConfigurableJointMotion.Locked;
            j.angularYMotion = ConfigurableJointMotion.Locked;
            j.angularZMotion = ConfigurableJointMotion.Locked;
        }

        rig.SetFrozen(false);
        Physics.SyncTransforms();

        Line("");
        Line("=== ДВИЖЕНИЕ ЦЕПОЧКИ (ноги заблокированы) ===");
        Line("кадр | Hips Y | Left leg Y | Left Knee Y | Left Foot Y | таз-бедро | бедро-колено | колено-стопа");
        for (int i = 0; i < 10; i++)
        {
            if (i > 0) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            float d1 = Vector3.Distance(hips.position, lLeg.position);
            float d2 = Vector3.Distance(lLeg.position, lKnee.position);
            float d3 = Vector3.Distance(lKnee.position, lFoot.position);
            Line($"{i,4} | {hips.position.y:F3} | {lLeg.position.y:F3} | {lKnee.position.y:F3} | " +
                 $"{lFoot.position.y:F3} | {d1:F3} | {d2:F3} | {d3:F3}");
        }

        Line("");
        Line("=== ЧТО ВООБЩЕ ДВИГАЕТСЯ (20 кадров) ===");
        // вернуть
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        var start = new System.Collections.Generic.Dictionary<string, Vector3>();
        foreach (var n in new[] { "Hips", "Left leg", "Left Knee", "Left Foot", "Right leg", "Spine", "Chest", "Head" })
        {
            var t = Find(root, n);
            if (t != null) start[n] = t.position;
        }
        for (int i = 0; i < 20; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var kv in start)
        {
            var t = Find(root, kv.Key);
            Line($"  {kv.Key,-12}: смещение {Vector3.Distance(kv.Value, t.position) * 100:F2} см");
        }

        // проверить, нет ли kinematic
        int kin = 0;
        foreach (var rb in rig.bodies) if (rb != null && rb.isKinematic) kin++;
        Line("");
        Line($"kinematic тел: {kin} из {rig.bodies.Length}");

        // проверить слой и коллизии с полом
        Line($"слой персонажа: {root.layer}, слой пола: {(floor != null ? floor.layer : -1)}");
        Line($"IgnoreLayerCollision(8,0) = {Physics.GetIgnoreLayerCollision(8, 0)}");
        Line($"IgnoreLayerCollision(8,8) = {Physics.GetIgnoreLayerCollision(8, 8)}");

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