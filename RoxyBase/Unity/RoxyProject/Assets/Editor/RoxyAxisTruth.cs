using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПО КАКОЙ ОСИ КРУТИТСЯ СУСТАВ ПОД МОМЕНТОМ.
///
/// Замер моментом дал углы ~180° — это подозрительно много. Скорее всего
/// момент уводит кость не вокруг той оси, которую я считаю осью шарнира,
/// и я меряю скрутку вокруг чужой оси.
///
/// Проверяем прямо: прикладываем момент вокруг МИРОВОЙ оси X, потом Y, потом Z,
/// и для каждой смотрим, на сколько градусов реально повернулась кость
/// относительно родителя. Так видно, какая мировая ось даёт какое движение —
/// без предположений о j.axis.
/// </summary>
public static class RoxyAxisTruth
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/axis_truth.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = { "Left leg", "Left Knee", "Left Foot", "Spine" };

    [MenuItem("Roxy/По какой оси крутится сустав")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПО КАКОЙ ОСИ КРУТИТСЯ СУСТАВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Момент вокруг МИРОВОЙ оси X / Y / Z по очереди.");
        Line("Угол = полный поворот кости относительно родителя в градусах.");
        Line("");
        Line($"{"сустав",-11} | {"предел",-14} | {"момент X",9} | {"момент Y",9} | {"момент Z",9}");
        Line("------------|----------------|-----------|-----------|----------");

        foreach (var name in Joints)
        {
            float fx = Twist(name, Vector3.right);
            float fy = Twist(name, Vector3.up);
            float fz = Twist(name, Vector3.forward);

            string lim = LimitsOf(name);
            Line($"{name,-11} | {lim,-14} | {fx,9:F1} | {fy,9:F1} | {fz,9:F1}");
        }

        Line("");
        Line("Если угол везде большой — момент преодолевает предел, и анатомия");
        Line("не соблюдается. Если малый — предел работает, а прошлые замеры");
        Line("мерили не ту ось.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static string LimitsOf(string name)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var t = Find(root, name);
        if (t == null) return "?";
        var j = t.GetComponent<ConfigurableJoint>();
        if (j == null) return "?";
        return $"X {j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}";
    }

    static float Twist(string name, Vector3 worldAxis)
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

        if (rig.pelvis != null)
        {
            var p = rig.pelvis.GetComponent<Rigidbody>();
            if (p != null) p.isKinematic = true;
        }
        Physics.SyncTransforms();

        var t = Find(root, name);
        if (t == null || t.parent == null) return 0f;
        var j = t.GetComponent<ConfigurableJoint>();
        var rb = t.GetComponent<Rigidbody>();
        if (j == null || rb == null) return 0f;

        // снять привод
        var d = j.slerpDrive;
        d.positionSpring = 0f; d.positionDamper = 0f; d.maximumForce = 0f;
        j.slerpDrive = d;

        Quaternion start = t.rotation;
        Vector3 torque = worldAxis * (rb.mass * 300f);

        for (int i = 0; i < 150; i++)
        {
            rb.AddTorque(torque, ForceMode.Force);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        // ПОЛНЫЙ угол поворота кости — без проекций, их не обмануть
        return Quaternion.Angle(t.rotation, start);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}