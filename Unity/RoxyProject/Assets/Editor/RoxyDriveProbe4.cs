using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ФИНАЛЬНАЯ ДИАГНОСТИКА: может ли кость двигаться вообще,
/// и работает ли СВЕЖИЙ шарнир на тех же телах.
/// </summary>
public static class RoxyDriveProbe4
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe4.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 4")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 4  {DateTime.Now:HH:mm:ss}");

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
        var knee = foot.transform.parent;
        var krb = knee.GetComponent<Rigidbody>();

        // ---------- A. чистая физика: прямой момент ----------
        Line("");
        Line("=== A. ПРЯМОЙ МОМЕНТ (без шарниров) ===");
        foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
            UnityEngine.Object.DestroyImmediate(j);
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        Quaternion a0 = foot.localRotation;
        for (int i = 0; i < 60; i++)
        {
            frb.AddTorque(Vector3.right * 50f, ForceMode.Force);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        float raw = Quaternion.Angle(a0, foot.localRotation);
        Line($"  AddTorque 50 Н·м 1 с: поворот {raw:F2}°");
        Line($"  (если 0 — кость вообще не может вращаться)");

        // ---------- B. свежий шарнир на тех же телах ----------
        Line("");
        Line("=== B. СВЕЖИЙ ШАРНИР (те же тела) ===");
        foot.localRotation = a0;
        Physics.SyncTransforms();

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
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Quaternion b0 = foot.localRotation;
        nj.targetRotation = Quaternion.AngleAxis(20f, Vector3.right);
        float bmax = 0f;
        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            bmax = Mathf.Max(bmax, Quaternion.Angle(b0, foot.localRotation));
        }
        Line($"  свежий шарнир, цель 20°: поворот {bmax:F2}°");

        // ---------- C. сравнение со старой сценой ----------
        Line("");
        Line("=== C. СРАВНЕНИЕ С ИСХОДНОЙ СЦЕНОЙ ===");
        EditorSceneManager.OpenScene("Assets/Scenes/Stage12_Master.unity", OpenSceneMode.Single);
        var root12 = GameObject.Find("ROXY_MASTER");
        if (root12 != null)
        {
            int jc = root12.GetComponentsInChildren<ConfigurableJoint>(true).Length;
            int rbc = root12.GetComponentsInChildren<Rigidbody>(true).Length;
            Line($"  Stage12: шарниров={jc}, тел={rbc}");
        }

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