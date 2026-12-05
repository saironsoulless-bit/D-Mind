using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 13: какие конфигурации держат стойку.
/// Сравнивает LOCKED (эталон) против разных наборов приводов.
/// </summary>
public static class RoxyDriveProbe13
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe13.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 13")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 13 (что держит)  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        var hips = Find(root, "Hips");
        var lf = Find(root, "Left Foot");

        var allJoints = root.GetComponentsInChildren<ConfigurableJoint>(true);

        void RestoreAllLimits()
        {
            foreach (var j in allJoints)
            {
                var nm = j.gameObject.name;
                // восстановить анатомические режимы
                if (nm.EndsWith("Knee"))
                {
                    j.angularXMotion = ConfigurableJointMotion.Limited;
                    j.angularYMotion = ConfigurableJointMotion.Locked;
                    j.angularZMotion = ConfigurableJointMotion.Locked;
                }
                else
                {
                    j.angularXMotion = ConfigurableJointMotion.Limited;
                    j.angularYMotion = ConfigurableJointMotion.Limited;
                    j.angularZMotion = ConfigurableJointMotion.Limited;
                }
                j.xMotion = ConfigurableJointMotion.Locked;
                j.yMotion = ConfigurableJointMotion.Locked;
                j.zMotion = ConfigurableJointMotion.Locked;
            }
        }

        float Run(string label, int frames, Action setup)
        {
            RestoreAllLimits();
            rig.ResetPose();
            mus.RestoreAll();
            setup?.Invoke();
            rig.SetFrozen(false);
            Physics.SyncTransforms();
            float h0 = hips.position.y;
            float minH = h0;
            for (int i = 0; i < frames; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                minH = Mathf.Min(minH, hips.position.y);
            }
            float drop = h0 - hips.position.y;
            Line($"  {label,-42}: таз {h0:F3}->{hips.position.y:F3} (мин {minH:F3}), " +
                 $"проседание {drop * 100,6:F1} см");
            return drop;
        }

        Line("");
        Line("=== СРАВНЕНИЕ (2 с) ===");

        // 0. эталон: всё locked
        Run("ЭТАЛОН: всё Locked", 120, () =>
        {
            foreach (var j in allJoints)
            {
                j.angularXMotion = ConfigurableJointMotion.Locked;
                j.angularYMotion = ConfigurableJointMotion.Locked;
                j.angularZMotion = ConfigurableJointMotion.Locked;
            }
        });

        // 1. только ноги заблокированы
        Run("Только ноги Locked", 120, () =>
        {
            foreach (var nm in new[] { "Left Foot", "Right Foot", "Left Knee", "Right Knee", "Left leg", "Right leg" })
            {
                var t = Find(root, nm);
                var j = t != null ? t.GetComponent<ConfigurableJoint>() : null;
                if (j == null) continue;
                j.angularXMotion = ConfigurableJointMotion.Locked;
                j.angularYMotion = ConfigurableJointMotion.Locked;
                j.angularZMotion = ConfigurableJointMotion.Locked;
            }
        });

        // 2. приводы только ног
        Run("Приводы только ног (остальное расслаблено)", 120, () =>
        {
            foreach (var m in mus.All)
            {
                bool leg = m.group == "ankle" || m.group == "knee" || m.group == "hip";
                var d = m.joint.slerpDrive;
                d.positionSpring = leg ? m.spring : 0f;
                d.positionDamper = leg ? m.damper : 0f;
                d.maximumForce = leg ? m.maxForce : 0f;
                m.joint.slerpDrive = d;
                m.joint.targetRotation = Quaternion.identity;
            }
        });

        // 3. приводы всех мышц
        Run("Приводы всех мышц", 120, () =>
        {
            foreach (var m in mus.All) m.joint.targetRotation = Quaternion.identity;
        });

        // 4. приводы ног + бедро с огромной силой
        Run("Приводы ног x10", 120, () =>
        {
            foreach (var m in mus.All)
            {
                bool leg = m.group == "ankle" || m.group == "knee" || m.group == "hip";
                var d = m.joint.slerpDrive;
                d.positionSpring = leg ? m.spring * 10f : 0f;
                d.positionDamper = leg ? m.damper * 10f : 0f;
                d.maximumForce = leg ? m.maxForce * 10f : 0f;
                m.joint.slerpDrive = d;
                m.joint.targetRotation = Quaternion.identity;
            }
        });

        // 5. проверить: реально ли привод поворачивает стопу к цели
        Line("");
        Line("=== ПРОВЕРКА ОТСЛЕЖИВАНИЯ ЦЕЛИ ===");
        RestoreAllLimits();
        rig.ResetPose();
        mus.RestoreAll();
        rig.SetFrozen(false);
        foreach (var rb in rig.bodies) if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        var fj = lf.GetComponent<ConfigurableJoint>();
        Quaternion a0 = lf.localRotation;
        Line($"  цель стопы 15°, axis={fj.axis}");
        mus.SetTarget("Left Foot", 15f);
        for (int i = 0; i < 60; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Line($"  стопа повернулась на {Quaternion.Angle(a0, lf.localRotation):F2}° (ожидание ~15°)");

        // 6. момент, который выдаёт привод
        Line("");
        Line("=== МОМЕНТ ПРИВОДА ===");
        var d2 = fj.slerpDrive;
        Line($"  spring={d2.positionSpring} maxF={d2.maximumForce}");
        Line($"  текущий угол от цели: {Quaternion.Angle(fj.targetRotation, Quaternion.identity):F2}°");
        Line($"  момент при 1° рассогласования: {d2.positionSpring * Mathf.Deg2Rad:F1} Н·м");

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