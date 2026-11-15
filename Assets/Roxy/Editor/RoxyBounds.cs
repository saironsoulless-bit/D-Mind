// RoxyBounds.cs (Editor) — проверка: тело собрано вертикально и в правильных местах.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyBounds
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");

        // границы всего тела по МИРОВЫМ вершинам мешей
        Bounds b = new Bounds();
        bool first = true;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var verts = mf.sharedMesh.vertices;
            var m = mf.transform.localToWorldMatrix;
            for (int i = 0; i < verts.Length; i += 7)
            {
                Vector3 w = m.MultiplyPoint3x4(verts[i]);
                if (first) { b = new Bounds(w, Vector3.zero); first = false; }
                else b.Encapsulate(w);
            }
        }
        Debug.Log($"Bounds: центр={b.center} размер=({b.size.x:F2}, {b.size.y:F2}, {b.size.z:F2})");
        Debug.Log($"Bounds: высота тела={b.size.y:F2} м, ширина={b.size.x:F2}, глубина={b.size.z:F2}");

        // мировые позиции ключевых точек
        foreach (var nm in new[] { "Head_jnt_06", "Root_jnt_02", "L_Toe_jnt_057", "R_Toe_jnt_061", "L_Shoulder_jnt_028" })
        {
            var t = GameObject.Find(nm);
            if (t != null) Debug.Log($"Bounds: {nm} world={t.transform.position}");
        }
        EditorApplication.Exit(0);
    }
}