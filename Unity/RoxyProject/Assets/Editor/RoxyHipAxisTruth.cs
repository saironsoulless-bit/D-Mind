using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// КАКАЯ ОСЬ ШАРНИРА ПОДНИМАЕТ НОГУ ВПЕРЁД.
///
/// ЗАМЕР (body_diag): полный размах бедра 50° (±25) — но это angularX,
/// а ось бедра (-0.03,-1.00,0.00) ВЕРТИКАЛЬНА. Значит ±25° крутят ногу
/// вокруг вертикали (носки внутрь-наружу), а не выносят вперёд.
///
/// ConfigurableJoint имеет три оси:
///   primary   = j.axis          — вращение ограничено lowAngularX..highAngularX
///   secondary = j.secondaryAxis — ограничено ±angularYLimit
///   tertiary  = ось, перпенд. обеим — ограничено ±angularZLimit
///
/// У бедра angularY = ±120 — вот где должен быть вынос.
///
/// Проверяем ПРЯМО: для каждой из трёх осей шарнира подаём 40°, ставим
/// огромную силу и широкие пределы, меряем смещение СТОПЫ в мире.
/// </summary>
public static class RoxyHipAxisTruth
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hip_axis_truth.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Оси шарнира бедра")]
    public static void Run()
    {
        R.Clear();
        Line($"# ОСИ ШАРНИРА БЕДРА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        foreach (var side in new[] { "Left leg", "Right leg" })
        {
            var t = Find(root, side);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;

            Vector3 primary = j.axis.normalized;
            Vector3 secondary = j.secondaryAxis.normalized;
            Vector3 tertiary = Vector3.Cross(primary, secondary).normalized;

            Line($"=== {side} ===");
            Line($"  primary   (j.axis)      ({primary.x,6:F2},{primary.y,6:F2},{primary.z,6:F2})  " +
                 $"предел {j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}");
            Line($"  secondary               ({secondary.x,6:F2},{secondary.y,6:F2},{secondary.z,6:F2})  " +
                 $"предел ±{j.angularYLimit.limit:F0}");
            Line($"  tertiary                ({tertiary.x,6:F2},{tertiary.y,6:F2},{tertiary.z,6:F2})  " +
                 $"предел ±{j.angularZLimit.limit:F0}");
            Line("");

            var foot = Find(root, "Left Foot");
            Vector3 foot0 = Measure(root, rig, mus, t, j, Vector3.zero, 0f, false);
            Line($"  покой: стопа ({foot0.x:F3},{foot0.y:F3},{foot0.z:F3})");
            Line("");
            Line($"  {"ось",-10} | {"подали",7} | {"стопа вперёд",14} | {"вбок",8} | {"вверх",8} | вердикт");
            Line("  -----------|---------|----------------|----------|----------|--------");

            foreach (var (axName, ax) in new[] {
                ("primary", primary), ("secondary", secondary), ("tertiary", tertiary) })
            {
                foreach (float deg in new[] { 40f, -40f })
                {
                    Vector3 p = Measure(root, rig, mus, t, j, ax, deg, true);
                    Vector3 d = p - foot0;
                    string verdict = Mathf.Abs(d.z) > 0.05f
                        ? (d.z > 0 ? "ВПЕРЁД" : "НАЗАД")
                        : (Mathf.Abs(d.x) > 0.05f ? "вбок" : "почти нет");
                    Line($"  {axName,-10} | {deg,7:F0} | {d.z * 100,14:F1} | {d.x * 100,8:F1} | " +
                         $"{d.y * 100,8:F1} | {verdict}");
                }
            }
            Line("");
        }

        Line("=== ВЫВОД ===");
        Line("Если ВПЕРЁД даёт secondary или tertiary — надо подавать угол туда,");
        Line("а не вокруг primary (как сейчас делает спинной мозг).");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    /// <summary>Повернуть бедро вокруг оси шарнира и вернуть позицию стопы.</summary>
    static Vector3 Measure(GameObject root, RagdollRig rig, RoxyMuscles mus,
                           Transform bone, ConfigurableJoint j, Vector3 axis, float deg,
                           bool openLimits)
    {
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();

        if (openLimits)
        {
            // широкие пределы, чтобы физика не зажимала поворот
            j.angularXMotion = ConfigurableJointMotion.Free;
            j.angularYMotion = ConfigurableJointMotion.Free;
            j.angularZMotion = ConfigurableJointMotion.Free;
        }

        if (deg != 0f)
        {
            j.targetRotation = Quaternion.AngleAxis(deg, axis);
            var d = j.slerpDrive;
            d.positionSpring = 30000f;
            d.positionDamper = 500f;
            d.maximumForce = 30000f;
            j.slerpDrive = d;
        }

        for (int i = 0; i < 120; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        return Find(root, "Left Foot").position;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}