using UnityEngine;

/// <summary>Общие измерения для сборки и проверки рэгдолла.</summary>
public static class RagdollUtil
{
    /// <summary>
    /// Точный низ геометрии в мире. renderer.bounds в batchmode бывает устаревшим,
    /// поэтому скиннинг запекается в Mesh и берутся его вершины.
    /// </summary>
    public static float MeshMinY(GameObject root)
    {
        float min = float.MaxValue;
        foreach (var sm in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (sm == null || !sm.enabled) continue;
            // BakeMesh может отдать устаревшие матрицы костей (особенно в batchmode),
            // поэтому просим пересчитать их перед запеканием
            sm.forceMatrixRecalculationPerRender = true;
            var baked = new Mesh();
            sm.BakeMesh(baked, true);
            var verts = baked.vertices;
            var m = sm.transform.localToWorldMatrix;
            for (int i = 0; i < verts.Length; i++)
            {
                float y = m.MultiplyPoint3x4(verts[i]).y;
                if (y < min) min = y;
            }
            Object.DestroyImmediate(baked);
        }
        if (min == float.MaxValue)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r != null && r.enabled) min = Mathf.Min(min, r.bounds.min.y);
        }
        return min;
    }

    public static float ColliderMinY(GameObject root)
    {
        float min = float.MaxValue;
        foreach (var c in root.GetComponentsInChildren<Collider>(true))
            if (c != null && c.enabled) min = Mathf.Min(min, c.bounds.min.y);
        return min;
    }
}
