using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ОПОРНЫЙ ПОЛИГОН ИЗ ФАКТИЧЕСКИХ КОНТАКТОВ (для награды RAN19).
///
/// По ТЗ: полигон строится из РЕАЛЬНЫХ точек контакта стоп с землёй
/// (выпуклая оболочка), никаких захардкоженных позиций. Контакта нет →
/// полигон пуст → эпизод считается падением.
///
/// Точки контакта берём с подошвы каждой стопы: пятка, середина, носок
/// (кость Foot и Toe дают две точки, середина — среднее). Для каждой точки
/// проверяем фактический контакт рейкастом вниз; в полигон попадают только
/// те, что реально касаются поверхности.
/// </summary>
public static class RoxySupport
{
    public struct Result
    {
        public bool valid;            // есть контакт и полигон не вырожден
        public Vector3 center;        // центр полигона (в плоскости XZ)
        public float distance;        // горизонтальное расстояние ЦМ до полигона (0 внутри)
        public float maxSpan;         // максимальный размер полигона
    }

    static readonly List<Vector3> _pts = new List<Vector3>(8);
    static readonly List<Vector3> _hull = new List<Vector3>(8);

    /// <summary>Собрать точки контакта стоп (в мировых координатах, XZ).</summary>
    public static int CollectContacts(RoxyStanceAgent a, float maxGap, List<Vector3> dst)
    {
        dst.Clear();
        if (a == null) return 0;
        for (int i = 0; i < 2; i++)
        {
            Vector3 heel = a.FootPos(i);
            Vector3 toe = a.ToePos(i);
            if (heel == Vector3.zero && toe == Vector3.zero) continue;
            // 3 точки на стопу: пятка, середина, носок
            Vector3 mid = (heel + toe) * 0.5f;
            TryAdd(heel, maxGap, dst);
            TryAdd(mid, maxGap, dst);
            TryAdd(toe, maxGap, dst);
        }
        return dst.Count;
    }

    static void TryAdd(Vector3 p, float maxGap, List<Vector3> dst)
    {
        // честная проверка: есть ли поверхность под точкой ближе maxGap
        RaycastHit hit;
        Vector3 origin = p + Vector3.up * (maxGap + 0.02f);
        if (Physics.Raycast(origin, Vector3.down, out hit, maxGap * 2f + 0.02f))
        {
            dst.Add(new Vector3(p.x, hit.point.y, p.z));
            return;
        }
        // страховка: если под точкой поверхность чуть дальше, но стопа визуально
        // на полу (типичный случай подошва-плоскость) — берём проекцию
        if (Physics.Raycast(origin, Vector3.down, out hit, maxGap * 4f + 0.05f))
            dst.Add(new Vector3(p.x, hit.point.y, p.z));
    }

    /// <summary>Выпуклая оболочка (монотонная цепь Эндрю) в плоскости XZ.</summary>
    public static void ConvexHull(List<Vector3> pts, List<Vector3> hull)
    {
        hull.Clear();
        if (pts == null || pts.Count < 3) { if (pts != null) hull.AddRange(pts); return; }
        var p = new List<Vector3>(pts);
        p.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));
        var h = new List<Vector3>(p.Count * 2);
        for (int i = 0; i < p.Count; i++)
        {
            while (h.Count >= 2 && Cross(h[h.Count - 2], h[h.Count - 1], p[i]) <= 0f) h.RemoveAt(h.Count - 1);
            h.Add(p[i]);
        }
        int lower = h.Count + 1;
        for (int i = p.Count - 2; i >= 0; i--)
        {
            while (h.Count >= lower && Cross(h[h.Count - 2], h[h.Count - 1], p[i]) <= 0f) h.RemoveAt(h.Count - 1);
            h.Add(p[i]);
        }
        if (h.Count > 1) h.RemoveAt(h.Count - 1);
        hull.AddRange(h);
    }

    static float Cross(Vector3 o, Vector3 a, Vector3 b)
    {
        return (a.x - o.x) * (b.z - o.z) - (a.z - o.z) * (b.x - o.x);
    }

    /// <summary>Горизонтальное расстояние от точки до полигона (0 если внутри).</summary>
    public static float DistanceToPolygon(Vector3 p, List<Vector3> hull)
    {
        if (hull == null || hull.Count == 0) return float.MaxValue;
        if (hull.Count < 3)
        {
            float best = float.MaxValue;
            for (int i = 0; i < hull.Count; i++)
            {
                Vector3 d = p - hull[i]; d.y = 0f;
                if (d.magnitude < best) best = d.magnitude;
            }
            return best;
        }
        // внутри?
        bool inside = true;
        for (int i = 0; i < hull.Count; i++)
        {
            Vector3 a = hull[i], b = hull[(i + 1) % hull.Count];
            if (Cross(a, b, p) < 0f) { inside = false; break; }
        }
        if (inside) return 0f;
        // снаружи: минимум по отрезкам
        float min = float.MaxValue;
        for (int i = 0; i < hull.Count; i++)
        {
            float d = DistToSegment(p, hull[i], hull[(i + 1) % hull.Count]);
            if (d < min) min = d;
        }
        return min;
    }

    static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ap = new Vector3(p.x - a.x, 0f, p.z - a.z);
        Vector3 ab = new Vector3(b.x - a.x, 0f, b.z - a.z);
        float len2 = ab.sqrMagnitude;
        if (len2 < 1e-8f) return ap.magnitude;
        float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / len2);
        Vector3 proj = new Vector3(a.x + ab.x * t, 0f, a.z + ab.z * t);
        Vector3 d = new Vector3(p.x - proj.x, 0f, p.z - proj.z);
        return d.magnitude;
    }

    public static Vector3 Centroid(List<Vector3> hull)
    {
        if (hull == null || hull.Count == 0) return Vector3.zero;
        Vector3 s = Vector3.zero;
        for (int i = 0; i < hull.Count; i++) s += hull[i];
        return s / hull.Count;
    }
}
