using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЕСТЬ ЛИ БОКОВОЙ НАКЛОН НОГИ.
///
/// Кукла заваливается вбок при любой ширине стойки — значит нога не может
/// наклониться вбок, чтобы поймать падение. Проверяем подвижность
/// бедренного сустава по боковой оси.
///
/// Если hip.angularZMotion = Limited с малым углом — нога жёсткая вбок,
/// и боковое равновесие физически невозможно.
/// </summary>
public static class RoxyHipAxisProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hip_axis.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Оси бедра")]
    public static void Run()
    {
        R.Clear();
        Line($"# ОСИ БЕДРА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        Line("");
        Line("=== СУСТАВЫ НОГ ===");
        foreach (var nm in new[] { "Left leg", "Right leg", "Left Knee", "Right Knee",
                                    "Left Foot", "Right Foot", "Hips", "Spine" })
        {
            var t = Find(root, nm);
            if (t == null) { Line($"  {nm}: НЕ НАЙДЕН"); continue; }
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) { Line($"  {nm}: без шарнира"); continue; }

            Line($"  {nm}:");
            Line($"    ось axis = {j.axis}");
            Line($"    X: {j.angularXMotion} [{j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}]°");
            Line($"    Y: {j.angularYMotion} [±{j.angularYLimit.limit:F0}]°");
            Line($"    Z: {j.angularZMotion} [±{j.angularZLimit.limit:F0}]°");
            Line($"    drive mode = {j.rotationDriveMode}, spring={j.slerpDrive.positionSpring:F0}");
        }

        // проверить: наклоняется ли нога вбок при боковом моменте
        Line("");
        Line("=== ПРОВЕРКА: наклон ноги вбок ===");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        rig.SetFrozen(true);
        Physics.SyncTransforms();

        var legL = Find(root, "Left leg");
        var lrb = legL.GetComponent<Rigidbody>();
        var hips = Find(root, "Hips");

        Vector3 leg0 = legL.position;
        // момент вокруг Z — должен качнуть ногу вбок
        for (int i = 0; i < 60; i++)
        {
            lrb.WakeUp();
            lrb.AddTorque(Vector3.forward * 80f, ForceMode.Force);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }
        Vector3 leg1 = legL.position;
        float dx = (leg1.x - leg0.x) * 100f;
        Line($"  смещение колена по X при моменте 80 Н·м вокруг Z: {dx:F1} см");
        Line($"  угол ноги от вертикали: {Vector3.Angle(legL.up, Vector3.up):F1}°");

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