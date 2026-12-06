using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РЕШАЮЩИЙ ЗАМЕР ПРЕДЕЛОВ: угол МЕЖДУ КОСТЬЮ И ЕЁ РОДИТЕЛЕМ.
///
/// Почему прошлые замеры врали:
///   - подавал targetRotation вокруг оси и мерил проекцию на ту же ось —
///     это циклическая проверка, она возвращает поданное число;
///   - брал Quaternion.Angle(localRotation, start) — туда входит падение.
///
/// Что меряем теперь: УГОЛ МЕЖДУ КОСТЬЮ И РОДИТЕЛЕМ в мире.
/// Это ровно то, что ограничивает ConfigurableJoint. Подаём цель ВТРОЕ
/// больше предела. Если предел работает — угол между костями упрётся
/// около предела. Если нет — дойдёт до тройной цели.
/// </summary>
public static class RoxyLimitTruth
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/limits_truth.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Пределы — решающий замер")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПРЕДЕЛЫ — РЕШАЮЩИЙ ЗАМЕР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Меряем угол МЕЖДУ КОСТЬЮ И РОДИТЕЛЕМ. Подаём цель ВТРОЕ больше предела.");
        Line("Работает предел -> угол упрётся около предела. Не работает -> дойдёт до 3x.");
        Line("");
        Line($"{"сустав",-11} | {"предел",7} | {"цель 3x",8} | {"угол до",8} | {"угол после",11} | {"прирост",8} | вердикт");
        Line("------------|--------|----------|----------|-------------|----------|--------");

        foreach (var name in Joints)
        {
            var res = Probe(name);
            if (res == null) { Line($"{name,-11} | не измерен"); continue; }

            var r = res.Value;
            string verdict;
            if (r.delta < r.limit * 0.5f)
                verdict = "ПРЕДЕЛ ДЕРЖИТ (не дошёл и до половины)";
            else if (r.delta <= r.limit + 5f)
                verdict = "ПРЕДЕЛ ДЕРЖИТ";
            else if (r.delta < r.target * 0.8f)
                verdict = "частично держит";
            else
                verdict = "ПРЕДЕЛ НЕ РАБОТАЕТ (дошёл до цели)";

            Line($"{name,-11} | {r.limit,7:F0} | {r.target,8:F0} | {r.before,8:F1} | " +
                 $"{r.after,11:F1} | {r.delta,8:F1} | {verdict}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    struct Res
    {
        public float limit, target, before, after, delta;
    }

    static Res? Probe(string name)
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

        // закрепляем таз: падение не должно искажать угол между костями
        if (rig.pelvis != null)
        {
            var p = rig.pelvis.GetComponent<Rigidbody>();
            if (p != null) p.isKinematic = true;
        }
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        var t = Find(root, name);
        if (t == null || t.parent == null) return null;
        var j = t.GetComponent<ConfigurableJoint>();
        if (j == null) return null;

        // предел по модулю (берём тот, что больше по величине)
        float lim = Mathf.Max(Mathf.Abs(j.lowAngularXLimit.limit),
                              Mathf.Abs(j.highAngularXLimit.limit));
        if (lim < 1f) return null;

        float target = lim * 3f * Mathf.Sign(j.highAngularXLimit.limit >= 0f ? 1f : -1f);

        float before = AngleBetween(t, t.parent);

        j.rotationDriveMode = RotationDriveMode.Slerp;
        var d = j.slerpDrive;
        d.positionSpring = 300000f; d.positionDamper = 4000f; d.maximumForce = 30000f;
        j.slerpDrive = d;
        j.targetRotation = Quaternion.AngleAxis(target, Vector3.right);
        Physics.SyncTransforms();

        for (int i = 0; i < 60; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        float after = AngleBetween(t, t.parent);

        j.targetRotation = Quaternion.identity;
        Physics.SyncTransforms();

        return new Res
        {
            limit = lim,
            target = Mathf.Abs(target),
            before = before,
            after = after,
            delta = Mathf.Abs(after - before),
        };
    }

    /// <summary>Угол между направлениями кости и родителя в мире.</summary>
    static float AngleBetween(Transform bone, Transform parent)
    {
        Vector3 a = bone.position - parent.position;
        Vector3 b = parent.position - (parent.parent != null ? parent.parent.position : parent.position);
        if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) return 0f;
        return Vector3.Angle(a, b);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}