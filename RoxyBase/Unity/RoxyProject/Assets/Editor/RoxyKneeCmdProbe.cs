using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyKneeCmdProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\knee_cmd.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[KCMD] " + s); }

    [MenuItem("Roxy/Колено: почему команда не гнёт")]
    public static void Run()
    {
        R.Clear();
        L($"# КОЛЕНО: КОМАНДА НЕ ГНЁТ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        var knee = Find(root, "Left Knee");
        var j = knee.GetComponent<ConfigurableJoint>();
        L($"ось привода knee = {j.axis}");
        L($"лимиты: lowAngularX {j.lowAngularXLimit.limit:F1}, highAngularX {j.highAngularXLimit.limit:F1}, " +
          $"angularY {j.angularYLimit.limit:F1}, angularZ {j.angularZLimit.limit:F1}");
        L($"драйв: spring {j.slerpDrive.positionSpring:F0}, maxForce {j.slerpDrive.maximumForce:F0}");
        L($"connectedBody = {(j.connectedBody != null ? j.connectedBody.name : "нет")}");
        L($"constrained axes: {j.angularXMotion}/{j.angularYMotion}/{j.angularZMotion}");
        L("");

        // цели по разным знакам, с активацией 1
        foreach (float t in new[] { -10f, -20f, -40f })
        {
            rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
            Physics.SyncTransforms();
            bal.SetStanceWidth(0.25f);
            foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
            for (int k = 0; k < 6; k++) mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], 0f, 0f);
            Physics.SyncTransforms();
            float before = Angle(root, "Left Knee");
            mus.SetActivation("Left Knee", 1f);
            // ТОЧНО ТАК ЖЕ, КАК ДЕЛАЕТ АГЕНТ: знак колена флипается (действие + = сгиб)
            mus.SetTarget2D("Left Knee", -t, 0f);
            Physics.SyncTransforms();
            float w0 = j.currentTorque.magnitude;
            for (int i = 0; i < 60; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            float after = Angle(root, "Left Knee");
            L($"цель {t,5:F0}°: угол {before:F1}° -> {after:F1}° (изменение {after - before:+0.0;-0.0}°), " +
              $"torque0={w0:F1}, torque_now={j.currentTorque.magnitude:F1}, targetRot={j.targetRotation.eulerAngles}");
        }
        Finish();
    }
    static float Angle(GameObject root, string knee)
    {
        var tr = Find(root, knee); if (tr == null) return 0f;
        var parent = tr.parent; var child = tr.childCount > 0 ? tr.GetChild(0) : null;
        if (parent == null || child == null) return 0f;
        return Vector3.Angle(tr.position - parent.position, child.position - tr.position);
    }
    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
