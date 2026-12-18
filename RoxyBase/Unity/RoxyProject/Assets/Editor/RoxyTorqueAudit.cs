using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАДАНИЕ 1: АУДИТ ТРЕБУЕМЫХ МОМЕНТОВ (статический расчёт по массе).
/// Для каждого сустава: M = сумма по всем телам НИЖЕ сустава (m_i * g * плечо),
/// плечо — горизонтальное расстояние от оси сустава до ЦМ тела. Это момент,
/// который сустав обязан держать против силы тяжести в позе REF_A.
/// Сравниваем с ForceFor(group) в конфиге -> дефицит в разах.
/// </summary>
public static class RoxyTorqueAudit
{
    const string Scene = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string RefLog = @"C:\SAIRON\RoxyBase\Docs\ref_pose.log";
    const string Out = @"C:\SAIRON\RoxyBase\Docs\ran20_torque_audit.log";
    static readonly string[] Target = { "Hips", "Spine", "Chest", "Neck", "Head",
        "Left Shoulder", "Right Shoulder", "Left Arm", "Right Arm", "Left Elbow", "Right Elbow", "Left Hand", "Right Hand",
        "Left leg", "Right leg", "Left Knee", "Right Knee", "Left Foot", "Right Foot", "Left Toe", "Right Toe" };
    static readonly int RefCount = 13;
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[TA] " + s); }

    [MenuItem("Roxy/Аудит моментов (статика по массе)")]
    public static void Run()
    {
        R.Clear();
        L("# АУДИТ ТРЕБУЕМЫХ МОМЕНТОВ (статика): M = сумма m_i*g*плечо по телам НИЖЕ сустава " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        L("# поза REF_A, ширина стойки 0.25 м, без сети, без заморозки");
        L("");

        var refD = new System.Collections.Generic.Dictionary<string, Quaternion>();
        foreach (var l in File.ReadAllLines(RefLog, Encoding.UTF8))
        {
            if (l.StartsWith("#") || !l.Contains(" parent=")) continue;
            string nm = null;
            for (int ii = 0; ii < RefCount; ii++) { var nn = Target[ii]; if (l.StartsWith(nn + " ")) { nm = nn; break; } }
            if (nm == null) continue;
            var p = l.Substring(nm.Length + 1).Split('|')[0].Trim().Split(' ');
            refD[nm] = Quaternion.Euler(
                float.Parse(p[0], CultureInfo.InvariantCulture) * Mathf.Rad2Deg,
                float.Parse(p[1], CultureInfo.InvariantCulture) * Mathf.Rad2Deg,
                float.Parse(p[2], CultureInfo.InvariantCulture) * Mathf.Rad2Deg);
        }

        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms(); bal.SetStanceWidth(0.25f); Physics.SyncTransforms();

        // ставим позу REF_A (13 суставов), ноги — в покое
        foreach (var kv in refD)
        {
            var t = Find(root, kv.Key);
            if (t != null) t.localRotation = kv.Value;
        }
        Physics.SyncTransforms();

        var bodies = root.GetComponentsInChildren<Rigidbody>(true);
        float totalMass = 0f; foreach (var b in bodies) if (b != null) totalMass += b.mass;
        L($"тел: {bodies.Length}, суммарная масса {totalMass:F1} кг");
        L("");
        L("сустав | группа | требуемый M, Н·м | плечо, м | масса ниже, кг | сила в конфиге, Н·м | дефицит | насыщение");
        float worst = 0f; float worstJoint = 0f;
        var rows = new System.Text.StringBuilder();
        foreach (var tn in Target)
        {
            var jt = Find(root, tn);
            if (jt == null) { L($"{tn,-14} НЕТ КОСТИ"); continue; }
            string grp = RoxyMuscles.GroupOf(tn) ?? RoxyMuscles.GroupOf(jt.name);
            if (grp == null) grp = "-";   // Hips/Head/Hands идут в группе своего сустава ниже
            // сумма масс ниже сустава
            float m = 0f; float lever = 0f;
            Vector3 jp = jt.position;
            foreach (var b in bodies)
            {
                if (b == null || b.transform == jt) continue;
                if (!b.transform.IsChildOf(jt)) continue;
                Vector3 com = b.position + b.rotation * b.centerOfMass;
                Vector3 d = com - jp; d.y = 0f;
                m += b.mass;
                lever += b.mass * d.magnitude;
            }
            float meanLever = m > 0.001f ? lever / m : 0f;
            float M = m * 9.81f * meanLever;
            // сила сустава: если группы нет (Hips/Head/Hand) — берём конфиг самого сустава
            float F = RoxyMuscles.ForceFor(grp);
            if (F <= 0.01f) F = RoxyMuscles.ForceFor("torso");
            float def = F > 0.01f ? M / F : 0f;
            bool sat = def > 1f;
            if (def > worst) { worst = def; }
            rows.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-14} {1,-9} {2,14:F1} {3,11:F3} {4,15:F1} {5,16:F1} {6,8:F2}x {7}",
                tn, grp, M, meanLever, m, F, def, sat ? "НАСЫЩЕНИЕ" : "ок"));
        }
        R.Append(rows);
        L("");
        L(string.Format(CultureInfo.InvariantCulture, "# МАКСИМАЛЬНЫЙ ДЕФИЦИТ: {0:F2}x", worst));
        L("# Требуемый момент — статическая оценка (вес сегментов ниже сустава в REF_A).");
        L("# Сила в конфиге — RoxyMuscles.ForceFor(group) ДО пересчёта.");
        Directory.CreateDirectory(Path.GetDirectoryName(Out));
        File.WriteAllText(Out, R.ToString());
        Debug.Log("[TA] " + Out);
        EditorApplication.Exit(0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
