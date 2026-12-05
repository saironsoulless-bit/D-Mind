using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ СТОПЫ СКОЛЬЗЯТ НА 68 СМ.
///
/// Трение есть: пол 1.2/1.4, стопы 1.0, combine=Maximum.
/// Но стопа уезжает на 68 см за 4 секунды — это не трение, это ДВИЖЕНИЕ.
///
/// Гипотеза: стопа не стоит на полу, а ЛЕТИТ. Проверяем:
///   • высоту стопы над полом в каждый момент
///   • сколько стоп реально касается пола
///   • скорость стопы
/// </summary>
public static class RoxySlideProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/slide.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Почему стопы скользят")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОЧЕМУ СТОПЫ СКОЛЬЗЯТ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        mus.EnsureInit(); rig.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var floor = GameObject.Find("Floor");
        var fc = floor != null ? floor.GetComponent<Collider>() : null;
        float floorY = fc != null ? fc.bounds.max.y : 0f;
        Line($"пол: верх на Y={floorY:F3}");

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();

        var lf = Find(root, "Left Foot");
        var lfc = lf != null ? lf.GetComponent<Collider>() : null;
        var hips = rig.pelvis;

        Line("");
        Line("t | таз Y | стопа L Y | низ стопы | Vx стопы | Vy стопы | касание");
        Line("--|-------|-----------|-----------|----------|----------|--------");

        for (int i = 0; i < 180; i++)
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
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();

            if (i % 20 == 0 && lf != null)
            {
                var rb = lf.GetComponent<Rigidbody>();
                float bottom = lfc != null ? lfc.bounds.min.y : 0f;
                float gap = bottom - floorY;
                Line($"{i / 60f,4:F1} | {hips.position.y:F3} | {lf.position.y:F3} | " +
                     $"{gap * 100,7:F1} см | {rb.linearVelocity.x,7:F2} | " +
                     $"{rb.linearVelocity.y,7:F2} | {(gap < 0.01f ? "да" : "НЕТ")}");
            }
        }

        // проверить: есть ли у стопы Rigidbody и не кинематична ли она
        Line("");
        Line("=== СТОПА ===");
        if (lf != null)
        {
            var rb = lf.GetComponent<Rigidbody>();
            Line($"  Rigidbody: {(rb != null ? "есть" : "НЕТ")}");
            if (rb != null)
            {
                Line($"  масса: {rb.mass:F2} кг");
                Line($"  kinematic: {rb.isKinematic}");
                Line($"  drag: {rb.linearDamping:F2}, angularDrag: {rb.angularDamping:F2}");
            }
            var cols = lf.GetComponents<Collider>();
            Line($"  коллайдеров: {cols.Length}");
            foreach (var c in cols)
                Line($"    {c.GetType().Name}: enabled={c.enabled} bounds={c.bounds.size}");
        }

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