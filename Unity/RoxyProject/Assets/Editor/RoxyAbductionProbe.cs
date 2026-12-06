using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// КАКАЯ ОСЬ ОТВОДИТ БЕДРО В СТОРОНУ.
///
/// Замер axis_check: у бедра j.axis = (-0.03,-1,0) — вертикаль вдоль кости.
/// RoxyMuscles крутит именно вокруг неё, то есть СКРУТКУ, а не отведение.
///
/// Чтобы выбрать верную ось, меряем ГЛАВНОЕ: насколько таз смещается ВБОК (X)
/// при повороте бедра вокруг каждой из трёх осей шарнира. Отведение — та
/// ось, что даёт максимальное боковое смещение таза.
/// </summary>
public static class RoxyAbductionProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/abduction.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Какая ось отводит бедро")]
    public static void Run()
    {
        R.Clear();
        Line($"# КАКАЯ ОСЬ ОТВОДИТ БЕДРО  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Меряем боковое смещение ТАЗА при повороте бедра вокруг каждой оси.");
        Line("Отведение = максимальное смещение по X.");
        Line("");
        Line($"{"кость",-12} | {"ось X (right)",15} | {"ось Y (up)",15} | {"ось Z (fwd)",15} | отведение");
        Line("-------------|-----------------|-----------------|-----------------|----------");

        foreach (var name in new[] { "Left leg", "Right leg", "Left Foot", "Right Foot" })
        {
            var res = new float[3];
            var names = new[] { "X(right)", "Y(up)", "Z(fwd)" };
            var axes = new[] { Vector3.right, Vector3.up, Vector3.forward };

            for (int a = 0; a < 3; a++)
                res[a] = TryAxis(name, axes[a]);

            int best = 0;
            for (int a = 1; a < 3; a++) if (Mathf.Abs(res[a]) > Mathf.Abs(res[best])) best = a;

            Line($"{name,-12} | {res[0] * 100,13:F2}см | {res[1] * 100,13:F2}см | " +
                 $"{res[2] * 100,13:F2}см | {names[best]}");
        }

        Line("");
        Line("Если отведение даёт НЕ та ось, вокруг которой крутит RoxyMuscles");
        Line("(j.axis, обычно Y), значит сеть физически не может переносить вес.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    /// <summary>Повернуть кость на 30° вокруг оси jointBasis, вернуть смещение таза по X.</summary>
    static float TryAxis(string boneName, Vector3 jointBasis)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        var t = Find(root, boneName);
        if (t == null) return 0f;
        var j = t.GetComponent<ConfigurableJoint>();
        if (j == null) return 0f;

        float x0 = rig.pelvis != null ? rig.pelvis.position.x : 0f;

        j.rotationDriveMode = RotationDriveMode.Slerp;
        var d = j.slerpDrive;
        d.positionSpring = 80000f; d.positionDamper = 1200f; d.maximumForce = 6000f;
        j.slerpDrive = d;
        j.targetRotation = Quaternion.AngleAxis(30f, jointBasis);
        Physics.SyncTransforms();

        // короткое окно: кукла не успевает упасть и исказить замер
        for (int i = 0; i < 20; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        float x1 = rig.pelvis != null ? rig.pelvis.position.x : 0f;
        return x1 - x0;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}