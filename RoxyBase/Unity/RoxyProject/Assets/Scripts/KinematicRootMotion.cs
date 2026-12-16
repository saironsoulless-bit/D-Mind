using UnityEngine;

/// <summary>
/// ДВИЖЕНИЕ КЛОНА ВПЕРЁД — «кинематический root motion».
///
/// Зачем: в клипе R_Walking НЕТ позиционных кривых (замер: m_PositionCurves
/// пустой, только вращения). Клип шагает на месте. Чтобы Клон ехал вперёд,
/// позицию корня надо двигать скриптом.
///
/// ПОЧЕМУ ИМЕННО ТАК, А НЕ ЧЕРЕЗ ROOT MOTION.
/// Взят подход из рабочего плеера Stage 12 (RoxyPlayerController):
///     model.transform.position += model.transform.forward * (speed * dt);
/// со скоростью walkSpeed = 1.15 м/с. Там это работает годами, поэтому
/// повторяем ту же схему, а не изобретаем root motion из клипа,
/// которого в клипе физически нет.
///
/// ВАЖНО: двигается только КОРЕНЬ модели. Кости внутри крутит Animator,
/// поэтому анимация шага не ломается. Физики у Клона нет вообще.
/// </summary>
public class KinematicRootMotion : MonoBehaviour
{
    [Tooltip("Скорость, м/с. В рабочем плеере walkSpeed = 1.15")]
    public float speed = 1.15f;

    [Tooltip("Направление в мировых осях. Z+ = вперёд")]
    public Vector3 direction = Vector3.forward;

    [Tooltip("Через сколько метров вернуть Клона в начало (0 = не возвращать)")]
    public float loopDistance = 6f;

    [Header("Состояние (только чтение)")]
    public float travelled;
    public bool moving = true;

    float _speedNow;
    Vector3 _start;

    public void Begin(Vector3 startPos)
    {
        _start = startPos;
        transform.position = startPos;
        travelled = 0f;
    }

    void Start()
    {
        if (_start == Vector3.zero) _start = transform.position;
    }

    void Update()
    {
        if (!moving) return;

        // Плавный разгон за blendTime Клона — чтобы не было рывка
        // в момент перехода стойка -> ходьба.
        _speedNow = Mathf.MoveTowards(_speedNow, speed, speed * 2f * Time.deltaTime);

        float step = _speedNow * Time.deltaTime;
        transform.position += direction.normalized * step;
        travelled += step;

        if (loopDistance > 0.01f && travelled >= loopDistance)
        {
            // вернуть в начало, сохранив высоту и поворот
            transform.position = _start + direction.normalized * (travelled - loopDistance);
            travelled = travelled - loopDistance;
        }
    }

    /// <summary>Сброс в исходную точку.</summary>
    public void ResetToStart()
    {
        transform.position = _start;
        travelled = 0f;
        _speedNow = 0f;
    }

    public float CurrentSpeed => _speedNow;
}
