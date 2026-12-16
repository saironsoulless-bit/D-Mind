using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СКОЛЬКО СИЛЫ НУЖНО ПЛЕЧУ ДЛЯ ПОЛНОГО ОТВЕДЕНИЯ.
///
/// Замер (anatomy): плечо доходит до -90°, но НЕ доходит до +90°.
/// Значит мышца-антагонист слабее, чем нужно.
///
/// Подбираем spring / damper / maxForce так, чтобы достигались ОБА предела.
/// </summary>
public static class RoxyShoulderProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/shoulder.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Плечо: подбор силы")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПЛЕЧО: ПОДБОР СИЛЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("spring | damper | maxForce | достиг -90 | достиг +90 | факт низ | факт верх");

        foreach (var (sp, dp, mf) in new[] {
            (250f, 45f, 40f),        // текущие
            (800f, 80f, 150f),
            (2000f, 150f, 400f),
            (5000f, 250f, 800f),
            (10000f, 400f, 1500f),
            (20000f, 600f, 2500f) })
        {
            var (okLo, okHi, gotLo, gotHi) = RunOne(sp, dp, mf);
            Line($"{sp,6:F0} | {dp,6:F0} | {mf,8:F0} | {(okLo ? "да" : "НЕТ"),-10} | " +
                 $"{(okHi ? "да" : "НЕТ"),-10} | {gotLo,8:F1}° | {gotHi,8:F1}°");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static (bool, bool, float, float) RunOne(float sp, float dp, float mf)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(false);
        mus.RestoreAll();
        Physics.SyncTransforms();

        // найти мышцу плеча
        RoxyMuscles.Muscle? target = null;
        foreach (var m in mus.All)
            if (m.bone == "Left Arm") { target = m; break; }
        if (target == null) return (false, false, 0f, 0f);

        var mm = target.Value;
        var j = mm.joint;
        var t = j.transform;
        var rest = t.localRotation;

        var d = j.slerpDrive;
        d.positionSpring = sp;
        d.positionDamper = dp;
        d.maximumForce = mf;
        j.slerpDrive = d;
        j.rotationDriveMode = RotationDriveMode.Slerp;

        float Got(float angle)
        {
            j.targetRotation = Quaternion.AngleAxis(angle, mm.axisLocal);
            Physics.SyncTransforms();
            for (int i = 0; i < 90; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            // знак: измеряем проекцию на ось
            Quaternion delta = t.localRotation * Quaternion.Inverse(rest);
            delta.ToAngleAxis(out float ang, out Vector3 ax);
            if (ang > 180f) ang = 360f - ang;
            float sign = Vector3.Dot(ax, mm.axisLocal) >= 0f ? 1f : -1f;
            return ang * sign;
        }

        float gotLo = Got(-89f);
        float gotHi = Got(89f);

        j.targetRotation = Quaternion.identity;

        bool okLo = gotLo < -60f;    // дошло хотя бы до -60
        bool okHi = gotHi > 60f;     // дошло хотя бы до +60
        return (okLo, okHi, gotLo, gotHi);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}