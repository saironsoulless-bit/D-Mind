using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyHeadAudit
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\head_audit.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[HEAD] " + s); }

    [MenuItem("Roxy/Аудит головы и шеи")]
    public static void Run()
    {
        R.Clear();
        L("# АУДИТ ШЕИ И ГОЛОВЫ " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        float total = 0f;
        foreach (var rb in rig.bodies) if (rb != null) total += rb.mass;
        L("масса всего тела: " + total.ToString("F2") + " кг");

        foreach (var name in new[] { "Hips", "Spine", "Chest", "Neck", "Head" })
        {
            var tr = Find(root, name);
            if (tr == null) { L(name + ": не найдена"); continue; }
            var rb = tr.GetComponent<Rigidbody>();
            var cj = tr.GetComponent<ConfigurableJoint>();
            float m = rb != null ? rb.mass : 0f;
            L($"{name}: масса {m:F2} кг ({100f * m / Mathf.Max(1e-3f, total):F1}% тела)" +
              (cj != null ? $", drive s={cj.slerpDrive.positionSpring:F0} d={cj.slerpDrive.positionDamper:F0} f={cj.slerpDrive.maximumForce:F0}" : ", привода нет") +
              (rb != null ? $", inertia=({rb.inertiaTensor.x:F3},{rb.inertiaTensor.y:F3},{rb.inertiaTensor.z:F3})" : ""));

            if (cj != null && rb != null)
            {
                float s = cj.slerpDrive.positionSpring, d = cj.slerpDrive.positionDamper;
                float I = Mathf.Max(rb.inertiaTensor.x, Mathf.Max(rb.inertiaTensor.y, rb.inertiaTensor.z));
                float wn = Mathf.Sqrt(s / Mathf.Max(1e-4f, I));
                float zeta = d / (2f * Mathf.Sqrt(Mathf.Max(1e-4f, s * I)));
                L($"   -> wn={wn:F2} рад/с, zeta={zeta:F3} {(zeta < 0.2f ? "СИЛЬНО НЕДОДЕМПФИРОВАН (резонанс!)" : "")}");
                string lim = "free";
                if (cj.angularXMotion != ConfigurableJointMotion.Free) lim = $"X({cj.lowAngularXLimit.limit:F0}..{cj.highAngularXLimit.limit:F0})";
                if (cj.angularYMotion != ConfigurableJointMotion.Free) lim += $" Y({cj.angularYLimit.limit:F0})";
                if (cj.angularZMotion != ConfigurableJointMotion.Free) lim += $" Z({cj.angularZLimit.limit:F0})";
                L("   -> лимиты: " + lim);
            }
        }
        L("");
        L("=== Участие шеи/головы в наблюдениях и штрафах ===");
        L("наблюдения: углы 10 суставов (вкл. Neck, Head) x3 = 30; проприоцепция 10 суставов x2 (ось+модуль w) = 20;");
        L("  omega таза 3; скорость стоп 2; tilt = угол (Chest - Hips) -> вертикальность считается по КОРПУСУ, не по голове.");
        L("штрафы: actionErg (сеть: sum a^2, все 20 каналов, вкл. Neck/Head), actionRate (|a_t - a_{t-1}|, все 20);");
        L("  отдельного штрафа ЗА УГЛОВЫЕ СКОРОСТИ СУСТАВОВ (в т.ч. шеи/головы) В НАГРАДЕ НЕТ.");
        Finish();
    }
    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
