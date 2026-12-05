using UnityEngine;

/// <summary>
/// ПОДОШВА СТОПЫ — горизонтальная плита, которая следует за костью стопы.
///
/// Зачем отдельный объект: кость стопы повёрнута на 122° к вертикали
/// (локальная Y смотрит вниз-вперёд к носку). Любой коллайдер на самой кости
/// наследует этот поворот и встаёт «на ребро» — плита раздувалась до
/// 6×12×8 метров и стопа проваливалась.
///
/// Здесь коллайдер живёт на отдельном объекте с ГОРИЗОНТАЛЬНОЙ ориентацией
/// (только yaw от стопы) и позицией на уровне подошвы. Каждый кадр он
/// копирует позицию и yaw кости, но не наклон.
/// </summary>
[DisallowMultipleComponent]
public class RoxySole : MonoBehaviour
{
    public Transform foot;          // кость стопы
    public float soleOffsetY;       // высота подошвы относительно кости
    public float lengthBack;        // насколько плита выступает назад под пятку

    void LateUpdate() { Sync(); }

    public void Sync()
    {
        if (foot == null) return;

        // yaw от стопы, но без наклона
        Vector3 fwd = foot.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
        fwd.Normalize();

        Vector3 pos = foot.position;
        pos.y = soleOffsetY;

        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, Vector3.up));
    }
}