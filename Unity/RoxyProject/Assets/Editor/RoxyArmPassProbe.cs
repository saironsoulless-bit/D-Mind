using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ РУКА ПРОХОДИТ СКВОЗЬ ТЕЛО.
///
/// IgnoreCollision для руки-бедра НЕ применён (проверено). Значит причина
/// в другом:
///   • коллайдер руки мал и проскакивает между коллайдерами тела
///   • тела имеют ContinuousSpeculative и проскакивают
///   • у пола нет достаточной толщины/слоя
///
/// Проверяем размеры коллайдеров и настройки тел.
/// </summary>
public static class RoxyArmPassProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/arm_pass.log";

    [MenuItem("Roxy/Почему рука проходит")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        Line($"# ПОЧЕМУ РУКА ПРОХОДИТ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        Line("");
        Line("=== КОЛЛАЙДЕРЫ РУКИ ===");
        Line($"{"кость",-14} | {"масса",7} | {"тип",-16} | {"размер",22} | слой");

        foreach (var nm in new[] { "Left Arm", "Left Elbow", "Left Hand",
                                    "Left Index 1", "Left Middle 1" })
        {
            var t = Find(root, nm);
            if (t == null) continue;
            var rb = t.GetComponent<Rigidbody>();
            var cols = t.GetComponents<Collider>();
            if (cols.Length == 0) { Line($"  {nm,-12} | КОЛЛАЙДЕРОВ НЕТ"); continue; }
            foreach (var c in cols)
            {
                var b = c.bounds;
                Line($"  {nm,-12} | {rb.mass,7:F3} | {c.GetType().Name,-16} | " +
                     $"({b.size.x:F3},{b.size.y:F3},{b.size.z:F3})".PadRight(22) + " | {t.gameObject.layer}");
            }
        }

        Line("");
        Line("=== КОЛЛАЙДЕРЫ ТЕЛА ===");
        foreach (var nm in new[] { "Hips", "Spine", "Chest" })
        {
            var t = Find(root, nm);
            if (t == null) continue;
            var rb = t.GetComponent<Rigidbody>();
            var cols = t.GetComponents<Collider>();
            foreach (var c in cols)
            {
                var b = c.bounds;
                Line($"  {nm,-12} | {rb.mass,7:F3} | {c.GetType().Name,-16} | " +
                     $"({b.size.x:F3},{b.size.y:F3},{b.size.z:F3})".PadRight(22) + " | {t.gameObject.layer}");
            }
        }

        Line("");
        Line("=== НАСТРОЙКИ ТЕЛ ===");
        foreach (var nm in new[] { "Left Arm", "Left Hand", "Hips" })
        {
            var t = Find(root, nm);
            if (t == null) continue;
            var rb = t.GetComponent<Rigidbody>();
            Line($"  {nm,-12}: collisionDetection={rb.collisionDetectionMode} " +
                 $"interpolation={rb.interpolation} kinematic={rb.isKinematic}");
        }

        Line("");
        Line("=== ФИЗИКА ===");
        Line($"  simulationMode = {Physics.simulationMode}");
        Line($"  gravity = {Physics.gravity}");
        Line($"  defaultContactOffset = {Physics.defaultContactOffset}");
        Line($"  defaultSolverIterations = {Physics.defaultSolverIterations}");
        Line($"  defaultMaxDepenetrationVelocity = {Physics.defaultMaxDepenetrationVelocity}");

        // проверить: может ли рука физически войти в торс
        Line("");
        Line("=== ТЕСТ: можно ли руке войти в торс ===");
        var hand = Find(root, "Left Hand");
        var chest = Find(root, "Chest");
        var hc = hand.GetComponent<Collider>();
        var cc = chest.GetComponent<Collider>();

        // поставить кисть в центр груди
        Vector3 chestCenter = cc.bounds.center;
        hand.position = chestCenter;
        Physics.SyncTransforms();

        bool pen = Physics.ComputePenetration(hc, hand.position, hand.rotation,
                                              cc, chest.position, chest.rotation,
                                              out Vector3 dir, out float dist);
        Line($"  кисть в центре груди: проникновение={pen} {dist * 100:F1} см");
        Line($"  IgnoreCollision = {rig.IsPairIgnored(hc, cc)}");
        Line($"  {(pen ? "Столкновение РАБОТАЕТ" : "Столкновение НЕ работает — рука пройдёт сквозь")}");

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