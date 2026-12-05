using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 11: держится ли кукла, если ВСЕ суставы жёстко заблокированы
/// и опора корректна. Если и тогда падает — проблема в геометрии/опоре,
/// а не в мышцах.
/// </summary>
public static class RoxyDriveProbe11
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe11.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 11")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 11 (жёсткая стойка)  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        var hips = Find(root, "Hips");
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        var floor = GameObject.Find("Floor");
        var fcol = floor.GetComponent<Collider>();

        Line("");
        Line("=== СТАРТ ===");
        Line($"  таз Y={hips.position.y:F4}");
        Line($"  стопа L Y={lf.position.y:F4}, коллайдер min.y={lf.GetComponent<Collider>()?.bounds.min.y:F4}");
        Line($"  стопа R Y={rf.position.y:F4}");
        Line($"  пол max.y={fcol.bounds.max.y:F4}");

        // ---------- A. заблокировать ВСЁ ----------
        Line("");
        Line("=== A. ВСЕ СУСТАВЫ LOCKED ===");
        int locked = 0;
        foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
        {
            j.angularXMotion = ConfigurableJointMotion.Locked;
            j.angularYMotion = ConfigurableJointMotion.Locked;
            j.angularZMotion = ConfigurableJointMotion.Locked;
            j.xMotion = ConfigurableJointMotion.Locked;
            j.yMotion = ConfigurableJointMotion.Locked;
            j.zMotion = ConfigurableJointMotion.Locked;
            locked++;
        }
        Line($"  заблокировано шарниров: {locked}");

        rig.SetFrozen(false);
        Physics.SyncTransforms();

        Line("  кадр | таз Y | стопа L Y | стопа R Y");
        for (int i = 0; i < 30; i++)
        {
            if (i > 0) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            if (i % 5 == 0 || i < 5)
                Line($"  {i,4} | {hips.position.y:F4} | {lf.position.y:F4} | {rf.position.y:F4}");
        }

        // ---------- B. смещение ЦМ в старте ----------
        Line("");
        Line("=== B. ГЕОМЕТРИЯ СТОЙКИ ===");
        Vector3 com = Vector3.zero; float m = 0f;
        foreach (var rb in rig.bodies) if (rb != null) { com += rb.worldCenterOfMass * rb.mass; m += rb.mass; }
        com /= m;
        Vector3 support = (lf.position + rf.position) * 0.5f;
        Line($"  ЦМ=({com.x:F3},{com.y:F3},{com.z:F3})  масса={m:F1}");
        Line($"  опора=({support.x:F3},{support.y:F3},{support.z:F3})");
        Line($"  ЦМ над опорой по горизонтали: X={com.x - support.x:F3} Z={com.z - support.z:F3}");
        Line($"  высота ЦМ над опорой: {com.y - support.y:F3} м");

        // ---------- C. включить гравитацию и посмотреть на опрокидывание ----------
        Line("");
        Line("=== C. ОПРОКИДЫВАНИЕ (что наклоняется первым) ===");
        var pelvis = Find(root, "Hips");
        Line($"  наклон таза: up={pelvis.up}");
        float tiltFwd = Vector3.Dot(pelvis.up, Vector3.forward) * Mathf.Rad2Deg;
        float tiltSide = Vector3.Dot(pelvis.up, Vector3.right) * Mathf.Rad2Deg;
        Line($"  наклон: вперёд={tiltFwd:F2}°, вбок={tiltSide:F2}°");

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