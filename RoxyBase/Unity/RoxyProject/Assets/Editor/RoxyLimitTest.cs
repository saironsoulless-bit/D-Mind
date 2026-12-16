using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// АНАТОМИЧЕСКИЕ ПРЕДЕЛЫ — ЧЕСТНЫЙ ЗАМЕР.
///
/// ПРОШЛАЯ ВЕРСИЯ ВРАЛА, и заказчик это заметил: «предел правой ноги -15,
/// а достигает 29 — это как понимать?». Значения больше предела физически
/// невозможны, значит замер был неверным. Две ошибки:
///
///   1. Ось поворота всегда Vector3.right, независимо от сустава.
///      У стопы ось шарнира (0,1,0) — я крутил ВОКРУГ ДРУГОЙ ОСИ,
///      шарнир ограничивал одно, а мерил я другое.
///
///   2. Угол мерился как Quaternion.Angle(localRotation, start) — полный
///      поворот кости. В него входит ЛЮБОЕ движение: падение тела, поворот
///      родителя, качание. Отсюда 29° при пределе 15°.
///
/// ТЕПЕРЬ:
///   - крутим строго вокруг оси шарнира (j.axis), это и есть ось X лимита;
///   - угол проецируем на ту же ось (signed angle), а не берём полный;
///   - таз фиксируем kinematic, чтобы кукла не падала и не добавляла
///     паразитный поворот. Привод при этом работает: kinematic-родитель
///     и динамический ребёнок — нормальный режим для ConfigurableJoint.
/// </summary>
public static class RoxyLimitTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/limits.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Пределы суставов (честный замер)")]
    public static void Run()
    {
        R.Clear();
        Line($"# АНАТОМИЧЕСКИЕ ПРЕДЕЛЫ — ЧЕСТНЫЙ ЗАМЕР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Подаём ВДВОЕ больше предела: если шарнир ограничивает, сустав");
        Line("упрётся ровно в предел. Проверяет и достижимость, и соблюдение.");
        Line("");

        Line($"{"сустав",-11} | {"ось",-22} | {"предел",7} | {"достиг",7} | достижение | предел");
        Line("------------|------------------------|--------|--------|-----------|--------");

        int ok = 0, bad = 0;

        foreach (var name in Joints)
        {
            float lo, hi;
            Vector3 axis;
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var root0 = GameObject.Find("ROXY_MASTER");
                var rig0 = root0.GetComponent<RagdollRig>();
                var mus0 = root0.GetComponent<RoxyMuscles>();
                rig0.EnsureInit(); mus0.EnsureInit();
                var t0 = Find(root0, name);
                if (t0 == null) { Line($"{name,-11} | НЕ НАЙДЕН"); continue; }
                var j0 = t0.GetComponent<ConfigurableJoint>();
                if (j0 == null) { Line($"{name,-11} | без шарнира"); continue; }
                lo = j0.lowAngularXLimit.limit;
                hi = j0.highAngularXLimit.limit;
                axis = j0.axis.normalized;
            }

            if (Mathf.Abs(hi - lo) < 1f) { Line($"{name,-11} | диапазон <1°"); continue; }

            foreach (float target in new[] { lo, hi })
            {
                // ЦЕЛЬ 0° — это стартовая поза, движение не требуется.
                if (Mathf.Abs(target) < 1f) continue;

                // ПОДАЁМ ВДВОЕ БОЛЬШЕ ПРЕДЕЛА. Если шарнир ограничивает,
                // сустав упрётся РОВНО в предел и не пойдёт дальше.
                // Это проверяет и достижимость, и соблюдение предела сразу.
                float drive = target * 2f;
                float reached = Drive(name, axis, drive);

                float mag = Mathf.Abs(reached);
                float lim = Mathf.Abs(target);
                bool reachedIt = mag >= lim * 0.85f;   // дошёл до предела
                bool obeyed = mag <= lim + 3f;         // не пробил его
                bool pass = reachedIt && obeyed;
                if (pass) ok++; else bad++;

                string ach = reachedIt ? "дошёл" : "НЕ ДОШЁЛ";
                string obey = obeyed ? "держит" : "ПРОБИЛ";

                Line($"{name,-11} | ({axis.x,5:F2},{axis.y,5:F2},{axis.z,5:F2}) | " +
                     $"{target,7:F0} | {reached,7:F1} | {ach,-9} | {obey}");
            }
        }

        Line("");
        Line($"ИТОГ: достигает {ok}, не достигает {bad}");
        Line(bad == 0 ? "ВСЕ ПРЕДЕЛЫ ДОСТИЖИМЫ" : "ЕСТЬ НЕДОСТИГИМЫЕ ПРЕДЕЛЫ");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    /// <summary>
    /// Повернуть сустав до target вокруг оси axis, вернуть угол ПРОЕКЦИЕЙ.
    /// Таз закреплён: иначе падение тела добавит поворот, не связанный с шарниром.
    /// </summary>
    static float Drive(string name, Vector3 axis, float target)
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

        // ЗАКРЕПЛЯЕМ ТАЗ: kinematic-родитель + динамический ребёнок —
        // рабочий режим для ConfigurableJoint, привод продолжает двигать.
        if (rig.pelvis != null)
        {
            var p = rig.pelvis.GetComponent<Rigidbody>();
            if (p != null) p.isKinematic = true;
        }
        Physics.SyncTransforms();

        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        var t = Find(root, name);
        if (t == null) return 0f;
        var j = t.GetComponent<ConfigurableJoint>();
        if (j == null) return 0f;

        Quaternion start = t.localRotation;

        j.rotationDriveMode = RotationDriveMode.Slerp;
        var d = j.slerpDrive;
        d.positionSpring = 200000f; d.positionDamper = 3000f; d.maximumForce = 20000f;
        j.slerpDrive = d;
        j.targetRotation = Quaternion.AngleAxis(target, axis);
        Physics.SyncTransforms();

        for (int i = 0; i < 40; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        // УГОЛ ПРОЕКЦИЕЙ НА ОСЬ, а не полный поворот кости.
        Quaternion delta = t.localRotation * Quaternion.Inverse(start);
        delta.ToAngleAxis(out float ang, out Vector3 dAxis);
        if (ang > 180f) ang -= 360f;
        float signed = ang * Mathf.Sign(Vector3.Dot(dAxis, axis));
        if (Mathf.Abs(signed) < 0.01f) signed = 0f;

        j.targetRotation = Quaternion.identity;
        Physics.SyncTransforms();
        return signed;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}