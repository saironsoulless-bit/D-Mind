using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОШАГОВАЯ ДИАГНОСТИКА ПРИВОДА.
/// Проверяет по очереди: работает ли привод на одиночной паре тел,
/// не мешают ли Limit-режимы, не мешает ли цепочка.
/// </summary>
public static class RoxyDriveProbe2
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe2.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 2")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА ПРИВОДА 2  {DateTime.Now:HH:mm:ss}");

        var prev = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        var prevG = Physics.gravity;
        Physics.gravity = Vector3.zero;

        // ---------- A. чистая пара тел с ConfigurableJoint ----------
        Line("");
        Line("=== A. МИНИМАЛЬНАЯ ПАРА (не из сцены) ===");
        var parent = new GameObject("P");
        var prb = parent.AddComponent<Rigidbody>();
        prb.mass = 10f; prb.isKinematic = true;

        var child = new GameObject("C");
        child.transform.SetParent(parent.transform);
        child.transform.localPosition = new Vector3(0f, -0.3f, 0f);
        var crb = child.AddComponent<Rigidbody>();
        crb.mass = 5f;
        var cc = child.AddComponent<CapsuleCollider>();
        cc.radius = 0.05f; cc.height = 0.3f;

        var cj = child.AddComponent<ConfigurableJoint>();
        cj.connectedBody = prb;
        cj.autoConfigureConnectedAnchor = true;
        cj.axis = Vector3.right;
        cj.secondaryAxis = Vector3.up;
        cj.xMotion = ConfigurableJointMotion.Locked;
        cj.yMotion = ConfigurableJointMotion.Locked;
        cj.zMotion = ConfigurableJointMotion.Locked;
        cj.angularXMotion = ConfigurableJointMotion.Free;
        cj.angularYMotion = ConfigurableJointMotion.Free;
        cj.angularZMotion = ConfigurableJointMotion.Free;
        cj.rotationDriveMode = RotationDriveMode.Slerp;
        var d = cj.slerpDrive;
        d.positionSpring = 5000f; d.positionDamper = 100f; d.maximumForce = 500f;
        cj.slerpDrive = d;
        cj.targetRotation = Quaternion.identity;

        Physics.SyncTransforms();
        Quaternion s0 = child.transform.localRotation;

        cj.targetRotation = Quaternion.AngleAxis(30f, Vector3.right);
        float maxA = 0f;
        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            maxA = Mathf.Max(maxA, Quaternion.Angle(s0, child.transform.localRotation));
        }
        Line($"  angular Free + Slerp: повернулся на {maxA:F2}° (цель 30°)");

        // ---------- B. то же, но с Limited ----------
        cj.targetRotation = Quaternion.identity;
        child.transform.localRotation = s0;
        cj.angularXMotion = ConfigurableJointMotion.Limited;
        cj.angularYMotion = ConfigurableJointMotion.Limited;
        cj.angularZMotion = ConfigurableJointMotion.Limited;
        cj.lowAngularXLimit = new SoftJointLimit { limit = -10f };
        cj.highAngularXLimit = new SoftJointLimit { limit = 10f };
        cj.angularYLimit = new SoftJointLimit { limit = 10f };
        cj.angularZLimit = new SoftJointLimit { limit = 10f };
        Physics.SyncTransforms();
        cj.targetRotation = Quaternion.AngleAxis(8f, Vector3.right);
        maxA = 0f;
        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            maxA = Mathf.Max(maxA, Quaternion.Angle(s0, child.transform.localRotation));
        }
        Line($"  angular Limited(±10) + Slerp, цель 8°: повернулся на {maxA:F2}°");

        UnityEngine.Object.DestroyImmediate(parent);

        // ---------- C. реальная кость из сцены ----------
        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var mus = root.GetComponent<RoxyMuscles>();
        var rig = root.GetComponent<RagdollRig>();
        mus.EnsureInit(); rig.EnsureInit();
        rig.SetFrozen(false);
        mus.RestoreAll();

        Line("");
        Line("=== C. РЕАЛЬНАЯ КОСТЬ (Left Foot) ===");
        var foot = Find(root, "Left Foot");
        var fj = foot.GetComponent<ConfigurableJoint>();
        var frb = foot.GetComponent<Rigidbody>();
        var knee = foot.transform.parent;
        var krb = knee.GetComponent<Rigidbody>();

        Line($"  foot: kinematic={frb.isKinematic} mass={frb.mass:F3} constraints={frb.constraints}");
        Line($"  knee: kinematic={krb.isKinematic} mass={krb.mass:F3}");
        Line($"  joint connectedBody={(fj.connectedBody != null ? fj.connectedBody.name : "NULL")}");

        // проверим, сколько тел вообще не kinematic
        int kin = 0, nonkin = 0;
        foreach (var rb in rig.bodies) { if (rb.isKinematic) kin++; else nonkin++; }
        Line($"  тел: kinematic={kin}, активных={nonkin}");

        // погасить скорости
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        Quaternion f0 = foot.localRotation;
        mus.SetTarget("Left Foot", 20f);
        Physics.SyncTransforms();
        float fmax = 0f;
        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            fmax = Mathf.Max(fmax, Quaternion.Angle(f0, foot.localRotation));
        }
        Line($"  Left Foot с приводом: {fmax:F2}° (цель 20°)");

        // ---------- D. принудительно Free все оси у стопы ----------
        Line("");
        Line("=== D. ПРИНУДИТЕЛЬНО FREE У СТОПЫ ===");
        mus.SetTarget("Left Foot", 0f);
        foot.localRotation = f0;
        fj.angularXMotion = ConfigurableJointMotion.Free;
        fj.angularYMotion = ConfigurableJointMotion.Free;
        fj.angularZMotion = ConfigurableJointMotion.Free;
        Physics.SyncTransforms();
        mus.SetTarget("Left Foot", 20f);
        fmax = 0f;
        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            fmax = Mathf.Max(fmax, Quaternion.Angle(f0, foot.localRotation));
        }
        Line($"  Left Foot FREE: {fmax:F2}° (цель 20°)");

        // ---------- E. сколько момент реально выдаётся ----------
        Line("");
        Line("=== E. ПАРАМЕТРЫ ДРАЙВА У СТОПЫ ===");
        var dd = fj.slerpDrive;
        Line($"  spring={dd.positionSpring} damper={dd.positionDamper} maxForce={dd.maximumForce}");
        Line($"  rotationDriveMode={fj.rotationDriveMode}");
        Line($"  projectionMode={fj.projectionMode}");
        Line($"  breakForce={fj.breakForce} breakTorque={fj.breakTorque}");
        Line($"  enablePreprocessing={fj.enablePreprocessing}");
        Line($"  connectedMassScale={fj.connectedMassScale} massScale={fj.massScale}");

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