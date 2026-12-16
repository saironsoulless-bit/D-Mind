using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ВОКРУГ КАКОЙ ОСИ РАБОТАЕТ ПРИВОД.
///
/// Замер dof_matrix показал: левые суставы не двигаются, правые частично,
/// колени мертвы. При этом RoxyMuscles.axisLocal = j.axis, а для бедра
/// j.axis = (-0.03,-1,0) — это ось ВДОЛЬ КОСТИ, то есть скрутка, а не
/// сгибание. Если так, сеть управляет СКРУТКОЙ вместо сгиба, и балансировать
/// физически не может.
///
/// Проверяем для каждого сустава: какая из трёх осей шарнира даёт реальное
/// движение дочерней кости в мире. Привод подаём тем же путём, что и сеть.
/// </summary>
public static class RoxyAxisCheck
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/axis_check.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Какая ось двигает сустав")]
    public static void Run()
    {
        R.Clear();
        Line($"# КАКАЯ ОСЬ ДВИГАЕТ СУСТАВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line($"{"сустав",-12} | {"j.axis",-22} | {"X(right)",9} | {"Y(up)",9} | {"Z(fwd)",9} | рабочая ось");
        Line("-------------|------------------------|-----------|-----------|-----------|-------------");

        foreach (var name in Joints)
        {
            var t = Find(root, name);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;

            float ax = TryDrive(rig, mus, t, j, Vector3.right);
            float ay = TryDrive(rig, mus, t, j, Vector3.up);
            float az = TryDrive(rig, mus, t, j, Vector3.forward);

            string best = ax >= ay && ax >= az ? "X (right)"
                        : (ay >= az ? "Y (up)" : "Z (forward)");

            Line($"{name,-12} | {j.axis,-22} | {ax,9:F1} | {ay,9:F1} | {az,9:F1} | {best}");

            // что использует сеть
            foreach (var m in mus.All)
            {
                if (m.bone != name) continue;
                bool sameAsAxis = Vector3.Dot(m.axisLocal, j.axis.normalized) > 0.9f;
                Line($"{"",-12} | сеть крутит вокруг {m.axisLocal} " +
                     $"({(sameAsAxis ? "совпадает с j.axis" : "НЕ j.axis")})");
                break;
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    /// <summary>Подать цель 40° вокруг оси jointBasis, вернуть фактический поворот кости.</summary>
    static float TryDrive(RagdollRig rig, RoxyMuscles mus, Transform t, ConfigurableJoint j,
                          Vector3 jointBasis)
    {
        // Тела ДОЛЖНЫ быть динамическими: привод не может двигать
        // kinematic-тело. Прошлая версия оставляла фиксатор включённым —
        // поэтому ВСЕ оси показывали 0.0°.
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        Physics.SyncTransforms();

        // базовое направление кости в мире
        Vector3 dir0 = (t.position - (t.parent != null ? t.parent.position : t.position)).normalized;

        j.rotationDriveMode = RotationDriveMode.Slerp;
        var d = j.slerpDrive;
        d.positionSpring = 100000f;
        d.positionDamper = 1500f;
        d.maximumForce = 8000f;
        j.slerpDrive = d;
        j.targetRotation = Quaternion.AngleAxis(40f, jointBasis);
        Physics.SyncTransforms();

        // короткое окно, чтобы кукла не успела упасть и не исказила замер
        for (int i = 0; i < 30; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        Vector3 dir1 = (t.position - (t.parent != null ? t.parent.position : t.position)).normalized;
        float moved = Vector3.Angle(dir0, dir1);

        j.targetRotation = Quaternion.identity;
        Physics.SyncTransforms();
        return moved;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}