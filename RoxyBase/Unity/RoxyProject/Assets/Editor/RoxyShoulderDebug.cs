using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ ПЛЕЧО ДВИГАЕТСЯ СКАЧКАМИ.
///
/// Замер: spring 15000 → 93°, а 20000 → 3.7°. Это не физика мышцы, это
/// что-то блокирует. Проверяем:
///   • коллайдеры руки упираются в торс
///   • шарнир имеет projectionMode, который возвращает позу
///   • угловой предел срабатывает раньше
/// </summary>
public static class RoxyShoulderDebug
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/shoulder_debug.log";

    [MenuItem("Roxy/Отладка плеча")]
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

        Line($"# ОТЛАДКА ПЛЕЧА  {DateTime.Now:HH:mm:ss}");

        var t = Find(root, "Left Arm");
        var j = t.GetComponent<ConfigurableJoint>();
        var rb = t.GetComponent<Rigidbody>();

        Line("");
        Line("=== ШАРНИР ===");
        Line($"  масса руки: {rb.mass:F3} кг");
        Line($"  projectionMode = {j.projectionMode}");
        Line($"  projectionDistance = {j.projectionDistance}");
        Line($"  projectionAngle = {j.projectionAngle}");
        Line($"  axis = {j.axis}");
        Line($"  X={j.angularXMotion} [{j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}]");
        Line($"  Y={j.angularYMotion} [±{j.angularYLimit.limit:F0}]");
        Line($"  Z={j.angularZMotion} [±{j.angularZLimit.limit:F0}]");
        Line($"  driveMode = {j.rotationDriveMode}");
        Line($"  connectedBody = {(j.connectedBody != null ? j.connectedBody.name : "НЕТ")}");

        Line("");
        Line("=== КОЛЛАЙДЕРЫ ===");
        foreach (var c in t.GetComponents<Collider>())
            Line($"  {c.GetType().Name} enabled={c.enabled} bounds={c.bounds.size}");

        // отключить коллайдеры руки и проверить движение
        Line("");
        Line("=== ДВИЖЕНИЕ С КОЛЛАЙДЕРАМИ И БЕЗ ===");

        rig.SetFrozen(false);
        mus.RestoreAll();
        Physics.SyncTransforms();

        foreach (var rb2 in rig.bodies)
        {
            if (rb2 == null) continue;
            string n = rb2.name;
            bool arm = n == "Left Arm" || n == "Left Elbow" || n == "Left Hand" ||
                       n.StartsWith("Left Index") || n.StartsWith("Left Middle") ||
                       n.StartsWith("Left Ring") || n.StartsWith("Left Pinky") ||
                       n.StartsWith("Left Thumb");
            if (!arm) rb2.isKinematic = true;
        }
        Physics.SyncTransforms();

        foreach (bool collidersOn in new[] { true, false })
        {
            // сброс
            foreach (var c in t.GetComponents<Collider>()) c.enabled = collidersOn;

            var rest = t.localRotation;
            var d = j.slerpDrive;
            d.positionSpring = 12000f;
            d.positionDamper = 1200f;
            d.maximumForce = 1800f;
            j.slerpDrive = d;
            j.rotationDriveMode = RotationDriveMode.Slerp;

            j.targetRotation = Quaternion.AngleAxis(85f, Vector3.right);
            Physics.SyncTransforms();

            Line($"  коллайдеры={(collidersOn ? "ВКЛ" : "выкл")}:");
            for (int i = 0; i < 90; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                if (i == 10 || i == 30 || i == 89)
                {
                    float a = Quaternion.Angle(t.localRotation, rest);
                    Line($"    кадр {i,2}: {a:F2}°");
                }
            }
            j.targetRotation = Quaternion.identity;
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