using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 12: почему приводы не держат, хотя LOCKED держит.
/// Проверяет: реальный момент привода, режим rotationDriveMode,
/// и сравнивает Slerp с XYAndZ.
/// </summary>
public static class RoxyDriveProbe12
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe12.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 12")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 12 (режим привода)  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        var hips = Find(root, "Hips");
        var lf = Find(root, "Left Foot");
        var footJ = lf.GetComponent<ConfigurableJoint>();

        Line("");
        Line("=== ТЕКУЩИЙ РЕЖИМ ===");
        Line($"  rotationDriveMode={footJ.rotationDriveMode}");
        Line($"  angularXMotion={footJ.angularXMotion} Y={footJ.angularYMotion} Z={footJ.angularZMotion}");
        var d0 = footJ.slerpDrive;
        Line($"  slerp: spring={d0.positionSpring} damper={d0.positionDamper} maxF={d0.maximumForce}");
        var dx = footJ.xDrive;
        Line($"  xDrive: spring={dx.positionSpring} damper={dx.positionDamper} maxF={dx.maximumForce}");

        float Measure(int frames)
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            foreach (var m in mus.All) mus.SetTarget(m.bone, 0f);
            Physics.SyncTransforms();
            float h0 = hips.position.y;
            for (int i = 0; i < frames; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            return hips.position.y - h0;
        }

        Line("");
        Line("=== СРАВНЕНИЕ РЕЖИМОВ (2 с) ===");
        float dropSlerp = Measure(120);
        Line($"  Slerp (как сейчас): таз {(dropSlerp < 0 ? "упал" : "поднялся")} на {Mathf.Abs(dropSlerp):F4} м");

        // XYAndZ
        rig.ResetPose();
        foreach (var m in mus.All)
        {
            var j = m.joint;
            j.rotationDriveMode = RotationDriveMode.XYAndZ;
            var dxd = j.xDrive; dxd.positionSpring = m.spring; dxd.positionDamper = m.damper; dxd.maximumForce = m.maxForce; j.xDrive = dxd;
            var dyd = j.yDrive; dyd.positionSpring = m.spring; dyd.positionDamper = m.damper; dyd.maximumForce = m.maxForce; j.yDrive = dyd;
            var dzd = j.zDrive; dzd.positionSpring = m.spring; dzd.positionDamper = m.damper; dzd.maximumForce = m.maxForce; j.zDrive = dzd;
            j.targetRotation = Quaternion.identity;
        }
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        float h0b = hips.position.y;
        for (int i = 0; i < 120; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        float dropXY = hips.position.y - h0b;
        Line($"  XYAndZ: таз {(dropXY < 0 ? "упал" : "поднялся")} на {Mathf.Abs(dropXY):F4} м");

        Line("");
        Line("=== ПРОВЕРКА: держит ли привод ОДИН сустав под весом ===");
        // восстановить Slerp
        foreach (var m in mus.All)
        {
            var j = m.joint;
            j.rotationDriveMode = RotationDriveMode.Slerp;
            var sd = j.slerpDrive;
            sd.positionSpring = m.spring; sd.positionDamper = m.damper; sd.maximumForce = m.maxForce;
            j.slerpDrive = sd;
            j.targetRotation = Quaternion.identity;
        }
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        // отслеживаем угол стопы относительно старта
        Quaternion f0 = lf.localRotation;
        var kneeL = Find(root, "Left Knee");
        Quaternion k0 = kneeL.localRotation;
        Line("  кадр | стопа° | колено° | таз Y");
        for (int i = 0; i < 60; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i % 10 == 0)
                Line($"  {i,4} | {Quaternion.Angle(f0, lf.localRotation):F2} | " +
                     $"{Quaternion.Angle(k0, kneeL.localRotation):F2} | {hips.position.y:F4}");
        }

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