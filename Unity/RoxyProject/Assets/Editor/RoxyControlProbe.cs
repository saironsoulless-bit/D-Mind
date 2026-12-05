using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// КАЛИБРОВКА УПРАВЛЕНИЯ (знак и сила).
///
/// Определяет эмпирически, куда уходит ЦМ при положительной команде
/// голеностопа. Без этого регулятор может раскачивать куклу вместо
/// стабилизации — знак ошибки в управлении опаснее отсутствия управления.
///
/// Замер: фиксируем позу, подаём +X° на оба голеностопа, ждём 0.4 с,
/// смотрим ΔЦМ. Потом −X°. Сравниваем.
/// </summary>
public static class RoxyControlProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/control_probe.log";

    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }
    static void Head(string s) { Line(""); Line("== " + s + " =="); }

    [MenuItem("Roxy/Калибровка управления")]
    public static void Run()
    {
        R.Clear();
        Line($"# КАЛИБРОВКА УПРАВЛЕНИЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("нет сцены"); EditorApplication.Exit(1); return; }
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        Line($"тел={rig.bodies.Length} приводов={mus.Count}");

        // ---------- A. отклик ЦМ на команду голеностопа ----------
        Head("A. ОТКЛИК ЦМ НА КОМАНДУ ГОЛЕНОСТОПА");
        Line("  команда | ΔЦМ.z (вперёд) | ΔЦМ.x (вбок) | наклон вперёд | наклон вбок");

        foreach (float cmd in new[] { 0f, 5f, 10f, -5f, -10f })
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = false;      // ручное управление
            Physics.SyncTransforms();

            // дать устояться 0.2 с без команд
            mus.SetTarget("Left Foot", 0f);
            mus.SetTarget("Right Foot", 0f);
            for (int i = 0; i < 12; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            bal.Step(1f / 60f);
            Vector3 com0 = bal.com;
            float tilt0 = bal.tiltFwdDeg;

            mus.SetTarget("Left Foot", cmd);
            mus.SetTarget("Right Foot", cmd);
            for (int i = 0; i < 24; i++)   // 0.4 с
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            bal.Step(1f / 60f);
            Vector3 com1 = bal.com;

            Line($"  {cmd,7:F0}° | {(com1.z - com0.z) * 100,14:F2} см | " +
                 $"{(com1.x - com0.x) * 100,11:F2} см | " +
                 $"{bal.tiltFwdDeg - tilt0,12:F2}° | {bal.tiltSideDeg,10:F2}°");
        }

        // ---------- B. симметричная команда (дифференциал) ----------
        Head("B. ДИФФЕРЕНЦИАЛЬНАЯ КОМАНДА (перенос веса)");
        Line("  L | R | ΔЦМ.x");
        foreach (var (l, r) in new[] { (5f, -5f), (-5f, 5f), (5f, 5f) })
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = false;
            Physics.SyncTransforms();
            mus.SetTarget("Left Foot", 0f); mus.SetTarget("Right Foot", 0f);
            for (int i = 0; i < 12; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            bal.Step(1f / 60f);
            Vector3 c0 = bal.com;
            mus.SetTarget("Left Foot", l); mus.SetTarget("Right Foot", r);
            for (int i = 0; i < 24; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            bal.Step(1f / 60f);
            Line($"  {l,4:F0} | {r,4:F0} | {(bal.com.x - c0.x) * 100,7:F2} см");
        }

        // ---------- C. отклик бедра ----------
        Head("C. ОТКЛИК ЦМ НА КОМАНДУ БЕДРА");
        Line("  команда | ΔЦМ.z | наклон вперёд");
        foreach (float cmd in new[] { 5f, -5f })
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = false;
            Physics.SyncTransforms();
            mus.SetTarget("Left leg", 0f); mus.SetTarget("Right leg", 0f);
            for (int i = 0; i < 12; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            bal.Step(1f / 60f);
            Vector3 c0 = bal.com; float t0 = bal.tiltFwdDeg;
            mus.SetTarget("Left leg", cmd); mus.SetTarget("Right leg", cmd);
            for (int i = 0; i < 24; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            bal.Step(1f / 60f);
            Line($"  {cmd,7:F0}° | {(bal.com.z - c0.z) * 100,7:F2} см | {bal.tiltFwdDeg - t0,12:F2}°");
        }

        // ---------- D. предельный восстанавливающий момент ----------
        Head("D. ПРЕДЕЛ ГОЛЕНОСТОПА (насколько сильно можно толкнуть)");
        rig.ResetPose();
        rig.SetFrozen(false);
        mus.RestoreAll();
        bal.enabledBalance = false;
        Physics.SyncTransforms();
        mus.SetTarget("Left Foot", 0f); mus.SetTarget("Right Foot", 0f);
        for (int i = 0; i < 12; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        var footJ = Find(root, "Left Foot").GetComponent<ConfigurableJoint>();
        var d = footJ.slerpDrive;
        Line($"  привод стопы: spring={d.positionSpring:F0} damper={d.positionDamper:F0} " +
             $"maxForce={d.maximumForce:F0}");

        // масса и высота ЦМ — для оценки момента гравитации
        float totalMass = 0f;
        foreach (var rb in rig.bodies) if (rb != null) totalMass += rb.mass;
        float comH = bal.com.y - bal.supportCenter.y;
        Line($"  масса={totalMass:F1} кг, высота ЦМ над опорой={comH:F3} м");
        Line($"  момент гравитации на 1° наклона = {totalMass * 9.81f * comH * Mathf.Deg2Rad:F1} Н·м");
        Line($"  максимум привода стопы = {d.maximumForce:F0} Н·м");
        Line($"  => предельный угол стойки ≈ {d.maximumForce / (totalMass * 9.81f * comH * Mathf.Deg2Rad):F1}°");

        Physics.simulationMode = SimulationMode.FixedUpdate;

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}