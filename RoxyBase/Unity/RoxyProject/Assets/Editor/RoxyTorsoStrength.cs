using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СКОЛЬКО СИЛЫ НУЖНО СПИНЕ, ЧТОБЫ НЕ ЗАВАЛИВАТЬСЯ.
///
/// ЗАМЕР (body_diag): выше таза 38.3 кг — 37% всей массы, рычаг 0.244 м.
/// Грудная клетка 18.2 кг ТЯЖЕЛЕЕ таза (15.6 кг).
///
/// При этом тонус торса 0.25, а maxForce = 500 * 0.25 = 125 Н — то есть
/// спина держит всего 125 Н, тогда как на неё давит 38.3 кг * 9.81 = 376 Н.
/// Она физически не может удержать верх — отсюда «болтается».
///
/// Проверяем: сколько реально Н нужно, чтобы удержать торс вертикально.
/// </summary>
public static class RoxyTorsoStrength
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/torso_strength.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Сила торса")]
    public static void Run()
    {
        R.Clear();
        Line($"# СИЛА ТОРСА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        // 1. сколько Н весит то, что надо держать
        float massAbove = 0f;
        float hipsY = rig.pelvis.position.y;
        foreach (var rb in rig.bodies)
            if (rb != null && rb.position.y > hipsY + 0.05f) massAbove += rb.mass;
        float weightN = massAbove * 9.81f;

        Line($"масса выше таза: {massAbove:F1} кг -> вес {weightN:F0} Н");
        Line("");

        // 2. текущая сила каждого сустава торса
        Line($"{"сустав",-12} | {"группа",-8} | {"spring",8} | {"damper",8} | {"maxF",8} | {"тонус",7} | реальный maxF");
        Line("-------------|----------|----------|----------|----------|---------|-------------");

        foreach (var nm in new[] { "Spine", "Chest", "Neck", "Head" })
        {
            var t = Find(root, nm);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;

            string grp = "-";
            foreach (var m in mus.All) if (m.bone == nm) { grp = m.group; break; }

            float spring = RoxyMuscles.SpringFor(grp);
            float damper = RoxyMuscles.DamperFor(grp);
            float maxF = RoxyMuscles.ForceFor(grp);
            // тонус из спинного мозга
            float tone = grp == "torso" ? 0.25f : 0.30f;
            Line($"{nm,-12} | {grp,-8} | {spring,8:F0} | {damper,8:F0} | {maxF,8:F0} | {tone,7:F2} | {maxF * tone,10:F0} Н");
        }

        Line("");
        Line($"ВЫВОД: чтобы держать {weightN:F0} Н верхней массы,");
        Line($"       сила сустава должна быть ВЫШЕ этого.");
        Line("");

        // 3. эксперимент: держится ли торс при разной силе
        Line("=== ЭКСПЕРИМЕНТ: держим торс силой X, смотрим наклон за 5 с ===");
        Line($"{"maxForce",10} | {"наклон через 5 с",18} | вердикт");
        Line("-----------|--------------------|--------");

        foreach (float testForce in new[] { 500f, 2000f, 5000f, 12000f, 25000f })
        {
            ResetPose(rig, mus);

            // всем суставам торса ставим БОЛЬШУЮ силу и цель = покой
            foreach (var nm in new[] { "Spine", "Chest", "Neck", "Head" })
            {
                var t = Find(root, nm);
                if (t == null) continue;
                var j = t.GetComponent<ConfigurableJoint>();
                if (j == null) continue;
                j.rotationDriveMode = RotationDriveMode.Slerp;
                j.targetRotation = Quaternion.identity;
                var d = j.slerpDrive;
                d.positionSpring = 20000f;
                d.positionDamper = 800f;
                d.maximumForce = testForce;
                j.slerpDrive = d;
            }

            for (int i = 0; i < 300; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            // наклон груди от вертикали
            var chest = Find(root, "Chest");
            float tilt = Vector3.Angle(chest.position - rig.pelvis.position, Vector3.up);
            float hPct = 100f * rig.pelvis.position.y / Mathf.Max(0.01f, hipsY);

            string v = tilt < 15f ? "ДЕРЖИТ" : (tilt < 40f ? "заваливается" : "упала");
            Line($"{testForce,10:F0} | {tilt,18:F1}° | {v} (высота {hPct:F0}%)");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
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