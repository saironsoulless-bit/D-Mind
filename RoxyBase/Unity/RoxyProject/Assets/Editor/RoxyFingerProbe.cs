using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ОТКУДА ДРОЖАНИЕ ПАЛЬЦЕВ.
///
/// Заказчик: пальцы шароёбит ДАЖЕ С ВЫКЛЮЧЕННЫМИ МЫШЦАМИ. Значит причина
/// не в приводах, а в столкновениях или в геометрии коллайдеров.
///
/// Проверяем по шагам:
///   1. геометрия коллайдеров пальцев (размер против меша)
///   2. дрожание при полностью заблокированных суставах
///   3. дрожание при полностью отключённых коллайдерах пальцев
///   4. с чем именно сталкиваются пальцы
/// </summary>
public static class RoxyFingerProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/finger_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static bool IsFinger(string n)
    {
        return n.Contains("Index") || n.Contains("Middle") ||
               n.Contains("Ring") || n.Contains("Pinky") || n.Contains("Thumb");
    }

    [MenuItem("Roxy/Диагностика пальцев")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА ПАЛЬЦЕВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // ---------- 1. ГЕОМЕТРИЯ КОЛЛАЙДЕРОВ ----------
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        Line("");
        Line("=== КОЛЛАЙДЕРЫ ПАЛЬЦЕВ ===");
        Line($"{"кость",-24} | {"масса",7} | {"тип",-16} | {"размер в мире",20} | {"поворот от Y",12}");

        int fingerBones = 0;
        foreach (var rb in rig.bodies)
        {
            if (rb == null || !IsFinger(rb.name)) continue;
            fingerBones++;
            var cols = rb.GetComponents<Collider>();
            if (cols.Length == 0) { Line($"  {rb.name,-22} | коллайдеров НЕТ"); continue; }
            foreach (var c in cols)
            {
                var b = c.bounds;
                Line($"  {rb.name,-22} | {rb.mass,7:F3} | {c.GetType().Name,-16} | " +
                     $"({b.size.x:F3},{b.size.y:F3},{b.size.z:F3})".PadRight(20) + " | " +
                     $"{Vector3.Angle(rb.transform.up, Vector3.up),10:F0}°");
            }
        }
        Line($"  костей пальцев: {fingerBones}");

        // ---------- 2. ДРОЖАНИЕ: БАЗА ----------
        Line("");
        Line("=== ДРОЖАНИЕ (макс угловая скорость пальца, рад/с) ===");

        float Tremor(string label, Action<GameObject, RagdollRig> setup)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var rt = GameObject.Find("ROXY_MASTER");
            var rg = rt.GetComponent<RagdollRig>();
            var mu = rt.GetComponent<RoxyMuscles>();
            var ba = rt.GetComponent<RoxyBalance>();
            rg.EnsureInit(); mu.EnsureInit(); ba.EnsureInit();

            rg.SetFrozen(true);
            mu.PrepareForStance();
            setup(rt, rg);
            rg.SetFrozen(false);
            Physics.SyncTransforms();

            // 2 секунды
            float peak = 0f; string worst = "-";
            for (int i = 0; i < 120; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                if (i < 20) continue;   // пропустить первый контакт
                foreach (var rb in rg.bodies)
                {
                    if (rb == null || !IsFinger(rb.name)) continue;
                    float sp = rb.angularVelocity.magnitude;
                    if (sp > peak) { peak = sp; worst = rb.name; }
                }
            }
            Line($"  {label,-46}: {peak,7:F1} рад/с  ({worst})");
            return peak;
        }

        Tremor("A. как есть", (r, g) => { });

        Tremor("B. мышцы выключены (RelaxAll)", (r, g) =>
        {
            r.GetComponent<RoxyMuscles>().RelaxAll();
        });

        Tremor("C. ВСЕ суставы Locked", (r, g) =>
        {
            foreach (var j in r.GetComponentsInChildren<ConfigurableJoint>(true))
            {
                j.angularXMotion = ConfigurableJointMotion.Locked;
                j.angularYMotion = ConfigurableJointMotion.Locked;
                j.angularZMotion = ConfigurableJointMotion.Locked;
            }
        });

        Tremor("D. коллайдеры пальцев ВЫКЛ", (r, g) =>
        {
            foreach (var rb in g.bodies)
            {
                if (rb == null || !IsFinger(rb.name)) continue;
                foreach (var c in rb.GetComponents<Collider>()) c.enabled = false;
            }
        });

        Tremor("E. мышцы ВЫКЛ + коллайдеры пальцев ВЫКЛ", (r, g) =>
        {
            r.GetComponent<RoxyMuscles>().RelaxAll();
            foreach (var rb in g.bodies)
            {
                if (rb == null || !IsFinger(rb.name)) continue;
                foreach (var c in rb.GetComponents<Collider>()) c.enabled = false;
            }
        });

        // ---------- 3. С ЧЕМ СТАЛКИВАЮТСЯ ----------
        Line("");
        Line("=== С ЧЕМ КОНТАКТИРУЮТ ПАЛЬЦЫ (за 2 с) ===");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        var mus2 = root.GetComponent<RoxyMuscles>();
        var bal2 = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus2.EnsureInit(); bal2.EnsureInit();

        rig.SetFrozen(true);
        mus2.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        var contacts = new Dictionary<string, int>();
        for (int i = 0; i < 120; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        // опросить контакты через OverlapSphere вокруг каждого пальца
        foreach (var rb in rig.bodies)
        {
            if (rb == null || !IsFinger(rb.name)) continue;
            var col = rb.GetComponent<Collider>();
            if (col == null) continue;
            var b = col.bounds;
            var hits = Physics.OverlapBox(b.center, b.extents * 1.1f,
                rb.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h == col) continue;
                var orb = h.attachedRigidbody;
                if (orb == null) continue;
                if (orb == rb) continue;
                string key = $"{rb.name} <-> {orb.name}";
                contacts[key] = contacts.TryGetValue(key, out var c) ? c + 1 : 1;
            }
        }
        Line($"  пар контакта: {contacts.Count}");
        foreach (var kv in contacts.OrderByDescending(k => k.Value).Take(20))
            Line($"    {kv.Key}");

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}