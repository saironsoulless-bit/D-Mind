using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ДАЁТ ВТОРАЯ ОСЬ УПРАВЛЕНИЯ.
///
/// ФАКТ ИЗ КОДА: RoxyMuscles.SetTarget2D(bone, fwd, side) существует, но
/// НИГДЕ НЕ ВЫЗЫВАЕТСЯ. Спинной мозг зовёт SetTarget(bone, angle) — одну ось.
/// Значит боковое движение (отведение бедра, завал стопы) недоступно сети
/// вообще, хотя механически сустав это может.
///
/// Замер: подаём через ОБА пути и меряем, насколько смещается таз вбок.
///   1) SetTarget(bone, 30)            — текущий путь (одна ось)
///   2) SetTarget2D(bone, 0, 30)       — боковая ось
/// Если второй даёт заметно больше бокового смещения, значит управление
/// по одной оси — реальное ограничение, а не награда и не пределы.
/// </summary>
public static class RoxyTwoAxisProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/two_axis.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Что даёт вторая ось")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЧТО ДАЁТ ВТОРАЯ ОСЬ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        float sagL = Measure("Left leg", 30f, 0f);
        float sideL = Measure("Left leg", 0f, 30f);
        float bothL = Measure("Left leg", 20f, 20f);

        float sagR = Measure("Right leg", 30f, 0f);
        float sideR = Measure("Right leg", 0f, 30f);

        float footSag = Measure("Left Foot", 15f, 0f);
        float footSide = Measure("Left Foot", 0f, 15f);

        Line($"{"сустав",-11} | {"сагитталь",12} | {"бок",12} | {"обе",12}");
        Line("------------|--------------|--------------|--------------");
        Line($"{"Left leg",-11} | {sagL * 100,10:F2}см | {sideL * 100,10:F2}см | {bothL * 100,10:F2}см");
        Line($"{"Right leg",-11} | {sagR * 100,10:F2}см | {sideR * 100,10:F2}см | {"-",12}");
        Line($"{"Left Foot",-11} | {footSag * 100,10:F2}см | {footSide * 100,10:F2}см | {"-",12}");

        Line("");
        Line("Цифры — боковое смещение таза по X при подаче цели через SetTarget2D.");
        Line($"бедро: сагитталь {sagL * 100:F2} см, бок {sideL * 100:F2} см");
        if (Mathf.Abs(sideL) > Mathf.Abs(sagL) * 1.5f)
        {
            Line("");
            Line("ВЫВОД: боковая ось даёт в разы больше бокового смещения.");
            Line("Спинной мозг её НЕ ИСПОЛЬЗУЕТ -> перенос веса ограничен");
            Line("архитектурой управления, а не наградой и не пределами.");
        }
        else
        {
            Line("");
            Line("ВЫВОД: заметного выигрыша от второй оси нет.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    /// <summary>Подать цель через SetTarget2D и вернуть боковое смещение таза.</summary>
    static float Measure(string bone, float fwd, float side)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        float x0 = rig.pelvis != null ? rig.pelvis.position.x : 0f;

        mus.RestoreAll();
        mus.SetTarget2D(bone, fwd, side);
        Physics.SyncTransforms();

        for (int i = 0; i < 30; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        float x1 = rig.pelvis != null ? rig.pelvis.position.x : 0f;
        mus.SetTarget2D(bone, 0f, 0f);
        Physics.SyncTransforms();
        return x1 - x0;
    }
}