using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТОЛКНОВЕНИЯ СЛОЯ С САМИМ СОБОЙ.
///
/// Кисть в центре груди даёт проникновение = False. Все тела на слое 8
/// (Ragdoll). Если слой 8 не сталкивается сам с собой — всё проходит
/// сквозь всё, и никакие настройки коллайдеров не помогут.
/// </summary>
public static class RoxyLayerProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/layers.log";

    [MenuItem("Roxy/Слои и столкновения")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        Line($"# СЛОИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        int ragdoll = LayerMask.NameToLayer("Ragdoll");
        Line($"  слой 'Ragdoll' = {ragdoll}");
        if (ragdoll < 0) ragdoll = 8;

        Line("");
        Line("=== СТОЛКНОВЕНИЯ СЛОЯ 8 С САМИМ СОБОЙ ===");
        bool self = !Physics.GetIgnoreLayerCollision(ragdoll, ragdoll);
        Line($"  слой {ragdoll} <-> слой {ragdoll}: {(self ? "СТАЛКИВАЕТСЯ" : "ИГНОРИРУЕТСЯ ← ПРОБЛЕМА")}");

        Line("");
        Line("=== ВСЕ СЛОИ, С КОТОРЫМИ СТАЛКИВАЕТСЯ 8 ===");
        for (int i = 0; i < 32; i++)
        {
            if (Physics.GetIgnoreLayerCollision(ragdoll, i)) continue;
            Line($"  слой {i} ({LayerMask.LayerToName(i)})");
        }

        Line("");
        Line("=== СЛОЙ 8 ПРОТИВ ПОЛА ===");
        int floorLayer = 0;
        var floor = GameObject.Find("Floor");
        if (floor != null) floorLayer = floor.layer;
        bool floorCol = !Physics.GetIgnoreLayerCollision(ragdoll, floorLayer);
        Line($"  пол на слое {floorLayer}, столкновение с 8: {(floorCol ? "есть" : "НЕТ ← ПРОБЛЕМА")}");

        // тест напрямую: два объекта на слое 8
        Line("");
        Line("=== ПРАКТИЧЕСКИЙ ТЕСТ ===");
        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        var hand = Find(root, "Left Hand");
        var chest = Find(root, "Chest");
        var hc = hand.GetComponent<Collider>();
        var cc = chest.GetComponent<Collider>();

        Line($"  Left Hand: слой {hand.gameObject.layer}, коллайдер {hc.GetType().Name}, " +
             $"enabled={hc.enabled}, isTrigger={hc.isTrigger}");
        Line($"  Chest:     слой {chest.gameObject.layer}, коллайдер {cc.GetType().Name}, " +
             $"enabled={cc.enabled}, isTrigger={cc.isTrigger}");
        Line($"  IgnoreCollision(hand,chest) = {rig.IsPairIgnored(hc, cc)}");

        // поставить кисть внутрь груди и проверить
        Vector3 saved = hand.position;
        hand.position = cc.bounds.center;
        Physics.SyncTransforms();

        bool pen = Physics.ComputePenetration(hc, hand.position, hand.rotation,
                                              cc, chest.position, chest.rotation,
                                              out Vector3 dir, out float dist);
        Line($"  кисть в центре груди: проникновение={pen}, глубина={dist * 100:F1} см");
        Line($"  кисть bounds: {hc.bounds.size}");
        Line($"  грудь bounds: {cc.bounds.size}");
        Line($"  центр кисти: {hand.position}, центр груди: {cc.bounds.center}");

        // проверить обычные объекты на слое 8
        Line("");
        Line("=== ТЕСТ НА НОВЫХ ОБЪЕКТАХ ===");
        var a = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        a.layer = ragdoll; b.layer = ragdoll;
        a.transform.position = new Vector3(5, 0, 0);
        b.transform.position = new Vector3(5.05f, 0, 0);
        a.transform.localScale = Vector3.one * 0.2f;
        b.transform.localScale = Vector3.one * 0.2f;
        Physics.SyncTransforms();

        var ac = a.GetComponent<Collider>();
        var bc = b.GetComponent<Collider>();
        bool pen2 = Physics.ComputePenetration(ac, a.transform.position, a.transform.rotation,
                                               bc, b.transform.position, b.transform.rotation,
                                               out _, out float d2);
        Line($"  два куба на слое {ragdoll} в 5 см: проникновение={pen2}, {d2 * 100:F1} см");
        Line($"  (если False — слой не сталкивается сам с собой)");

        UnityEngine.Object.DestroyImmediate(a);
        UnityEngine.Object.DestroyImmediate(b);
        hand.position = saved;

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