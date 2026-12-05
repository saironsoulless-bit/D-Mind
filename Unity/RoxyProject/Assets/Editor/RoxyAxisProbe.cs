using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// КАЛИБРОВКА ОСЕЙ УПРАВЛЕНИЯ.
///
/// Гипотеза: SetTarget вращает вокруг j.axis (ось СКРУТКИ), а наклон тела
/// вперёд/назад ловится другой осью сустава. Проверяем все три локальные оси
/// для стопы и бедра: какая реально меняет наклон корпуса.
/// </summary>
public static class RoxyAxisProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/axis_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }
    static void Head(string s) { Line(""); Line("== " + s + " =="); }

    [MenuItem("Roxy/Калибровка осей")]
    public static void Run()
    {
        R.Clear();
        Line($"# КАЛИБРОВКА ОСЕЙ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        var hips = Find(root, "Hips");

        Head("ТЕКУЩИЕ ОСИ СУСТАВОВ");
        foreach (var n in new[] { "Left Foot", "Left Knee", "Left leg", "Spine", "Chest" })
        {
            var t = Find(root, n);
            var j = t != null ? t.GetComponent<ConfigurableJoint>() : null;
            if (j == null) continue;
            Line($"  {n,-12}: axis={j.axis}  secondary={j.secondaryAxis}");
            Line($"               X={j.angularXMotion} Y={j.angularYMotion} Z={j.angularZMotion}");
        }

        // ---------- отклик на каждую ось ----------
        Head("ОТКЛИК НА КАЖДУЮ ОСЬ (цель +10°, 0.4 с)");
        Line("  кость | ось | наклон вперёд Δ | наклон вбок Δ | ЦМ.z Δ | ЦМ.x Δ");

        foreach (var bone in new[] { "Left Foot", "Left leg", "Left Knee" })
        {
            foreach (var axisName in new[] { "X", "Y", "Z" })
            {
                Vector3 axis = axisName == "X" ? Vector3.right
                             : axisName == "Y" ? Vector3.up : Vector3.forward;

                rig.ResetPose();
                rig.SetFrozen(false);
                mus.RestoreAll();
                bal.enabledBalance = false;
                foreach (var m in mus.All) mus.SetTarget(m.bone, 0f);
                Physics.SyncTransforms();

                var t = Find(root, bone);
                var j = t.GetComponent<ConfigurableJoint>();

                // подождать стабилизации
                for (int i = 0; i < 12; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
                bal.Step(1f / 60f);
                float t0 = bal.tiltFwdDeg, s0 = bal.tiltSideDeg;
                Vector3 c0 = bal.com;

                // задать цель по конкретной оси
                j.targetRotation = Quaternion.AngleAxis(10f, axis);
                for (int i = 0; i < 24; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
                bal.Step(1f / 60f);

                Line($"  {bone,-11} | {axisName} | {bal.tiltFwdDeg - t0,14:F2}° | " +
                     $"{bal.tiltSideDeg - s0,13:F2}° | " +
                     $"{(bal.com.z - c0.z) * 100,6:F2} см | {(bal.com.x - c0.x) * 100,6:F2} см");

                j.targetRotation = Quaternion.identity;
            }
        }

        // ---------- какая ось даёт максимальный наклон вперёд ----------
        Head("ВЫВОД: ось для управления наклоном вперёд");
        Line("  нужна ось, дающая максимальное |Δ наклона вперёд|");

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