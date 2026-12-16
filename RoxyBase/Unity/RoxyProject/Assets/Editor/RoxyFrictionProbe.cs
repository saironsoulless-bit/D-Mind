using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТРЕНИЕ СТОП О ПОЛ.
///
/// Без трения стопы скользят, и никакой момент в голеностопе не удержит
/// стойку: нога просто уезжает. Это объяснило бы, почему кукла стоит
/// секунду-две и падает.
///
/// Проверяем физические материалы пола и стоп, а также практический тест:
/// толкаем куклу горизонтально и смотрим, скользит ли стопа.
/// </summary>
public static class RoxyFrictionProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/friction.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Трение")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТРЕНИЕ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        Line("");
        Line("=== МАТЕРИАЛЫ ===");
        var floor = GameObject.Find("Floor");
        if (floor != null)
        {
            var fc = floor.GetComponent<Collider>();
            var mat = fc != null ? fc.sharedMaterial : null;
            Line($"пол: материал={(mat != null ? mat.name : "НЕТ")} " +
                 $"friction={(mat != null ? mat.dynamicFriction : -1):F2}/{(mat != null ? mat.staticFriction : -1):F2} " +
                 $"combine={(mat != null ? mat.frictionCombine.ToString() : "-")}");
        }
        else Line("пол не найден по имени Floor");

        Line("");
        Line($"{"кость",-14} | материал | friction | combine");
        foreach (var nm in new[] { "Left Foot", "Right Foot", "Left Toe", "Right Toe", "Hips" })
        {
            var t = Find(root, nm);
            if (t == null) continue;
            var cols = t.GetComponents<Collider>();
            if (cols.Length == 0) { Line($"{nm,-14} | нет коллайдера"); continue; }
            var c = cols[0];
            var mat = c.sharedMaterial;
            Line($"{nm,-14} | {(mat != null ? mat.name : "НЕТ")} | " +
                 $"{(mat != null ? mat.dynamicFriction : -1):F2} | " +
                 $"{(mat != null ? mat.frictionCombine.ToString() : "-")}");
        }

        Line("");
        Line("=== ПРАКТИЧЕСКИЙ ТЕСТ: СКОЛЬЖЕНИЕ ===");
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        mus.EnsureInit(); body.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();

        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        Vector3 lf0 = lf != null ? lf.position : Vector3.zero;
        Vector3 rf0 = rf != null ? rf.position : Vector3.zero;
        var hips = rig.pelvis;
        float h0 = hips.position.y;

        // держим мышцами и толкаем вбок
        for (int i = 0; i < 240; i++)
        {
            foreach (var m in mus.All)
            {
                var j = m.joint;
                if (j == null) continue;
                j.rotationDriveMode = RotationDriveMode.Slerp;
                var d = j.slerpDrive;
                d.positionSpring = RoxyMuscles.SpringFor(m.group);
                d.positionDamper = RoxyMuscles.DamperFor(m.group);
                d.maximumForce = RoxyMuscles.ForceFor(m.group);
                j.slerpDrive = d;
                j.targetRotation = Quaternion.identity;
            }

            if (i == 60)
            {
                var chest = Find(root, "Chest");
                var rb = chest != null ? chest.GetComponent<Rigidbody>() : null;
                if (rb != null) rb.AddForce(Vector3.right * 80f, ForceMode.Force);
            }

            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        float slideL = lf != null ? Vector3.Distance(
            new Vector3(lf.position.x, 0, lf.position.z),
            new Vector3(lf0.x, 0, lf0.z)) : 0f;
        float slideR = rf != null ? Vector3.Distance(
            new Vector3(rf.position.x, 0, rf.position.z),
            new Vector3(rf0.x, 0, rf0.z)) : 0f;

        Line($"  стопа L сдвинулась: {slideL * 100:F1} см");
        Line($"  стопа R сдвинулась: {slideR * 100:F1} см");
        Line($"  высота таза: {100f * hips.position.y / h0:F0}%");
        Line("");
        Line($"{(slideL > 0.03f || slideR > 0.03f ? "СТОПЫ СКОЛЬЗЯТ — трение мало" : "стопы держатся")}");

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