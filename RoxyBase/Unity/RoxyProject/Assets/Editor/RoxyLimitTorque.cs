using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРЕДЕЛЫ: ЗАМЕР МОМЕНТОМ — самый прямой способ.
///
/// Все прошлые версии мерили через targetRotation, и результат зависел от
/// того, какую ось подать и как спроецировать обратно. Замеры противоречили
/// друг другу, поэтому доверять им нельзя.
///
/// Здесь PhysX сам себе судья:
///   1. Прикладываем БОЛЬШОЙ момент вокруг оси шарнира (AddTorque).
///   2. Ждём, пока сустав упрётся в предел.
///   3. Меряем подписанный угол между костью и родителем ВОКРУГ ЭТОЙ оси.
///
/// Если предел работает, угол остановится около предела и НЕ пойдёт дальше,
/// сколько ни увеличивай момент. Это проверяет ограничение физически,
/// а не через предположения о том, как Unity трактует targetRotation.
/// </summary>
public static class RoxyLimitTorque
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/limits_torque.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Пределы — замер моментом")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПРЕДЕЛЫ — ЗАМЕР МОМЕНТОМ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Прикладываем большой момент вокруг оси шарнира, ждём упора,");
        Line("меряем подписанный угол между костью и родителем вокруг той же оси.");
        Line("Работает предел -> угол упирается около предела.");
        Line("");
        Line($"{"сустав",-11} | {"предел",7} | {"угол+",8} | {"угол-",8} | {"макс|угол|",10} | вердикт");
        Line("------------|--------|---------|---------|------------|--------");

        int holds = 0, broken = 0;

        foreach (var name in Joints)
        {
            var r = Probe(name);
            if (r == null) { Line($"{name,-11} | не измерен"); continue; }

            var v = r.Value;
            float maxMag = Mathf.Max(Mathf.Abs(v.plus), Mathf.Abs(v.minus));
            // предел считаем по наибольшему из двух
            float lim = Mathf.Max(v.lo, v.hi);
            bool ok = maxMag <= lim + 4f;
            if (ok) holds++; else broken++;

            Line($"{name,-11} | ±{lim,5:F0} | {v.plus,8:F1} | {v.minus,8:F1} | " +
                 $"{maxMag,10:F1} | {(ok ? "ДЕРЖИТ" : "ПРОБИТ")}");
        }

        Line("");
        Line($"ИТОГ: держит {holds}, пробит {broken}");
        Line(broken == 0
            ? "ВСЕ ПРЕДЕЛЫ РАБОТАЮТ — анатомия соблюдается"
            : "ЕСТЬ ПРОБИТЫЕ ПРЕДЕЛЫ — рагдолл может принять невозможную позу");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    struct V { public float plus, minus, lo, hi; }

    static V? Probe(string name)
    {
        float plus = Twist(name, +1f, out float lo1, out float hi1);
        float minus = Twist(name, -1f, out float lo2, out float hi2);
        return new V { plus = plus, minus = minus, lo = lo1, hi = hi1 };
    }

    /// <summary>Крутить моментом в одну сторону, вернуть установившийся угол.</summary>
    static float Twist(string name, float sign, out float lo, out float hi)
    {
        lo = hi = 0f;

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

        // Таз закрепляем: иначе кукла упадёт и угол будет не про шарнир.
        if (rig.pelvis != null)
        {
            var p = rig.pelvis.GetComponent<Rigidbody>();
            if (p != null) p.isKinematic = true;
        }
        Physics.SyncTransforms();

        var t = Find(root, name);
        if (t == null || t.parent == null) return 0f;
        var j = t.GetComponent<ConfigurableJoint>();
        if (j == null) return 0f;
        var rb = t.GetComponent<Rigidbody>();
        if (rb == null) return 0f;

        lo = Mathf.Abs(j.lowAngularXLimit.limit);
        hi = Mathf.Abs(j.highAngularXLimit.limit);

        // ось шарнира в мире (j.axis задан в локальных осях кости)
        Vector3 worldAxis = t.TransformDirection(j.axis.normalized);

        // снять привод, чтобы он не мешал моменту
        var d = j.slerpDrive;
        d.positionSpring = 0f; d.positionDamper = 0f; d.maximumForce = 0f;
        j.slerpDrive = d;

        float m = rb.mass;
        // момент с запасом: должен уверенно упереть в предел
        Vector3 torque = worldAxis * sign * (m * 400f);

        for (int i = 0; i < 180; i++)
        {
            rb.AddTorque(torque, ForceMode.Force);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        return SignedAngleAbout(t, t.parent, worldAxis);
    }

    /// <summary>Подписанный угол поворота bone относительно parent вокруг оси.</summary>
    static float SignedAngleAbout(Transform bone, Transform parent, Vector3 worldAxis)
    {
        Quaternion rel = Quaternion.Inverse(parent.rotation) * bone.rotation;
        rel.ToAngleAxis(out float ang, out Vector3 ax);
        if (ang > 180f) ang -= 360f;
        // ось в системе родителя
        Vector3 axParent = parent.InverseTransformDirection(worldAxis).normalized;
        float s = Mathf.Sign(Vector3.Dot(ax, axParent));
        return ang * s;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}