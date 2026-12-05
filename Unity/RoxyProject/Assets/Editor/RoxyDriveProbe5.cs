using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Проверка гипотезы «тела спят». Прямой момент + WakeUp + линейная проверка.
/// </summary>
public static class RoxyDriveProbe5
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe5.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 5")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 5 (сон тел)  {DateTime.Now:HH:mm:ss}");

        var prev = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        var prevG = Physics.gravity;
        Physics.gravity = Vector3.zero;

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();
        rig.SetFrozen(false);

        var foot = Find(root, "Left Foot");
        var frb = foot.GetComponent<Rigidbody>();

        // ---------- A. состояние тел ----------
        Line("");
        Line("=== A. СОСТОЯНИЕ ТЕЛ ===");
        int sleeping = 0, awake = 0;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            if (rb.IsSleeping()) sleeping++; else awake++;
        }
        Line($"  спящих: {sleeping}, бодрых: {awake}");
        Line($"  foot: sleeping={frb.IsSleeping()} kinematic={frb.isKinematic} " +
             $"constraints={frb.constraints} detectCollisions={frb.detectCollisions}");
        Line($"  foot: maxAngularVelocity={frb.maxAngularVelocity} " +
             $"maxDepenetrationVelocity={frb.maxDepenetrationVelocity}");
        Line($"  foot: drag={frb.linearDamping} angularDrag={frb.angularDamping}");
        Line($"  Physics.sleepThreshold={Physics.sleepThreshold}");

        // ---------- B. линейное движение ----------
        Line("");
        Line("=== B. ЛИНЕЙНОЕ ДВИЖЕНИЕ (с WakeUp) ===");
        foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
            UnityEngine.Object.DestroyImmediate(j);
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.WakeUp(); }
        Physics.SyncTransforms();

        Vector3 p0 = foot.position;
        frb.linearVelocity = new Vector3(1f, 0f, 0f);
        for (int i = 0; i < 60; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        float moved = Vector3.Distance(p0, foot.position);
        Line($"  задана скорость 1 м/с на 1 с: смещение {moved:F3} м");

        // ---------- C. вращение моментом (с WakeUp) ----------
        Line("");
        Line("=== C. ВРАЩЕНИЕ МОМЕНТОМ (с WakeUp) ===");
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
        float raw = Quaternion.Angle(a0, foot.localRotation);
        Line($"  AddTorque 50 Н·м с WakeUp: поворот {raw:F2}°");
        Line($"  angularVelocity после: {frb.angularVelocity.magnitude:F3} рад/с");

        // ---------- D. прямое задание угловой скорости ----------
        Line("");
        Line("=== D. ПРЯМАЯ УГЛОВАЯ СКОРОСТЬ ===");
        foot.localRotation = a0;
        frb.angularVelocity = Vector3.zero;
        Physics.SyncTransforms();
        Quaternion d0 = foot.localRotation;
        frb.WakeUp();
        frb.angularVelocity = Vector3.right * 3f;
        for (int i = 0; i < 60; i++) { frb.WakeUp(); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        float dv = Quaternion.Angle(d0, foot.localRotation);
        Line($"  angularVelocity=3 рад/с 1 с: поворот {dv:F2}° (ожидается ~172°)");

        // ---------- E. свежий шарнир с WakeUp ----------
        Line("");
        Line("=== E. СВЕЖИЙ ШАРНИР + WakeUp ===");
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
        Quaternion e0 = foot.localRotation;
        nj.targetRotation = Quaternion.AngleAxis(20f, Vector3.right);
        float emax = 0f;
        for (int i = 0; i < 120; i++)
        {
            foreach (var rb in rig.bodies) if (rb != null) rb.WakeUp();
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            emax = Mathf.Max(emax, Quaternion.Angle(e0, foot.localRotation));
        }
        Line($"  шарнир с WakeUp, цель 20°: поворот {emax:F2}°");

        Physics.gravity = prevG;
        Physics.simulationMode = prev;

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