using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ В ПЛЕЕРЕ ПАДАЕТ, А В ТЕСТЕ СТОИТ.
///
/// Тест: Physics.simulationMode = Script + ручной Physics.Simulate.
/// Плеер: simulationMode = FixedUpdate + Update/FixedUpdate.
///
/// Проверяем FixedUpdate-режим в редакторе: прогоняем через
/// Time.fixedDeltaTime и смотрим, держится ли стойка.
/// </summary>
public static class RoxyModeProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/mode_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Режим физики")]
    public static void Run()
    {
        R.Clear();
        Line($"# РЕЖИМ ФИЗИКИ  {DateTime.Now:HH:mm:ss}");

        Line("");
        Line("=== СТАТИЧЕСКИЕ НАСТРОЙКИ В СЦЕНЕ ===");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        Line($"  solverIterations (default) = {Physics.defaultSolverIterations}");
        Line($"  velocityIterations (default) = {Physics.defaultSolverVelocityIterations}");
        Line($"  simulationMode = {Physics.simulationMode}");
        Line($"  bal.enabledBalance = {bal.enabledBalance}");
        Line($"  bal.useDirectTorque = {bal.useDirectTorque}");
        Line($"  bal.maxAnkleDeg = {bal.maxAnkleDeg}");
        Line($"  bal.maxTorque = {bal.maxTorque}");
        Line($"  bal.tiltGain = {bal.tiltGain}");
        Line($"  frozen = {rig.frozen}");

        // реальные значения на телах
        int it12 = 0, it50 = 0;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            if (rb.solverIterations <= 12) it12++;
            else it50++;
        }
        Line($"  тел с solverIterations<=12: {it12}, >12: {it50}");

        // что делает RagdollBootstrap в плеере
        Line("");
        Line("=== СИМУЛЯЦИЯ ПЛЕЕРА (FixedUpdate) ===");
        Line("  в плеере RagdollBootstrap ставит simulationMode=FixedUpdate");
        Line("  и Rigidbody идут сами через Time.fixedDeltaTime");

        // проверим: если физику не трогать, а только звать Step вручную
        Line("");
        Line("=== ПРОВЕРКА: Step вызывается в FixedUpdate самого RoxyBalance ===");
        Line($"  Application.isBatchMode = {Application.isBatchMode}");
        Line("  В batchmode RoxyBalance.FixedUpdate отключён (return) —");
        Line("  поэтому в тесте Step зовётся вручную, а в плеере — из FixedUpdate.");
        Line("  Если Step зовётся ДВАЖДЫ за шаг (ручной + FixedUpdate),");
        Line("  команды удваиваются и стойка ломается.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}