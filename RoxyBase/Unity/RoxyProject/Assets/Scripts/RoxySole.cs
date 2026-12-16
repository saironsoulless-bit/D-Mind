using UnityEngine;

/// <summary>
/// ПЛИТА ПОДОШВЫ — горизонтальная опора под частью лапы.
///
/// Зачем отдельный объект верхнего уровня: кость стопы повёрнута на 122°
/// к вертикали (локальная Y смотрит вниз-вперёд к носку). Любой коллайдер
/// на самой кости наследует этот поворот, встаёт «на ребро» и раздувается
/// до 6×12×8 метров — отсюда провалы лапы под пол.
///
/// Здесь плита живёт на отдельном объекте, который каждый кадр копирует
/// позицию кости и её yaw, но НЕ наклон. Плита всегда горизонтальна.
/// </summary>
[DisallowMultipleComponent]
public class RoxySole : MonoBehaviour
{
    public Transform bone;        // кость, за которой следует плита
    public float offsetY;         // высота плиты в мире (уровень подошвы)
    public Vector3 localOffset;   // смещение относительно кости по XZ

    void LateUpdate() { Sync(); }

    public void Sync()
    {
        if (bone == null) return;

        Vector3 fwd = bone.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
        fwd.Normalize();

        Vector3 pos = bone.position + localOffset;
        pos.y = offsetY;

        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, Vector3.up));
    }
}