using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРОВЕРКА: ВКЛЮЧЕНА ЛИ КОЛЛИЗИЯ МЕЖДУ ЛЕВОЙ И ПРАВОЙ НОГОЙ.
///
/// ЗАКАЗЧИК: «включи коллизию у ног, у неё стопа в стопу входит — так она и
/// выучилась стоять». Здесь прямой замер, а не догадка: берём коллайдеры
/// Left Foot / Right Foot (и колено/бедро) и спрашиваем Unity, игнорируется
/// ли пара, а также в каких слоях эти тела и включены ли слои между собой.
/// </summary>
public static class RoxyLegCollisionProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\leg_collision.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[LEGCOL] " + s); }

    [MenuItem("Roxy/Проверка коллизии левая-правая нога")]
    public static void Run()
    {
        R.Clear();
        L($"# КОЛЛИЗИИ ЛЕВОЙ И ПРАВОЙ НОГИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        string[] parts = { "Foot", "Toe", "Knee", "leg" };
        foreach (var part in parts)
        {
            var a = Find(root, "Left " + part);
            var b = Find(root, "Right " + part);
            if (a == null || b == null) { L($"{part}: нет кости ({a != null} / {b != null})"); continue; }

            var ca = a.GetComponents<Collider>();
            var cb = b.GetComponents<Collider>();
            if (ca.Length == 0 || cb.Length == 0) { L($"{part}: коллайдеров нет"); continue; }

            int ignored = 0, checkedPairs = 0;
            foreach (var x in ca)
                foreach (var y in cb)
                {
                    checkedPairs++;
                    if (Physics.GetIgnoreCollision(x, y)) ignored++;
                }

            L($"{part,-5}: коллайдеров {ca.Length}/{cb.Length}, пар {checkedPairs}, " +
              $"ИГНОРИРУЕТСЯ {ignored} -> {(ignored == 0 ? "КОЛЛИЗИЯ ВКЛЮЧЕНА" : "КОЛЛИЗИЯ ОТКЛЮЧЕНА")}");

            // слои
            int la = a.gameObject.layer, lb = b.gameObject.layer;
            L($"       слои: {LayerMask.LayerToName(la)} ({la}) / {LayerMask.LayerToName(lb)} ({lb}), " +
              $"матрица: {(Physics.GetIgnoreLayerCollision(la, lb) ? "слои ИГНОРИРУЮТ друг друга" : "слои сталкиваются")}");
        }

        L("");
        L("ЕСЛИ ХОТЯ БЫ ОДНА ПАРА ИГНОРИРУЕТСЯ — стопа может проходить сквозь стопу,");
        L("и политика может «опираться» на несуществующую опору. Это и надо чинить.");

        Finish();
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
