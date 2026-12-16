using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ СПИНА НЕ ГНЁТСЯ — точечный разбор сустава.
///
/// ЗАМЕРЫ (limits_truth, muscle_dof): Spine при цели 35° даёт 0.0-0.4°.
/// Это не «слабая мышца», это «привод мёртв». Здесь печатаем всё, что может
/// быть причиной, и проверяем движение по шагам:
///   • ось привода (joint.axis) и совпадает ли с ней лимит;
///   • угловые лимиты (limit/lowerLimit/highLimit, angularXLimit);
///   • параметры всех трёх драйвов (spring/damper/force) и rotationDriveMode;
///   • что реально приходит в targetRotation и как меняется угол.
/// </summary>
public static class RoxySpineDriveProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\spine_drive.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[SPINE] " + s); }

    [MenuItem("Roxy/Спина: почему не гнётся")]
    public static void Run()
    {
        R.Clear();
        L($"# СПИНА/ГРУДЬ: РАЗБОР ПРИВОДА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        foreach (var name in new[] { "Spine", "Chest", "Neck", "Head", "Hips" })
        {
            var tr = Find(root, name);
            if (tr == null) { L($"{name}: кость не найдена"); continue; }
            var rb = tr.GetComponent<Rigidbody>();
            var j = tr.GetComponent<ConfigurableJoint>();
            L($"=== {name} ===");
            if (rb == null) { L("  Rigidbody НЕТ"); continue; }
            if (j == null) { L("  ConfigurableJoint НЕТ"); continue; }

            L($"  axis = {j.axis},  driveMode = {j.rotationDriveMode}");
            L($"  xDrive: spring {j.xDrive.positionSpring:F0} damper {j.xDrive.positionDamper:F0} " +
              $"force {j.xDrive.maximumForce:F0}");
            L($"  yDrive: spring {j.yDrive.positionSpring:F0} damper {j.yDrive.positionDamper:F0} " +
              $"force {j.yDrive.maximumForce:F0}");
            L($"  zDrive: spring {j.zDrive.positionSpring:F0} damper {j.zDrive.positionDamper:F0} " +
              $"force {j.zDrive.maximumForce:F0}");
            L($"  slerp : spring {j.slerpDrive.positionSpring:F0} damper {j.slerpDrive.positionDamper:F0} " +
              $"force {j.slerpDrive.maximumForce:F0}");
            L($"  lowAngularXLimit {j.lowAngularXLimit.limit:F1}  highAngularXLimit {j.highAngularXLimit.limit:F1}");
            L($"  angularYLimit {j.angularYLimit.limit:F1}  angularZLimit {j.angularZLimit.limit:F1}");
            L($"  configuredInWorldSpace={j.configuredInWorldSpace}  swapBodies={j.swapBodies}");
            L($"  connectedBody={(j.connectedBody != null ? j.connectedBody.name : "нет")}");

            // тест движения: цель +20° и смотрим угол по кадрам
            rig.SetFrozen(false);
            rig.ResetPose();
            mus.PrepareForStance();
            Physics.SyncTransforms();
            mus.SetActivation(name, 1f);
            mus.SetTarget(name, 20f);
            Physics.SyncTransforms();

            Quaternion rest = tr.localRotation;
            // ГЕОМЕТРИЧЕСКИЙ замер: куда смотрит кость относительно позы покоя.
            // Проекция на j.axis не годится: у Spine ось в сцене вертикальная,
            // а привод после исправления работает вокруг локальной X.
            Transform child = null;
            for (int c = 0; c < tr.childCount; c++)
                if (tr.GetChild(c).GetComponent<Rigidbody>() != null) { child = tr.GetChild(c); break; }
            Vector3 restDir = child != null ? (child.position - tr.position).normalized : Vector3.up;
            var sb = new StringBuilder();
            for (int i = 1; i <= 120; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                if (i % 30 != 0) continue;
                Vector3 dir = child != null ? (child.position - tr.position).normalized : Vector3.up;
                float ang = Vector3.Angle(restDir, dir);
                sb.Append($"t={i / 60f:F1}с:{ang:F1}° ");
            }
            L($"  ДВИЖЕНИЕ при цели 20°: {sb}");
            L("");
        }

        L("ЧТО ИСКАТЬ:");
        L("  если slerpDrive.force = 0 -> привод мёртв (RestoreAll не применился)");
        L("  если лимит 0/0 -> сустав зажат, любой target игнорируется");
        L("  если ось axis не совпадает с осью лимита -> гнётся не туда");

        Finish();
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
