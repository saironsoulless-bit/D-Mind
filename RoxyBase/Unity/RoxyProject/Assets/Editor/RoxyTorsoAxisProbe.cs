using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// КАКАЯ ОСЬ ВЫПРЯМЛЯЕТ ТОРС.
///
/// ЗАМЕР (torso_strength): даже при maxForce 25000 Н торс заваливается
/// на 83° и она падает. Значит дело НЕ в силе, а в НАПРАВЛЕНИИ.
///
/// Оси суставов торса:
///   Spine (0, 1, 0)   — ВЕРТИКАЛЬНАЯ
///   Chest (-0.57, 0.82, 0.03) — наклонная
///   Head  (0, 0.92, -0.40) — наклонная
///
/// Если ось вертикальна, то вращение вокруг неё — это СКРУЧИВАНИЕ
/// (поворот плеч влево-вправо), а НЕ наклон вперёд-назад.
/// Мой код подаёт угол только вокруг j.axis, то есть скручивает торс,
/// вместо того чтобы выпрямлять. Отсюда «болтается».
///
/// Проверяем экспериментально: подаём поворот вокруг каждой оси
/// (X, Y, Z локальные) по отдельности и смотрим, ЧТО происходит
/// с наклоном груди относительно таза.
/// </summary>
public static class RoxyTorsoAxisProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/torso_axis.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Какая ось выпрямляет торс")]
    public static void Run()
    {
        R.Clear();
        Line($"# КАКАЯ ОСЬ ВЫПРЯМЛЯЕТ ТОРС  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        var spine = Find(root, "Spine");
        var chest = Find(root, "Chest");
        var neck = Find(root, "Neck");
        var head = Find(root, "Head");

        Line($"Spine: ось ({spine.GetComponent<ConfigurableJoint>().axis})");
        Line($"Chest: ось ({chest.GetComponent<ConfigurableJoint>().axis})");
        Line($"Neck:  ось ({neck.GetComponent<ConfigurableJoint>().axis})");
        Line($"Head:  ось ({head.GetComponent<ConfigurableJoint>().axis})");
        Line("");

        // Какая ось даёт НАКЛОН вперёд-назад и в сторону?
        Line("=== ПОДАЁМ ПОВОРОТ ВОКРУГ КАЖДОЙ ЛОКАЛЬНОЙ ОСИ, СМОТРИМ НА ТОРС ===");
        Line($"{"сустав",-8} | {"ось",-6} | {"гр.наклон вперёд",18} | {"гр.наклон вбок",16} | {"скручивание",12} | эффект");
        Line("---------|--------|--------------------|------------------|--------------|--------");

        foreach (var nm in new[] { "Spine", "Chest", "Neck" })
        {
            var t = Find(root, nm);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;

            foreach (var (axName, axDir) in new[] {
                ("X", Vector3.right), ("Y", Vector3.up), ("Z", Vector3.forward) })
            {
                var (fwd, side, twist) = Measure(root, rig, mus, t, j, axDir, 30f);
                string effect;
                if (Mathf.Abs(fwd) > Mathf.Abs(side) && Mathf.Abs(fwd) > Mathf.Abs(twist))
                    effect = "НАКЛОН ВПЕРЁД";
                else if (Mathf.Abs(side) > Mathf.Abs(twist))
                    effect = "наклон вбок";
                else
                    effect = "СКРУЧИВАНИЕ";

                Line($"{nm,-8} | {axName,-6} | {fwd,18:F1} | {side,16:F1} | {twist,12:F1} | {effect}");
            }
            Line("");
        }

        Line("=== ВЕРДИКТ ===");
        Line("Если у Spine все три оси дают СКРУЧИВАНИЕ или наклон вбок, но НЕТ");
        Line("наклона вперёд — значит шарнир не умеет выпрямлять спину вперёд/назад,");
        Line("и торс обречён болтаться. Тогда надо менять конфигурацию шарнира.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    /// <summary>Подать поворот и замерить, как изменился торс.</summary>
    static (float fwd, float side, float twist) Measure(
        GameObject root, RagdollRig rig, RoxyMuscles mus,
        Transform bone, ConfigurableJoint j, Vector3 localAxis, float deg)
    {
        ResetPose(rig, mus);

        var chest = Find(root, "Chest");
        var pelvis = rig.pelvis;
        Quaternion chest0 = chest.rotation;
        Vector3 up0 = (chest.position - pelvis.position).normalized;
        Vector3 right0 = chest.right;

        // поворот вокруг ЛОКАЛЬНОЙ оси кости
        Vector3 axLocal = bone.InverseTransformDirection(bone.TransformDirection(localAxis)).normalized;
        j.targetRotation = Quaternion.AngleAxis(deg, axLocal);
        var d = j.slerpDrive;
        d.positionSpring = 20000f; d.positionDamper = 800f; d.maximumForce = 20000f;
        j.slerpDrive = d;

        for (int i = 0; i < 90; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        Vector3 up1 = (chest.position - pelvis.position).normalized;
        Quaternion chest1 = chest.rotation;

        // наклон вперёд = изменение проекции up на forward
        float fwd = (Vector3.Dot(up1, Vector3.forward) - Vector3.Dot(up0, Vector3.forward)) * 57.3f;
        float side = (Vector3.Dot(up1, Vector3.right) - Vector3.Dot(up0, Vector3.right)) * 57.3f;
        // скручивание = поворот вокруг вертикали
        Vector3 r0 = Vector3.ProjectOnPlane(right0, Vector3.up).normalized;
        Vector3 r1 = Vector3.ProjectOnPlane(chest1 * Vector3.right, Vector3.up).normalized;
        float twist = Vector3.SignedAngle(r0, r1, Vector3.up);

        return (fwd, side, twist);
    }

    static void ResetPose(RagdollRig rig, RoxyMuscles mus)
    {
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int i = 0; i < 10; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}