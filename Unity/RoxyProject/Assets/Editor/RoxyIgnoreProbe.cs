using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// КАКИЕ ПАРЫ ТЕРЯЮТСЯ ИЗ-ЗА ПРАВИЛА «ПЕРЕКРЫВАЮТСЯ В СТАРТЕ».
///
/// Заказчик: руки проходят сквозь бёдра, грудь и пол.
/// В BuildIgnorePairs есть правило: если пара коллайдеров пересекается
/// в стартовой позе — столкновения отключаются НАВСЕГДА.
/// Руки висят рядом с бёдрами, поэтому эта пара попадает в исключения,
/// и потом рука свободно проходит сквозь тело.
/// </summary>
public static class RoxyIgnoreProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/ignore_pairs.log";

    [MenuItem("Roxy/Какие пары игнорируются")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        Line($"# ИГНОРИРУЕМЫЕ ПАРЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        // собрать коллайдеры по телам
        var list = new List<(Collider c, string name)>();
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            foreach (var c in rb.GetComponents<Collider>())
                if (c != null && c.enabled) list.Add((c, rb.name));
        }
        Line($"всего коллайдеров: {list.Count}");

        // найти пары, которые пересекаются в СТАРТОВОЙ позе
        Line("");
        Line("=== ПЕРЕСЕКАЮТСЯ В СТАРТОВОЙ ПОЗЕ (будут игнорироваться) ===");
        Line($"{"кость A",-20} | {"кость B",-20} | проникновение");

        var overlaps = new List<(string a, string b, float pen)>();
        for (int i = 0; i < list.Count; i++)
        {
            for (int j = i + 1; j < list.Count; j++)
            {
                var (ca, na) = list[i];
                var (cb, nb) = list[j];
                if (ca == cb) continue;

                if (Physics.ComputePenetration(ca, ca.transform.position, ca.transform.rotation,
                                               cb, cb.transform.position, cb.transform.rotation,
                                               out _, out float pen) && pen > 0.0005f)
                    overlaps.Add((na, nb, pen));
            }
        }

        overlaps.Sort((x, y) => y.pen.CompareTo(x.pen));
        foreach (var o in overlaps)
            Line($"{o.a,-20} | {o.b,-20} | {o.pen * 100:F2} см");
        Line($"ИТОГО пар: {overlaps.Count}");

        // отдельно: есть ли среди них рука-бедро / рука-грудь
        Line("");
        Line("=== ОПАСНЫЕ ПАРЫ (рука с телом) ===");
        bool found = false;
        foreach (var o in overlaps)
        {
            bool armA = IsArm(o.a), armB = IsArm(o.b);
            bool bodyA = IsBody(o.a), bodyB = IsBody(o.b);
            if ((armA && bodyB) || (armB && bodyA))
            {
                Line($"  {o.a} <-> {o.b}: {o.pen * 100:F2} см");
                found = true;
            }
        }
        if (!found) Line("  нет");

        // проверить, реально ли IgnoreCollision применён
        Line("");
        Line("=== ПРОВЕРКА IgnoreCollision ===");
        var lh = Find(root, "Left Hand");
        var lleg = Find(root, "Left leg");
        var lchest = Find(root, "Chest");
        if (lh != null && lleg != null)
        {
            var ca = lh.GetComponent<Collider>();
            var cb = lleg.GetComponent<Collider>();
            if (ca != null && cb != null)
            {
                bool ign = rig.IsPairIgnored(ca, cb);
                Line($"  Left Hand <-> Left leg игнорируется: {ign}");
            }
        }
        if (lh != null && lchest != null)
        {
            var ca = lh.GetComponent<Collider>();
            var cb = lchest.GetComponent<Collider>();
            if (ca != null && cb != null)
            {
                bool ign = rig.IsPairIgnored(ca, cb);
                Line($"  Left Hand <-> Chest игнорируется: {ign}");
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static bool IsArm(string n) =>
        n.Contains("Arm") || n.Contains("Elbow") || n.Contains("Hand") ||
        n.Contains("Index") || n.Contains("Middle") || n.Contains("Ring") ||
        n.Contains("Pinky") || n.Contains("Thumb") || n.Contains("Shoulder");

    static bool IsBody(string n) =>
        n == "Hips" || n == "Spine" || n == "Chest" || n == "Neck" ||
        n == "Head" || n == "Left leg" || n == "Right leg";

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}