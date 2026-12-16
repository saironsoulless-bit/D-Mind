using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТАТИКА: сколько момента ТРЕБУЕТСЯ каждому суставу, чтобы удерживать
/// референсную позу против гравитации, и сколько ЕСТЬ в таблице мышц.
///
/// ЗАЧЕМ. Все опыты «сила x1…x16» не держат стойку и при этом колени
/// насыщены на 5-13 %. Значит нагрузка не в коленях, а где-то ещё, или поза
/// просто вне равновесия. Здесь прямой расчёт: для каждого сустава берём
/// сумму моментов силы тяжести всех тел НИЖЕ него относительно оси сустава.
/// Это точный ответ «какой сустав перегружен» и «хватает ли таблицы».
/// </summary>
public static class RoxyStaticTorqueProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\static_torque.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[STATIQQ] " + s); }

    static readonly string[] Joints =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest", "Neck", "Head",
    };

    [MenuItem("Roxy/Статика: требуемый момент против таблицы")]
    public static void Run()
    {
        R.Clear();
        L($"# СТАТИЧЕСКИЙ МОМЕНТ В ПОЗЕ СТОЙКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null || root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        mus.StanceAbduction = 20f;

        // поза: референсная человеческая (стопа +12°, бедро +6°, колено +8°)
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.25f);
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
        for (int k = 0; k < 6; k++)
        {
            float side = k == 0 ? mus.StanceAbduction : (k == 1 ? -mus.StanceAbduction : 0f);
            float fwd = 0f;
            if (k == 0 || k == 1) fwd = 6f;
            if (k == 2 || k == 3) fwd = 8f;
            if (k == 4 || k == 5) fwd = 12f;
            mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], fwd, side);
        }
        // даём позе 0.5 с устояться под тонусом
        for (int i = 0; i < 30; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        // центр масс всего тела и вес
        float totalMass = 0f;
        Vector3 com = Vector3.zero;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            totalMass += rb.mass;
            com += rb.worldCenterOfMass * rb.mass;
        }
        com /= Mathf.Max(0.001f, totalMass);
        L($"масса {totalMass:F1} кг, ЦМ = ({com.x:F3}, {com.y:F3}, {com.z:F3})");
        L("");

        L($"{"сустав",-12} | {"ось",-24} | {"плечо, м",8} | {"требуется, Н·м",14} | {"есть (таблица)",15} | вердикт");
        L(new string('-', 100));

        foreach (var jn in Joints)
        {
            var tr = Find(root, jn);
            if (tr == null) { L($"{jn,-12} | нет кости"); continue; }
            var j = tr.GetComponent<ConfigurableJoint>();
            var rbJ = tr.GetComponent<Rigidbody>();
            if (j == null || rbJ == null) { L($"{jn,-12} | нет joint/rb"); continue; }

            // все тела, которые являются потомками по связям джойнтов (ниже сустава)
            // проще: тела, чья кость находится НИЖЕ по дереву от ЭТОГО сустава
            // (для ног — тела от колена/стопы вниз; для спины — всё выше таза).
            float need = 0f, arm = 0f;
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                if (!IsDistal(tr, jn, rb.transform, root)) continue;
                Vector3 r = rb.worldCenterOfMass - tr.position;
                Vector3 f = Vector3.down * (rb.mass * 9.81f);
                Vector3 tau = Vector3.Cross(r, f);
                need = Mathf.Max(need, tau.magnitude);
                arm = Mathf.Max(arm, new Vector2(r.x, r.z).magnitude);
            }
            string group = RoxyMuscles.GroupOf(jn);
            float have = RoxyMuscles.ForceFor(group);
            float sat = need / Mathf.Max(1f, have);
            L($"{jn,-12} | {j.axis.x,5:F2},{j.axis.y,5:F2},{j.axis.z,5:F2} | {arm,8:F3} | " +
              $"{need,14:F1} | {have,15:F0} | {(sat > 1f ? $"НЕ ХВАТАЕТ x{sat:F1}" : $"запас x{1f / Mathf.Max(0.01f, sat):F1}")}");
        }

        L("");
        L("ЧТО ИСКАТЬ: сустав, где «требуется» > «есть» — это и есть перегруз.");

        Finish();
    }

    // «ниже по телу»: потомок в иерархии от корня через этот сустав
    static bool IsDistal(Transform joint, string jointName, Transform body, GameObject root)
    {
        // идём от тела вверх по родителям до joint
        for (var t = body; t != null; t = t.parent)
        {
            if (t == joint) return true;
            if (t == root.transform) break;
        }
        return false;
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