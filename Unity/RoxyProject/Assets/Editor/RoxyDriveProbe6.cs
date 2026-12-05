using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 6: проверяет порядок «OpenScene → simulationMode».
/// Гипотеза: открытие сцены сбрасывает режим симуляции в FixedUpdate,
/// после чего Physics.Simulate() ничего не делает.
/// </summary>
public static class RoxyDriveProbe6
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe6.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 6")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 6 (порядок режима)  {DateTime.Now:HH:mm:ss}");

        // ---- 1. режим ДО открытия сцены ----
        Physics.simulationMode = SimulationMode.Script;
        Line("");
        Line($"1. до OpenScene: simulationMode={Physics.simulationMode}");

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        Line($"   после OpenScene: simulationMode={Physics.simulationMode}   <-- если FixedUpdate, гипотеза верна");

        // ---- 2. явно ставим Script ПОСЛЕ открытия ----
        Physics.simulationMode = SimulationMode.Script;
        Line($"   после явной установки: simulationMode={Physics.simulationMode}");

        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();
        rig.SetFrozen(false);

        // убрать все шарниры — чистая проверка движения
        foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
            UnityEngine.Object.DestroyImmediate(j);

        var foot = Find(root, "Left Foot");
        var frb = foot.GetComponent<Rigidbody>();

        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.WakeUp(); }
        Physics.SyncTransforms();

        // ---- 3. контроль: линейное движение ----
        Vector3 p0 = foot.position;
        frb.linearVelocity = new Vector3(1f, 0f, 0f);
        for (int i = 0; i < 60; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        float moved = Vector3.Distance(p0, foot.position);
        Line("");
        Line($"2. контроль: скорость 1 м/с на 1 с → смещение {moved:F3} м " +
             $"{(moved > 0.5f ? "ФИЗИКА РАБОТАЕТ" : "ФИЗИКА НЕ ИДЁТ")}");
        Line($"   simulationMode сейчас: {Physics.simulationMode}");
        Line($"   fixedDeltaTime: {Time.fixedDeltaTime}");

        // ---- 4. вращение моментом ----
        frb.linearVelocity = Vector3.zero;
        frb.angularVelocity = Vector3.zero;
        Physics.SyncTransforms();
        Quaternion a0 = foot.localRotation;
        for (int i = 0; i < 60; i++)
        {
            frb.WakeUp();
            frb.AddTorque(Vector3.right * 50f, ForceMode.Force);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        Line($"3. момент 50 Н·м 1 с → поворот {Quaternion.Angle(a0, foot.localRotation):F2}°");

        // ---- 5. шарнир с приводом (свежий) ----
        foot.localRotation = a0;
        Physics.SyncTransforms();
        var knee = foot.transform.parent;
        var krb = knee.GetComponent<Rigidbody>();

        var nj = foot.gameObject.AddComponent<ConfigurableJoint>();
        nj.connectedBody = krb;
        nj.autoConfigureConnectedAnchor = true;
        nj.axis = Vector3.right;
        nj.secondaryAxis = Vector3.up;
        nj.xMotion = ConfigurableJointMotion.Locked;
        nj.yMotion = ConfigurableJointMotion.Locked;
        nj.zMotion = ConfigurableJointMotion.Locked;
        nj.angularXMotion = ConfigurableJointMotion.Free;
        nj.angularYMotion = ConfigurableJointMotion.Free;
        nj.angularZMotion = ConfigurableJointMotion.Free;
        nj.rotationDriveMode = RotationDriveMode.Slerp;
        var d = nj.slerpDrive;
        d.positionSpring = 5000f; d.positionDamper = 100f; d.maximumForce = 500f;
        nj.slerpDrive = d;
        nj.targetRotation = Quaternion.identity;
        Physics.SyncTransforms();

        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.WakeUp(); }
        Quaternion b0 = foot.localRotation;
        nj.targetRotation = Quaternion.AngleAxis(20f, Vector3.right);
        float bmax = 0f;
        for (int i = 0; i < 120; i++)
        {
            foreach (var rb in rig.bodies) if (rb != null) rb.WakeUp();
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            bmax = Mathf.Max(bmax, Quaternion.Angle(b0, foot.localRotation));
        }
        Line($"4. свежий шарнир, цель 20° → поворот {bmax:F2}° " +
             $"{(bmax > 2f ? "ПРИВОД РАБОТАЕТ" : "ПРИВОД НЕ РАБОТАЕТ")}");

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