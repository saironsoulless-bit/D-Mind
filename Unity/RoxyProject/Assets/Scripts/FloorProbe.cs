using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// РАНТАЙМ-ЗАМЕР ПРОНИКНОВЕНИЯ ПОД ПОЛ — прямо в собранном плеере.
///
/// Пишет в лог минимальную Y каждой стопы и всего тела каждые 0.5 с,
/// чтобы увидеть, насколько глубоко уходит подошва.
/// </summary>
public class FloorProbe : MonoBehaviour
{
    public float interval = 0.5f;
    public int maxLines = 40;

    Rigidbody[] _bodies;
    Transform _lf, _rf;
    float _t;
    int _lines;
    float _worst = 0f;
    string _worstName = "-";

    void Start()
    {
        var rig = GetComponent<RagdollRig>();
        if (rig == null) rig = FindFirstObjectByType<RagdollRig>();
        if (rig == null) return;
        rig.EnsureInit();
        _bodies = rig.bodies;
        foreach (var b in _bodies)
        {
            if (b == null) continue;
            if (b.name == "Left Foot") _lf = b.transform;
            if (b.name == "Right Foot") _rf = b.transform;
        }
        Debug.Log("[FLOOR] probe started");
    }

    void Update()
    {
        if (_bodies == null) return;
        _t += Time.deltaTime;

        // отслеживаем худшее погружение непрерывно
        foreach (var rb in _bodies)
        {
            if (rb == null) continue;
            var c = rb.GetComponent<Collider>();
            if (c == null || !c.enabled) continue;
            float below = -c.bounds.min.y;
            if (below > _worst) { _worst = below; _worstName = rb.name; }
        }

        if (_t < interval || _lines >= maxLines) return;
        _t = 0f; _lines++;

        string lf = "-", rf = "-";
        if (_lf != null) { var c = _lf.GetComponent<Collider>(); lf = c != null ? $"{c.bounds.min.y:F4}" : "?"; }
        if (_rf != null) { var c = _rf.GetComponent<Collider>(); rf = c != null ? $"{c.bounds.min.y:F4}" : "?"; }

        int belowCount = 0;
        foreach (var rb in _bodies)
        {
            if (rb == null) continue;
            var c = rb.GetComponent<Collider>();
            if (c == null || !c.enabled) continue;
            if (c.bounds.min.y < -0.005f) belowCount++;
        }

        Debug.Log($"[FLOOR] t={Time.time:F1} footL.minY={lf} footR.minY={rf} " +
                  $"bodiesBelow={belowCount} worst={_worst:F4} ({_worstName})");

        // список костей под полом — чтобы видеть, ЧТО именно проваливается
        var belowList = new System.Collections.Generic.List<string>();
        foreach (var rb in _bodies)
        {
            if (rb == null) continue;
            var c = rb.GetComponent<Collider>();
            if (c == null || !c.enabled) continue;
            if (c.bounds.min.y < -0.01f) belowList.Add($"{rb.name}:{c.bounds.min.y:F3}");
        }
        if (belowList.Count > 0)
            Debug.Log("[FLOOR]   под полом: " + string.Join(", ", belowList));
    }
}