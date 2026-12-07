using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧИСТЫЙ ЗАМЕР ОСИ БЕДРА — таз заморожен, двигается только нога.
///
/// ПРЕДЫДУЩИЙ ЗАМЕР БЫЛ ШУМНЫМ: при повороте бедра двигалось ВСЁ тело,
/// и смещение стопы включало качание таза, а не только движение ноги.
/// Отсюда «primary +40 дал ВПЕРЁД 14 см» — это качание, не шаг.
///
/// Теперь: таз и всё выше таза — kinematic (неподвижно). Крутим только
/// бедро и смотрим, куда уехала стопа ОТНОСИТЕЛЬНО таза.
///
/// Анатомия человека:
///   • сгибание (нога вперёд)   — вокруг ГОРИЗОНТАЛЬНОЙ поперечной оси
///   • отведение (нога вбок)    — вокруг горизонтальной продольной
///   • ротация (носок внутрь)   — вокруг ВЕРТИКАЛЬНОЙ
///
/// У бедра в сцене: primary = вертикаль (-0.03,-1,0), значит это РОТАЦИЯ.
/// secondary = (-1,0.03,0) — горизонтальная поперечная, это СГИБАНИЕ.
/// tertiary  = (0,0,-1) — горизонтальная продольная, это ОТВЕДЕНИЕ.
/// </summary>
public static class RoxyHipCleanProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hip_clean.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Чистый замер оси бедра")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЧИСТЫЙ ЗАМЕР ОСИ БЕДРА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        var legT = Find(root, "Left leg");
        var footT = Find(root, "Left Foot");
        var j = legT.GetComponent<ConfigurableJoint>();

        Vector3 primary = j.axis.normalized;
        Vector3 secondary = j.secondaryAxis.normalized;
        Vector3 tertiary = Vector3.Cross(primary, secondary).normalized;

        Line("ОСИ ШАРНИРА БЕДРА (в локальной системе шарнира):");
        Line($"  primary   ({primary.x,6:F2},{primary.y,6:F2},{primary.z,6:F2})  предел ±{j.highAngularXLimit.limit:F0}  — вертикальная = РОТАЦИЯ носка");
        Line($"  secondary ({secondary.x,6:F2},{secondary.y,6:F2},{secondary.z,6:F2})  предел ±{j.angularYLimit.limit:F0} — горизонтальная поперечная = СГИБАНИЕ");
        Line($"  tertiary  ({tertiary.x,6:F2},{tertiary.y,6:F2},{tertiary.z,6:F2})  предел ±{j.angularZLimit.limit:F0} — горизонтальная продольная = ОТВЕДЕНИЕ");
        Line("");

        // Замораживаем ВСЁ выше таза, чтобы тело не качалось
        FreezeAboveHips(root, rig, true);

        Vector3 foot0 = Measure(rig, mus, legT, j, Vector3.zero, 0f);
        Vector3 pelvis0 = rig.pelvis.position;
        Line($"покой: стопа относительно таза ({foot0.x - pelvis0.x:F3},{foot0.y - pelvis0.y:F3},{foot0.z - pelvis0.z:F3})");
        Line("");
        Line($"{"ось",-10} | {"подали",7} | {"стопа отн. таза: вперёд",24} | {"вбок",8} | {"вверх",8} | вердикт");
        Line("-----------|---------|--------------------------|----------|----------|--------");

        foreach (var (axName, ax) in new[] {
            ("primary", primary), ("secondary", secondary), ("tertiary", tertiary) })
        {
            foreach (float deg in new[] { 40f, -40f })
            {
                Vector3 p = Measure(rig, mus, legT, j, ax, deg);
                Vector3 d = (p - rig.pelvis.position) - (foot0 - pelvis0);
                string verdict = Mathf.Abs(d.z) > 0.04f
                    ? (d.z > 0 ? "ВПЕРЁД" : "НАЗАД")
                    : (Mathf.Abs(d.x) > 0.04f ? "вбок" : "почти нет");
                Line($"{axName,-10} | {deg,7:F0} | {d.z * 100,24:F1} | {d.x * 100,8:F1} | " +
                     $"{d.y * 100,8:F1} | {verdict}");
            }
        }

        Line("");
        Line("=== ВЫВОД ===");
        Line("Та ось, что даёт ВПЕРЁД — и есть ось сгибания. Спинной мозг должен");
        Line("подавать «угол вперёд» вокруг неё, а не вокруг primary (вертикали).");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void FreezeAboveHips(GameObject root, RagdollRig rig, bool freeze)
    {
        float hipsY = rig.pelvis.position.y;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            if (rb.position.y > hipsY + 0.02f)
                rb.isKinematic = freeze;
        }
    }

    static Vector3 Measure(RagdollRig rig, RoxyMuscles mus,
                           Transform bone, ConfigurableJoint j, Vector3 axis, float deg)
    {
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();

        // открыть пределы, чтобы физика не зажимала
        j.angularXMotion = ConfigurableJointMotion.Free;
        j.angularYMotion = ConfigurableJointMotion.Free;
        j.angularZMotion = ConfigurableJointMotion.Free;

        if (deg != 0f)
        {
            j.targetRotation = Quaternion.AngleAxis(deg, axis);
            var d = j.slerpDrive;
            d.positionSpring = 50000f;
            d.positionDamper = 800f;
            d.maximumForce = 50000f;
            j.slerpDrive = d;
        }

        for (int i = 0; i < 150; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        return Find(rig.gameObject, "Left Foot").position;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}