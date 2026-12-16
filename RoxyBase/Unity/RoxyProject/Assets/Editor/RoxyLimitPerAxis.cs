using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРЕДЕЛЫ И ПОДВИЖНОСТЬ ПО КАЖДОЙ ОСИ — окончательный замер.
///
/// ИСТОРИЯ ОШИБОК ЭТОГО ЗАМЕРА (все найдены заказчиком или повторной проверкой):
///   1. Ось подачи всегда Vector3.right — не та для стопы и спины.
///   2. Мерялся ПОЛНЫЙ поворот кости: у бедра есть ось Y с пределом ±120°,
///      поэтому 113° выглядели как «пробит предел ±25».
///   3. Момент прикладывался вокруг МИРОВОЙ оси, а пределы заданы в осях шарнира.
///   4. Ось для проекции бралась как Vector3.right, хотя реальная ось X
///      шарнира — это j.axis (у бедра (-0.03,-1,0), у стопы (0,1,0)).
///      Из-за этого «поворот вокруг X» мерился вокруг совсем другой оси.
///
/// ТЕПЕРЬ оси берём из самого шарнира:
///   X = j.axis, Y = j.secondaryAxis, Z = cross(X, Y)
/// и меряем поворот ВОКРУГ ТОЙ ЖЕ оси, что ограничена.
///
/// Разделяем два разных исхода:
///   ПРОБИТ   — достигнутый угол БОЛЬШЕ предела (анатомия нарушена);
///   НЕ ДОШЁЛ — привод не смог довести до предела (ось не управляется).
/// Это принципиально разные проблемы, и путать их нельзя.
/// </summary>
public static class RoxyLimitPerAxis
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/limits_per_axis.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Пределы и подвижность по осям")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПРЕДЕЛЫ И ПОДВИЖНОСТЬ ПО ОСЯМ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Оси берём из шарнира: X = j.axis, Y = j.secondaryAxis, Z = cross(X,Y).");
        Line("Меряем поворот вокруг ТОЙ ЖЕ оси, что ограничена.");
        Line("");
        Line($"{"сустав",-11} | {"ось",-4} | {"предел",-12} | {"достиг",7} | вердикт");
        Line("------------|------|--------------|--------|--------------------");

        int obeyed = 0, violated = 0, unreachable = 0;

        foreach (var name in Joints)
        {
            for (int a = 0; a < 3; a++)
            {
                var r = Probe(name, a);
                if (r == null) continue;
                var v = r.Value;

                if (v.locked)
                {
                    Line($"{name,-11} | {v.axisName,-4} | {"заблок.",-12} | {0,7:F1} | " +
                         $"заблокирована (норма)");
                    obeyed++;
                    continue;
                }
                if (v.span < 2f) continue;

                string verdict;
                if (v.reached > v.maxLim + 5f)
                {
                    verdict = "ПРОБИТ — анатомия нарушена";
                    violated++;
                }
                else if (v.reached < v.maxLim * 0.5f)
                {
                    verdict = "НЕ ДОШЁЛ — ось не управляется";
                    unreachable++;
                }
                else
                {
                    verdict = "соблюдается";
                    obeyed++;
                }

                Line($"{name,-11} | {v.axisName,-4} | {v.lo,4:F0}..{v.hi,-4:F0} | " +
                     $"{v.reached,7:F1} | {verdict}");
            }
        }

        Line("");
        Line($"ИТОГ: соблюдается {obeyed}, пробито {violated}, недостижимо {unreachable}");
        Line("");
        if (violated == 0)
            Line("Анатомические пределы НЕ НАРУШАЮТСЯ ни на одной оси.");
        else
            Line("ЕСТЬ ПРОБИТЫЕ ПРЕДЕЛЫ.");

        if (unreachable > 0)
            Line($"Но {unreachable} осей привод не доводит до предела — это ограничивает движения.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    struct V
    {
        public string axisName;
        public float lo, hi, maxLim, reached, span;
        public bool locked;
    }

    static V? Probe(string name, int axisIdx)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        if (rig.pelvis != null)
        {
            var p = rig.pelvis.GetComponent<Rigidbody>();
            if (p != null) p.isKinematic = true;
        }
        Physics.SyncTransforms();

        var t = Find(root, name);
        if (t == null || t.parent == null) return null;
        var j = t.GetComponent<ConfigurableJoint>();
        if (j == null) return null;

        // ОСИ ИЗ САМОГО ШАРНИРА — это и есть X/Y/Z лимитов
        Vector3 ax = j.axis.normalized;
        Vector3 ay = j.secondaryAxis.normalized;
        if (ay.sqrMagnitude < 0.1f) ay = Vector3.up;
        Vector3 az = Vector3.Cross(ax, ay).normalized;

        float lo, hi;
        ConfigurableJointMotion motion;
        Vector3 axisLocal;

        if (axisIdx == 0)
        {
            lo = j.lowAngularXLimit.limit; hi = j.highAngularXLimit.limit;
            motion = j.angularXMotion; axisLocal = ax;
        }
        else if (axisIdx == 1)
        {
            lo = -j.angularYLimit.limit; hi = j.angularYLimit.limit;
            motion = j.angularYMotion; axisLocal = ay;
        }
        else
        {
            lo = -j.angularZLimit.limit; hi = j.angularZLimit.limit;
            motion = j.angularZMotion; axisLocal = az;
        }

        var res = new V
        {
            axisName = axisIdx == 0 ? "X" : (axisIdx == 1 ? "Y" : "Z"),
            lo = lo, hi = hi,
            maxLim = Mathf.Max(Mathf.Abs(lo), Mathf.Abs(hi)),
            span = Mathf.Abs(hi - lo),
            locked = motion == ConfigurableJointMotion.Locked,
        };

        if (res.locked || res.span < 2f) return res;

        float target = Mathf.Sign(Mathf.Abs(hi) >= Mathf.Abs(lo) ? hi : lo) * res.maxLim * 3f;

        Quaternion startRel = Quaternion.Inverse(t.parent.rotation) * t.rotation;

        j.rotationDriveMode = RotationDriveMode.Slerp;
        var d = j.slerpDrive;
        d.positionSpring = 300000f; d.positionDamper = 4000f; d.maximumForce = 30000f;
        j.slerpDrive = d;
        j.targetRotation = Quaternion.AngleAxis(target, axisLocal);
        Physics.SyncTransforms();

        for (int i = 0; i < 60; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        // ПОВОРОТ ВОКРУГ ТОЙ ЖЕ ОСИ (swing-twist), ось — в мире
        Quaternion rel = Quaternion.Inverse(t.parent.rotation) * t.rotation;
        Quaternion delta = rel * Quaternion.Inverse(startRel);
        Vector3 axisWorld = t.TransformDirection(axisLocal).normalized;
        float twist = 2f * Mathf.Atan2(
            Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), axisWorld), delta.w);
        res.reached = Mathf.Abs(twist * Mathf.Rad2Deg);

        j.targetRotation = Quaternion.identity;
        Physics.SyncTransforms();
        return res;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}