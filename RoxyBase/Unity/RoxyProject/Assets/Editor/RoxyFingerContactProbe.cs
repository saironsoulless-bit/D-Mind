using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// С ЧЕМ СТАЛКИВАЮТСЯ ПАЛЬЦЫ И ПОЧЕМУ ДРОЖАТ.
///
/// Игнор палец-палец включён (1378 пар), но дрожание 349 рад/с осталось.
/// Значит пальцы бьются о ЧТО-ТО ещё: кисть, ладонь, соседнюю фалангу
/// через кисть, или о тело.
/// </summary>
public static class RoxyFingerContactProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/finger_contact.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static bool IsFinger(string n) =>
        n.Contains("Index") || n.Contains("Middle") || n.Contains("Ring") ||
        n.Contains("Pinky") || n.Contains("Thumb");

    [MenuItem("Roxy/С чем сталкиваются пальцы")]
    public static void Run()
    {
        R.Clear();
        Line($"# КОНТАКТЫ ПАЛЬЦЕВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        // расслабить и дать 2 с
        rig.SetFrozen(true);
        mus.RelaxAll();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        for (int i = 0; i < 120; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        // собрать все коллайдеры
        var cols = new List<(Collider c, string name)>();
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            foreach (var c in rb.GetComponents<Collider>())
                if (c != null && c.enabled) cols.Add((c, rb.name));
        }

        // найти ВСЕ активные пересечения с участием пальцев
        Line("");
        Line("=== АКТИВНЫЕ ПЕРЕСЕЧЕНИЯ С ПАЛЬЦАМИ ===");
        Line($"{"кость A",-26} | {"кость B",-26} | проникновение");

        var hits = new List<(string a, string b, float pen)>();
        for (int i = 0; i < cols.Count; i++)
        {
            if (!IsFinger(cols[i].name)) continue;
            var (ca, na) = cols[i];

            for (int j = 0; j < cols.Count; j++)
            {
                if (i == j) continue;
                var (cb, nb) = cols[j];
                if (ca == cb) continue;
                if (rig.IsPairIgnored(ca, cb)) continue;   // игнор не считаем

                if (Physics.ComputePenetration(ca, ca.transform.position, ca.transform.rotation,
                                               cb, cb.transform.position, cb.transform.rotation,
                                               out _, out float pen) && pen > 0.002f)
                    hits.Add((na, nb, pen));
            }
        }

        hits.Sort((x, y) => y.pen.CompareTo(x.pen));
        foreach (var h in hits.Take(25))
            Line($"{h.a,-26} | {h.b,-26} | {h.pen * 100:F2} см");
        Line($"ВСЕГО пар: {hits.Count}");

        // сводка: с какими костями сталкиваются пальцы
        Line("");
        Line("=== СВОДКА ПО КОСТЯМ ===");
        var groups = new Dictionary<string, int>();
        foreach (var h in hits)
        {
            string other = IsFinger(h.a) ? h.b : h.a;
            groups[other] = groups.TryGetValue(other, out var c) ? c + 1 : 1;
        }
        foreach (var kv in groups.OrderByDescending(k => k.Value).Take(12))
            Line($"  {kv.Key,-30}: {kv.Value} контактов");

        // дрожание: какая кость быстрее всех
        Line("");
        Line("=== СКОРОСТИ ПАЛЬЦЕВ ===");
        var speeds = new List<(string n, float v)>();
        foreach (var rb in rig.bodies)
        {
            if (rb == null || !IsFinger(rb.name)) continue;
            speeds.Add((rb.name, rb.angularVelocity.magnitude));
        }
        speeds.Sort((a, b) => b.v.CompareTo(a.v));
        foreach (var s in speeds.Take(8))
            Line($"  {s.n,-28}: {s.v:F1} рад/с");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}