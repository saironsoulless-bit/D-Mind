using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ГЕОМЕТРИЯ ОПОРЫ: где реально касается пол подошва и лежит ли ЦМ внутри
/// этого многоугольника.
///
/// ЗАМЕР: ни PD, ни «обе стратегии» не держат стойку (2.8-3.0 с). Значит либо
/// поза вне равновесия, либо площадь опоры крошечная. Подошва набрана сферами
/// r=3 см; каждая сфера касается пола ТОЧКОЙ. Смотрим список точек и
/// проекцию ЦМ.
/// </summary>
public static class RoxySupportProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\support_geom.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[SUP] " + s); }

    [MenuItem("Roxy/Геометрия опоры: касания и ЦМ")]
    public static void Run()
    {
        R.Clear();
        L($"# ГЕОМЕТРИЯ ОПОРЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.25f);
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
        for (int k = 0; k < 6; k++) mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], 0f, 0f);
        Physics.SyncTransforms();
        // дать улечься 0.5 с
        for (int i = 0; i < 30; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        var hips = Find(root, "Hips");

        var pts = new List<Vector3>();
        foreach (var f in new[] { lf, rf })
        {
            if (f == null) continue;
            foreach (var c in f.GetComponents<Collider>())
            {
                var sc = c as SphereCollider;
                if (sc == null) continue;
                Vector3 cw = sc.bounds.center;
                float r = sc.radius * Mathf.Max(sc.transform.lossyScale.x, 1e-4f);
                pts.Add(new Vector3(cw.x, 0f, cw.z));   // точка касания пола
            }
        }

        float minX = 9f, maxX = -9f, minZ = 9f, maxZ = -9f;
        foreach (var p in pts) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z); }
        L($"точек касания: {pts.Count}");
        L($"опора: X [{minX * 100:F1}, {maxX * 100:F1}] см (ширина {(maxX - minX) * 100:F1} см), " +
          $"Z [{minZ * 100:F1}, {maxZ * 100:F1}] см (длина {(maxZ - minZ) * 100:F1} см)");
        L($"площадь опоры ≈ {(maxX - minX) * (maxZ - minZ) * 10000f:F0} см²");

        bal.Step(1f / 60f);
        Vector3 com = bal.com;
        L($"ЦМ: x={com.x * 100:F1} см, z={com.z * 100:F1} см, y={com.y * 100:F1} см");
        bool inside = com.x > minX && com.x < maxX && com.z > minZ && com.z < maxZ;
        L($"ЦМ ВНУТРИ многоугольника опоры: {(inside ? "ДА" : "НЕТ")}");
        if (!inside)
        {
            L($"  запас до края: x слева {(com.x - minX) * 100:F1} см, справа {(maxX - com.x) * 100:F1} см; " +
              $"z назад {(com.z - minZ) * 100:F1} см, вперёд {(maxZ - com.z) * 100:F1} см");
        }

        // проверим, что она держится на КАЖДОЙ ноге (одноопорно) — для этапа 2
        L("");
        L("Сравнение со человеческой опорой: стопа 26 см x 9 см = 234 см² на ногу.");

        Finish();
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
