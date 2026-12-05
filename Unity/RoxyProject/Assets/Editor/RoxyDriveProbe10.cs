using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 10: проседание сквозь пол и слои.
/// </summary>
public static class RoxyDriveProbe10
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe10.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 10")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 10 (проседание)  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        var hips = Find(root, "Hips");
        var floor = GameObject.Find("Floor");
        var fcol = floor.GetComponent<Collider>();

        Line("");
        Line("=== СЛОИ ===");
        Line($"  root.layer={root.layer}");
        int l8 = 0, l0 = 0;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        { if (t.gameObject.layer == 8) l8++; else if (t.gameObject.layer == 0) l0++; }
        Line($"  костей на слое 8: {l8}, на слое 0: {l0}");
        Line($"  Floor.layer={floor.layer}, BoxCollider enabled={fcol.enabled}");
        Line($"  bounds пола: min={fcol.bounds.min} max={fcol.bounds.max}");
        Line($"  IgnoreCollision(8,0)={Physics.GetIgnoreLayerCollision(8, 0)}");

        // ---------- A. фиксатор: проседает ли стоя? ----------
        Line("");
        Line("=== A. ФИКСАТОР ВКЛЮЧЁН (должна стоять намертво) ===");
        rig.SetFrozen(true);
        Physics.SyncTransforms();
        float f0 = lf.position.y, h0 = hips.position.y;
        for (int i = 0; i < 120; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Line($"  стопа: {f0:F5} -> {lf.position.y:F5}");
        Line($"  таз:   {h0:F5} -> {hips.position.y:F5}");

        // ---------- B. без фиксатора, ноги заблокированы ----------
        Line("");
        Line("=== B. БЕЗ ФИКСАТОРА, НОГИ LOCKED (20 кадров) ===");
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
        for (int i = 0; i < 20; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            Line($"  {i,2}: стопаL Y={lf.position.y:F5} стопаR Y={rf.position.y:F5} таз Y={hips.position.y:F5}");
        }

        // ---------- C. есть ли контакт стопы с полом ----------
        Line("");
        Line("=== C. КОНТАКТ СТОПЫ С ПОЛОМ ===");
        var fcolL = lf.GetComponent<Collider>();
        Line($"  коллайдеров на Left Foot: {lf.GetComponents<Collider>().Length}");
        foreach (var c in lf.GetComponents<Collider>())
            Line($"    {c.GetType().Name}: enabled={c.enabled} bounds.min.y={c.bounds.min.y:F5}");
        Line($"  низ пола (max.y): {fcol.bounds.max.y:F5}");
        float gap = fcolL.bounds.min.y - fcol.bounds.max.y;
        Line($"  зазор стопа-пол: {gap * 1000:F2} мм");

        // ---------- D. из чего состоит кукла: сколько тел имеют коллайдер ----------
        Line("");
        Line("=== D. СОСТАВ ===");
        int withCol = 0, noCol = 0;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            if (rb.GetComponent<Collider>() != null) withCol++; else noCol++;
        }
        Line($"  тел с коллайдером: {withCol}, без: {noCol}");
        Line($"  всего тел: {rig.bodies.Length}");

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