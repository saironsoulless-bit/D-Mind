using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО РЕАЛЬНО В СЕНСОРАХ ВЕСА.
///
/// ЗАМЕР: после добавления веса в сенсоры (без деления на 200)
/// стойка упала с 99% до 18%. Значит вес выходит за диапазон 0..1,
/// и сеть получает мусор вместо сигнала.
///
/// RoxySkin.weightLeft — это СУММА давлений зон (до 400+), а не доля!
/// Я поставил Clamp01, но если weightLeft = 392, то clamp даёт 1.0
/// всегда — сеть видит "вся нагрузка на левой" и валится.
///
/// Проверяем реальные значения.
/// </summary>
public static class RoxyWeightValues
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/weight_values.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Значения веса")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЗНАЧЕНИЯ ВЕСА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);

        Line($"{"t",5} | {"weightL",10} | {"weightR",10} | {"сумма",10} | {"давл.Л",10} | {"давл.П",10}");
        Line("------|------------|------------|------------|------------|------------");

        for (int i = 0; i < 60; i++)
        {
            skin.Sense();
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();

            if (i % 10 == 0)
            {
                float sumL = 0f, sumR = 0f;
                for (int z = 0; z < RoxySkin.FootZones; z++)
                {
                    sumL += skin.footPressureL[z];
                    sumR += skin.footPressureR[z];
                }
                Line($"{i / 60f,5:F2} | {skin.weightLeft,10:F1} | {skin.weightRight,10:F1} | " +
                     $"{skin.weightLeft + skin.weightRight,10:F1} | {sumL,10:F1} | {sumR,10:F1}");
            }
        }

        Line("");
        Line("=== ВЫВОД ===");
        Line($"  pressureScale = {skin.pressureScale:F0}");
        Line("  Если weightLeft ~400, то Clamp01 даёт 1.0 ВСЕГДА —");
        Line("  сеть видит константу вместо сигнала, и стойка рушится.");
        Line("  Нужно ДЕЛИТЬ на сумму: weightLeft / (weightLeft + weightRight).");

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}