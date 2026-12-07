using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// МОЖЕТ ЛИ ШЕЯ ВЫПРЯМИТЬ ГОЛОВУ.
///
/// ЗАМЕР (spine_audit): голова отклонена от вертикали на 11-21°, хотя спина
/// держится 3.3°. Заказчик: «шея всё-таки расслаблена, голова висит так же,
/// как висел торс».
///
/// Проверяем: если подать шее и голове цель «прямо» с разной силой —
/// выпрямятся ли они физически? Или веса головы 3.86 кг на рычаге 0.385 м
/// не хватает любой доступной силы?
/// </summary>
public static class RoxyNeckStrength
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/neck_strength.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Может ли шея выпрямить голову")]
    public static void Run()
    {
        R.Clear();
        Line($"# СИЛА ШЕИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        // РАЗНЫЕ ВАРИАНТЫ: держим торс жёстко, шею пробуем с разной силой
        Line($"{"сила шеи",10} | {"spring",8} | {"голова от верт.",18} | {"наклон таз→грудь",16} | вердикт");
        Line("-----------|----------|--------------------|------------------|--------");

        foreach (float f in new[] { 500f, 1500f, 4000f, 10000f, 25000f })
        {
            // сброс
            rig.SetFrozen(true);
            mus.PrepareForStance();
            rig.ResetPose();
            rig.SetFrozen(false);
            Physics.SyncTransforms();
            mus.RelaxAll();
            Physics.SyncTransforms();
            rig.ResetPose();
            Physics.SyncTransforms();

            // торс держим жёстко и прямо
            foreach (var nm in new[] { "Spine", "Chest" })
            {
                var t = Find(root, nm);
                if (t == null) continue;
                var j = t.GetComponent<ConfigurableJoint>();
                j.rotationDriveMode = RotationDriveMode.Slerp;
                j.targetRotation = Quaternion.identity;
                var d = j.slerpDrive;
                d.positionSpring = 30000f; d.positionDamper = 900f; d.maximumForce = 20000f;
                j.slerpDrive = d;
            }
            // шею и голову — цель «прямо», заданная сила
            foreach (var nm in new[] { "Neck", "Head" })
            {
                var t = Find(root, nm);
                if (t == null) continue;
                var j = t.GetComponent<ConfigurableJoint>();
                j.rotationDriveMode = RotationDriveMode.Slerp;
                j.targetRotation = Quaternion.identity;
                var d = j.slerpDrive;
                d.positionSpring = f * 8f; d.positionDamper = 900f; d.maximumForce = f;
                j.slerpDrive = d;
            }

            for (int i = 0; i < 240; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            var hd = Find(root, "Head");
            var nk = Find(root, "Neck");
            var ch = Find(root, "Chest");
            Vector3 hv = hd.position - nk.position;
            float headTilt = hv.sqrMagnitude > 1e-6f ? Vector3.Angle(hv, Vector3.up) : -1f;
            Vector3 bv = ch.position - rig.pelvis.position;
            float bodyTilt = Vector3.Angle(bv, Vector3.up);

            string v = headTilt < 10f ? "ГОЛОВА ПРЯМО" : (headTilt < 25f ? "ещё висит" : "сильно висит");
            Line($"{f,10:F0} | {f * 8,8:F0} | {headTilt,18:F1} | {bodyTilt,16:F1} | {v}");
        }

        // какая масса у головы и какой момент
        Line("");
        Line("=== ФИЗИКА ===");
        float headMass = 0f, neckMass = 0f;
        float headY = 0f, neckY = 0f;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            if (rb.name == "Head") { headMass = rb.mass; headY = rb.position.y; }
            if (rb.name == "Neck") { neckMass = rb.mass; neckY = rb.position.y; }
        }
        Line($"голова: {headMass:F2} кг, высота {headY:F3}");
        Line($"шея:   {neckMass:F2} кг, высота {neckY:F3}");
        Line($"момент от головы относительно шеи: {headMass * 9.81f * (headY - neckY):F2} Н·м");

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