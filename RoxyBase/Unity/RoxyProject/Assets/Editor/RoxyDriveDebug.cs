using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ ПРИВОД НЕ ДВИГАЕТ СУСТАВ.
///
/// Тест достижимости пределов даёт «НЕТ» для всех суставов.
/// Значит targetRotation не работает. Возможные причины:
///   • rotationDriveMode = XYAndZ, а targetRotation работает только в Slerp
///   • углы зажимаются angularXMotion
///   • ось привода не та, в которой мы задаём поворот
/// </summary>
public static class RoxyDriveDebug
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_debug.log";

    [MenuItem("Roxy/Отладка привода")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Line($"# ОТЛАДКА ПРИВОДА  {DateTime.Now:HH:mm:ss}");

        rig.SetFrozen(true);
        mus.RestoreAll();
        Physics.SyncTransforms();

        // ВАЖНО: под фиксатором тела kinematic — привод не может их двигать,
        // поэтому угол всегда 0.00°. Снимаем фиксатор для проверки привода.
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        foreach (var nm in new[] { "Left leg", "Left Knee", "Left Foot", "Left Arm" })
        {
            var t = Find(root, nm);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;

            Line("");
            Line($"=== {nm} ===");
            Line($"  driveMode = {j.rotationDriveMode}");
            Line($"  slerpDrive: spring={j.slerpDrive.positionSpring:F0} " +
                 $"damper={j.slerpDrive.positionDamper:F0} maxF={j.slerpDrive.maximumForce:F0}");
            Line($"  axis = {j.axis}");
            Line($"  X={j.angularXMotion} Y={j.angularYMotion} Z={j.angularZMotion}");
            Line($"  limits: X[{j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}] " +
                 $"Y[±{j.angularYLimit.limit:F0}] Z[±{j.angularZLimit.limit:F0}]");

            // запомнить стартовый угол
            var rest = t.localRotation;
            Line($"  старт: localRotation={rest.eulerAngles}");

            // поставить цель 30° вокруг оси
            j.targetRotation = Quaternion.AngleAxis(30f, j.axis.normalized);
            Line($"  цель: {j.targetRotation.eulerAngles}");

            // прогнать физику
            for (int i = 0; i < 60; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                if (i == 10 || i == 30 || i == 59)
                    Line($"    кадр {i,2}: угол от старта = {Quaternion.Angle(t.localRotation, rest):F2}°");
            }

            // проверить: а если Slerp?
            j.rotationDriveMode = RotationDriveMode.Slerp;
            j.targetRotation = Quaternion.AngleAxis(30f, j.axis.normalized);
            for (int i = 0; i < 60; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            Line($"  после Slerp 1 с: угол = {Quaternion.Angle(t.localRotation, rest):F2}°");

            j.targetRotation = Quaternion.identity;
            j.rotationDriveMode = RotationDriveMode.XYAndZ;
        }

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