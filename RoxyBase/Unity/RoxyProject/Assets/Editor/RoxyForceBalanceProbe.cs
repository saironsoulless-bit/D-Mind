using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// БАЛАНС СИЛ: МОМЕНТ МЫШЦЫ ПРОТИВ МОМЕНТА ВЕСА.
///
/// Замер slide: стопа 1.12 кг поднимается на 2.5 см от пола за 0.3 с.
/// Мышца голеностопа имеет maxForce=1500 Н·м. При плече рычага стопы
/// ~10 см это сила 15000 Н на теле массой 1.12 кг → ускорение 13400 м/с².
/// Стопа просто выстреливает вверх.
///
/// У человека мышца голеностопа даёт максимум ~200 Н·м, и это на всю ногу,
/// а не на стопу. Значит 1500 Н·м — завышено в 7+ раз.
///
/// Проверяем: перебираем силу голеностопа и смотрим, держится ли стопа на полу.
/// </summary>
public static class RoxyForceBalanceProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/force_balance.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Баланс сил")]
    public static void Run()
    {
        R.Clear();
        Line($"# БАЛАНС СИЛ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("множитель | сила гленостопа | высота | стопа над полом | вердикт");
        Line("----------|-----------------|--------|-----------------|--------");

        // ПОВТОРЯЕМОСТЬ: 5 прогонов при силе 1.0
        Line("");
        Line("=== ПОВТОРЯЕМОСТЬ (сила 1.0, 5 прогонов) ===");
        var res = new float[5];
        for (int k = 0; k < 5; k++) res[k] = RunOne(1.0f).height;
        float sp = 0f;
        foreach (var v in res) sp = Mathf.Max(sp, Mathf.Abs(v - res[0]));
        foreach (var v in res) Line($"  {v:F0}%");
        Line($"  разброс: {sp:F1}%");
        Line($"  {(sp < 5f ? "ДЕТЕРМИНИРОВАНО — можно учить" : "ШУМ — надо лечить")}");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static (float height, float footGap) RunOne(float forceScale)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var floor = GameObject.Find("Floor");
        var fc = floor != null ? floor.GetComponent<Collider>() : null;
        float floorY = fc != null ? fc.bounds.max.y : 0f;

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        float minH = h0;
        float maxGap = 0f;

        var lf = Find(root, "Left Foot");
        var lfc = lf != null ? lf.GetComponent<Collider>() : null;

        for (int i = 0; i < 600; i++)
        {
            foreach (var m in mus.All)
            {
                var j = m.joint;
                if (j == null) continue;
                j.rotationDriveMode = RotationDriveMode.Slerp;
                var d = j.slerpDrive;
                d.positionSpring = RoxyMuscles.SpringFor(m.group) * forceScale;
                d.positionDamper = RoxyMuscles.DamperFor(m.group) * forceScale;
                d.maximumForce = RoxyMuscles.ForceFor(m.group) * forceScale;
                j.slerpDrive = d;
                j.targetRotation = Quaternion.identity;
            }
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            minH = Mathf.Min(minH, hips.position.y);
            if (lfc != null)
                maxGap = Mathf.Max(maxGap, lfc.bounds.min.y - floorY);
        }

        return (100f * minH / h0, maxGap);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}