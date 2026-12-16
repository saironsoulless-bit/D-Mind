using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// КАМЕРА-СЛЕДОВАТЕЛЬ: держит фигуру в кадре, пока она уходит вперёд.
/// Без неё в плеере видно только первые два метра — а нам нужно видеть,
/// сколько она реально прошла.
/// </summary>
public class RoxyWalkerCamera : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(-3.4f, 1.9f, -2.6f);
    public float followZ = 1f;
    public float followX = 0f;

    void LateUpdate()
    {
        if (target == null) return;
        Vector3 p = target.position;
        Vector3 want = new Vector3(
            Mathf.Lerp(transform.position.x, p.x + offset.x, 0.1f * followX + (followX <= 0 ? 0f : 1f)),
            p.y + offset.y,
            Mathf.Lerp(transform.position.z, p.z + offset.z, 0.15f * followZ));
        // плавно по всем осям, но X/Z следуем, Y фиксирован
        transform.position = Vector3.Lerp(transform.position, want, 0.15f);
        transform.LookAt(new Vector3(p.x, p.y + 0.95f, p.z));
    }
}
