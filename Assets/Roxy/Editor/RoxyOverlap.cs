// RoxyOverlap.cs (Editor) — какие коллайдеры пересекаются.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;

public class RoxyOverlap
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");

        var cols = new List<Collider>(root.GetComponentsInChildren<Collider>());
        Debug.Log($"Overlap: всего коллайдеров={cols.Count}");

        int pairs = 0;
        var shown = 0;
        for (int i = 0; i < cols.Count; i++)
        {
            for (int j = i + 1; j < cols.Count; j++)
            {
                var a = cols[i]; var b = cols[j];
                if (a == null || b == null) continue;
                if (!a.bounds.Intersects(b.bounds)) continue;
                // родитель-потомок — нормально (кость внутри кости)
                if (a.transform.IsChildOf(b.transform) || b.transform.IsChildOf(a.transform)) continue;
                pairs++;
                if (shown < 15)
                {
                    float inter = 0f;
                    Vector3 d = a.bounds.size;
                    inter = Mathf.Min(d.x, Mathf.Min(d.y, d.z));
                    Debug.Log($"Overlap: {a.name} <-> {b.name}  (перекрытие ~{inter:F3} м)");
                    shown++;
                }
            }
        }
        Debug.Log($"Overlap: всего пересекающихся пар (не родитель-потомок): {pairs}");
        EditorApplication.Exit(0);
    }
}