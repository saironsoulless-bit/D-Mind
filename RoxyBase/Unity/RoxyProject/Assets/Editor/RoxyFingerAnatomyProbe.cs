using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА ПАЛЬЦЕВ.
///
/// Заказчик: пальцы проходят сквозь всё, двигаются сами по себе, некоторые
/// выгибаются не туда. Нужны аккуратные капсулы, включённые столкновения,
/// гашение и правильная мускулатура.
///
/// Что меряем:
///   1. геометрия всех костей пальцев (размер, форма, ориентация)
///   2. анатомические пределы каждого шарнира пальца
///   3. есть ли у пальцев приводы и какая сила
///   4. какие столкновения включены/выключены
///   5. самопроизвольное движение (дрожание) при нулевой силе
///   6. выгибание не в ту сторону (проверка знака оси)
/// </summary>
public static class RoxyFingerAnatomyProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/finger_anatomy.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static bool IsFinger(string n)
    {
        return n.Contains("Index") || n.Contains("Middle") ||
               n.Contains("Ring") || n.Contains("Pinky") || n.Contains("Thumb");
    }

    [MenuItem("Roxy/Анатомия пальцев")]
    public static void Run()
    {
        R.Clear();
        Line($"# АНАТОМИЯ ПАЛЬЦЕВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        // ============ 1. ГЕОМЕТРИЯ ============
        Line("");
        Line("=== 1. ГЕОМЕТРИЯ КОСТЕЙ ПАЛЬЦЕВ ===");
        Line($"{"кость",-26} | {"масса",7} | {"коллайдер",-15} | {"размер в мире",22} | {"enabled",7}");

        int total = 0, withCol = 0, enabledCol = 0;
        var fingerBodies = new List<Rigidbody>();

        foreach (var rb in rig.bodies)
        {
            if (rb == null || !IsFinger(rb.name)) continue;
            total++;
            fingerBodies.Add(rb);

            var cols = rb.GetComponents<Collider>();
            if (cols.Length == 0)
            {
                Line($"{rb.name,-26} | {rb.mass,7:F3} | {"НЕТ",-15} | {"-",22} | -");
                continue;
            }
            withCol++;
            foreach (var c in cols)
            {
                if (c.enabled) enabledCol++;
                var b = c.bounds;
                Line($"{rb.name,-26} | {rb.mass,7:F3} | {c.GetType().Name,-15} | " +
                     $"({b.size.x:F3},{b.size.y:F3},{b.size.z:F3})".PadRight(22) + " | " +
                     $"{(c.enabled ? "да" : "НЕТ"),7}");
            }
        }
        Line($"ИТОГО костей пальцев: {total}, с коллайдером: {withCol}, включённых коллайдеров: {enabledCol}");

        // ============ 2. ПРЕДЕЛЫ СУСТАВОВ ============
        Line("");
        Line("=== 2. АНАТОМИЧЕСКИЕ ПРЕДЕЛЫ ===");
        Line($"{"сустав",-26} | {"X сгиб",-16} | {"Y",-12} | {"Z",-12} | привод?");

        foreach (var rb in fingerBodies)
        {
            var j = rb.GetComponent<ConfigurableJoint>();
            if (j == null) { Line($"{rb.name,-26} | БЕЗ ШАРНИРА"); continue; }

            string x = j.angularXMotion == ConfigurableJointMotion.Locked ? "Locked"
                     : $"{j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}°";
            string y = j.angularYMotion == ConfigurableJointMotion.Locked ? "Locked"
                     : $"±{j.angularYLimit.limit:F0}°";
            string z = j.angularZMotion == ConfigurableJointMotion.Locked ? "Locked"
                     : $"±{j.angularZLimit.limit:F0}°";

            bool driven = false;
            foreach (var m in mus.All) if (m.bone == rb.name) { driven = true; break; }

            Line($"{rb.name,-26} | {x,-16} | {y,-12} | {z,-12} | {(driven ? "ДА" : "нет")}");
        }

        // ============ 3. ПРИВОДЫ ============
        Line("");
        Line("=== 3. ПРИВОДЫ ПАЛЬЦЕВ ===");
        int driven0 = 0, drivenSome = 0;
        float maxSpring = 0f, maxForce = 0f;
        foreach (var rb in fingerBodies)
        {
            var j = rb.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            var d = j.slerpDrive;
            if (d.positionSpring > 0.01f || d.maximumForce > 0.01f)
            {
                drivenSome++;
                maxSpring = Mathf.Max(maxSpring, d.positionSpring);
                maxForce = Mathf.Max(maxForce, d.maximumForce);
            }
            else driven0++;
        }
        Line($"  с приводом: {drivenSome}, без привода: {driven0}");
        Line($"  макс spring={maxSpring:F0}, макс maxForce={maxForce:F0}");
        Line($"  мышц в контроллере всего: {mus.Count}");

        // ============ 4. САМОПРОИЗВОЛЬНОЕ ДВИЖЕНИЕ ============
        Line("");
        Line("=== 4. ДВИЖЕНИЕ ПРИ НУЛЕВОЙ СИЛЕ (2 с) ===");

        // расслабить всё
        mus.RelaxAll();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        var restRot = new Dictionary<string, Quaternion>();
        foreach (var rb in fingerBodies) restRot[rb.name] = rb.transform.localRotation;

        float maxDrift = 0f; string worstBone = "-";
        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i < 10) continue;
            foreach (var rb in fingerBodies)
            {
                float a = Quaternion.Angle(rb.transform.localRotation, restRot[rb.name]);
                if (a > maxDrift) { maxDrift = a; worstBone = rb.name; }
            }
        }
        Line($"  макс отклонение пальца за 2 с: {maxDrift:F1}° ({worstBone})");
        Line($"  {(maxDrift > 20f ? "ПАЛЬЦЫ ДВИГАЮТСЯ САМИ" : "пальцы относительно спокойны")}");

        // ============ 5. СТОЛКНОВЕНИЯ ============
        Line("");
        Line("=== 5. СТОЛКНОВЕНИЯ ПАЛЬЦЕВ ===");
        var cols2 = new List<(Collider c, string name)>();
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            foreach (var c in rb.GetComponents<Collider>())
                if (c != null && c.enabled) cols2.Add((c, rb.name));
        }

        int ignoredFinger = 0, activeFinger = 0;
        for (int i = 0; i < cols2.Count; i++)
        {
            if (!IsFinger(cols2[i].name)) continue;
            for (int k = i + 1; k < cols2.Count; k++)
            {
                var (ca, na) = cols2[i];
                var (cb, nb) = cols2[k];
                if (ca == cb) continue;
                bool ign = rig.IsPairIgnored(ca, cb);
                bool otherFinger = IsFinger(nb);
                if (ign) ignoredFinger++;
                else if (otherFinger) activeFinger++;
            }
        }
        Line($"  пар палец-палец игнорируется: {ignoredFinger}");
        Line($"  пар палец-палец активно: {activeFinger}");

        // ============ 6. ВЫГИБАНИЕ НЕ В ТУ СТОРОНУ ============
        Line("");
        Line("=== 6. НАПРАВЛЕНИЕ СГИБА (проверка знака) ===");
        Line($"{"сустав",-26} | {"ось",-20} | {"диапазон",-14} | вердикт");

        foreach (var rb in fingerBodies)
        {
            var j = rb.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            float lo = j.lowAngularXLimit.limit;
            float hi = j.highAngularXLimit.limit;

            string verdict;
            if (j.angularXMotion == ConfigurableJointMotion.Locked)
                verdict = "ЗАБЛОКИРОВАН (не сгибается)";
            else if (hi - lo < 5f)
                verdict = "УЗКИЙ диапазон";
            else if (lo > 0f && hi > 0f)
                verdict = "только вперёд — ок для пальца";
            else if (lo < 0f && hi < 0f)
                verdict = "только назад — ПРОВЕРИТЬ";
            else
                verdict = "двусторонний — палец может выгнуться назад!";

            Line($"{rb.name,-26} | {j.axis,-20} | {lo:F0}..{hi:F0}°".PadRight(64) + $" | {verdict}");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}