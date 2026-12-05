using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПЛЕЧО: ПРОСТОЙ ЗАМЕР ДОСТИЖИМОСТИ.
///
/// Прошлый тест путался в знаках (проекция на ось давала скачущий знак).
/// Здесь меряем просто: угол от позы покоя. Если сустав идёт в ЛЮБУЮ
/// сторону на 70+ градусов — значит привод достаточно силён, и предел
/// достижим.
/// </summary>
public static class RoxyShoulderProbe2
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/shoulder2.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Плечо: предел")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПЛЕЧО: ПРЕДЕЛ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("spring | maxForce | угол при цели -85 | угол при цели +85 | макс");

        foreach (var (sp, mf) in new[] {
            (5000f, 800f), (8000f, 1200f), (10000f, 1500f),
            (12000f, 1800f), (15000f, 2000f), (20000f, 2500f) })
        {
            var (a1, a2) = RunOne(sp, mf);
            Line($"{sp,6:F0} | {mf,8:F0} | {a1,17:F1}° | {a2,17:F1}° | {Mathf.Max(a1, a2),5:F1}°");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static (float, float) RunOne(float sp, float mf)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(false);
        mus.RestoreAll();
        Physics.SyncTransforms();

        RoxyMuscles.Muscle? target = null;
        foreach (var m in mus.All) if (m.bone == "Left Arm") { target = m; break; }
        if (target == null) return (0f, 0f);

        var mm = target.Value;
        var j = mm.joint;
        var t = j.transform;

        var d = j.slerpDrive;
        d.positionSpring = sp;
        d.positionDamper = sp * 0.1f;
        d.maximumForce = mf;
        j.slerpDrive = d;
        j.rotationDriveMode = RotationDriveMode.Slerp;

        // заморозить всё, КРОМЕ руки (плечо + локоть + кисть), чтобы мерить
        // только плечевой сустав. Раньше замораживал по имени "Left Arm" —
        // но это и есть само плечо, поэтому угол всегда был 0.
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            string n = rb.name;
            bool arm = n == "Left Arm" || n == "Left Elbow" || n == "Left Hand" ||
                       n.StartsWith("Left Index") || n.StartsWith("Left Middle") ||
                       n.StartsWith("Left Ring") || n.StartsWith("Left Pinky") ||
                       n.StartsWith("Left Thumb");
            if (arm) continue;
            rb.isKinematic = true;
        }
        Physics.SyncTransforms();

        var rest = t.localRotation;

        float Got(float angle)
        {
            j.targetRotation = Quaternion.AngleAxis(angle, mm.axisLocal);
            Physics.SyncTransforms();
            for (int i = 0; i < 90; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            float a = Quaternion.Angle(t.localRotation, rest);
            return a > 180f ? 360f - a : a;
        }

        float a1 = Got(-85f);
        float a2 = Got(85f);
        j.targetRotation = Quaternion.identity;
        return (a1, a2);
    }
}