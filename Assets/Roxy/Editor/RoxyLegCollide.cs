// RoxyLegCollide.cs (Editor) — почему ноги проходят сквозь друг друга.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyLegCollide
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", OpenSceneMode.Single);

        // слои
        Debug.Log($"LC: IgnoreLayer 8-8 = {Physics.GetIgnoreLayerCollision(8, 8)}");

        var ln = new[] { "L_UpperLeg_jnt_054", "L_Knee_jnt_055", "L_Ankle_jnt_056",
                         "R_UpperLeg_jnt_058", "R_Knee_jnt_059", "R_Ankle_jnt_060" };
        var L = new System.Collections.Generic.List<Collider>();
        var R = new System.Collections.Generic.List<Collider>();

        foreach (var n in ln)
        {
            var go = GameObject.Find(n);
            if (go == null) { Debug.Log($"LC: {n} НЕТ"); continue; }
            var c = go.GetComponent<Collider>();
            if (c == null) { Debug.Log($"LC: {n} — БЕЗ КОЛЛАЙДЕРА"); continue; }
            Debug.Log($"LC: {n} layer={go.layer} коллайдер={c.GetType().Name} " +
                      $"bounds центр={c.bounds.center} размер={c.bounds.size}");
            if (n.StartsWith("L_")) L.Add(c); else R.Add(c);
        }

        // критично: игнорируется ли столкновение левая-нога ↔ правая-нога?
        Debug.Log("LC: === проверка пар L↔R ===");
        int bad = 0;
        foreach (var a in L)
            foreach (var b in R)
            {
                bool ign = Physics.GetIgnoreCollision(a, b);
                bool overlap = a.bounds.Intersects(b.bounds);
                if (ign) bad++;
                Debug.Log($"LC: {a.name}↔{b.name} игнор={ign} пересекаются={overlap} " +
                          $"{(ign ? "← ПРОХОДЯТ СКВОЗЬ!" : "")}");
            }
        Debug.Log($"LC: ИТОГ игнорируемых пар L↔R: {bad}");

        // не игнорируются ли они случайно как «родитель-потомок»?
        var root = GameObject.Find("Root_jnt_02");
        Debug.Log($"LC: L_Knee IsChildOf R_Knee = " +
                  $"{GameObject.Find("L_Knee_jnt_055").transform.IsChildOf(GameObject.Find("R_Knee_jnt_059").transform)}");
        Debug.Log($"LC: L_UpperLeg IsChildOf R_UpperLeg = " +
                  $"{GameObject.Find("L_UpperLeg_jnt_054").transform.IsChildOf(GameObject.Find("R_UpperLeg_jnt_058").transform)}");

        EditorApplication.Exit(0);
    }
}