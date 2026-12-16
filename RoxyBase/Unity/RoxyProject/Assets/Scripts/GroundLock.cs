using UnityEngine;

/// <summary>
/// Держит ступни модели на полу, не трогая поворот модели.
///
/// Часть игровых клипов Roxy содержит смещение и вращение корня
/// (прыжки, приседы, кувырки). Если корень смещён вниз, модель
/// проваливается сквозь пол. Здесь корректируется ТОЛЬКО высота:
/// минимальная точка меша удерживается на уровне y = verticalOffset.
///
/// Вложенный объект-камера/свет не затрагивается — правится родитель.
/// </summary>
public class GroundLock : MonoBehaviour
{
    [Tooltip("Объект модели. Корректируется его высота (y).")]
    public Transform modelRoot;

    [Tooltip("Высота, на которой должен оказаться минимум меша")]
    public float floorY = 0f;

    [Tooltip("Скорость подтягивания к полу (1 = мгновенно)")]
    [Range(0.02f, 1f)] public float responsiveness = 0.5f;

    [Tooltip("Максимальное смещение за кадр, метры (защита от рывков)")]
    public float maxDeltaPerFrame = 0.25f;

    [Tooltip("Учитывать только реально видимые меши")]
    public bool visibleOnly = true;

    private float offset;

    void LateUpdate()
    {
        if (modelRoot == null) return;

        float minY = LowestPoint();
        if (float.IsNaN(minY)) return;

        // где должна быть модель, чтобы минимум оказался на floorY
        float wanted = floorY - minY;

        float diff = Mathf.Clamp(wanted - offset, -maxDeltaPerFrame, maxDeltaPerFrame);
        offset += diff * responsiveness;

        var p = modelRoot.position;
        modelRoot.position = new Vector3(p.x, p.y + (offset - _applied), p.z);
        _applied = offset;
    }

    private float _applied;

    float LowestPoint()
    {
        var renderers = modelRoot.GetComponentsInChildren<Renderer>();
        float minY = float.MaxValue;
        bool any = false;

        foreach (var r in renderers)
        {
            if (r == null) continue;
            if (visibleOnly && !r.enabled) continue;
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;

            float y = r.bounds.min.y;
            if (y < minY) { minY = y; any = true; }
        }
        return any ? minY : float.NaN;
    }

    /// <summary>Мгновенный сброс коррекции (при смене клипа).</summary>
    public void ResetLock()
    {
        offset = 0f;
        _applied = 0f;
    }
}
