using UnityEngine;

/// <summary>
/// КАМЕРА ПРОСМОТРА: следит за идущей Roxy и вращается вокруг неё.
///
/// Заказчик: «в плеере вижу только клона сверху» и «дай вращение камеры».
/// Поэтому камера:
///   • СЛЕДИТ за целью — иначе идущая фигура уходит из кадра за 2 секунды
///     (первая версия стояла на месте, и было видно только начало);
///   • вращается ЛКМ, зум колесом;
///   • клавиши 1..4 — ракурсы: спереди, сбоку, сзади, сверху;
///   • держит сглаженное слежение, чтобы не трясло на каждом шаге.
/// </summary>
public class RoxyViewCamera : MonoBehaviour
{
    public Transform target;

    [Header("Орбита")]
    public float distance = 4.0f;
    public float minDistance = 1.4f;
    public float maxDistance = 12f;
    public float yaw = 28f;
    public float pitch = 12f;
    public float lookHeight = 0.95f;

    [Header("Слежение")]
    [Tooltip("Насколько быстро камера догоняет цель. 0 = стоит на месте")]
    public float followSpeed = 4.0f;
    [Tooltip("Смещение взгляда вперёд, чтобы видеть, КУДА она идёт")]
    public float lookAhead = 0.8f;

    [Header("Управление")]
    public float sensitivity = 3.5f;
    public bool autoOrbit = false;
    public float autoSpeed = 6f;

    Vector3 _pivot;
    Vector3 _lastMouse;
    bool _dragging;
    bool _init;

    void Start()
    {
        if (target != null) _pivot = target.position + Vector3.up * lookHeight;
        _init = true;
    }

    void LateUpdate()
    {
        if (!_init || target == null) return;

        // --- вращение ---
        if (Input.GetMouseButtonDown(0)) { _dragging = true; _lastMouse = Input.mousePosition; }
        if (Input.GetMouseButtonUp(0)) _dragging = false;

        if (_dragging)
        {
            var d = Input.mousePosition - _lastMouse;
            yaw += d.x * sensitivity * 0.25f;
            pitch -= d.y * sensitivity * 0.25f;
            pitch = Mathf.Clamp(pitch, -30f, 80f);
            _lastMouse = Input.mousePosition;
        }

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.01f)
            distance = Mathf.Clamp(distance - scroll * 0.35f, minDistance, maxDistance);

        if (Input.GetKeyDown(KeyCode.Alpha1)) { yaw = 0f; pitch = 10f; }
        if (Input.GetKeyDown(KeyCode.Alpha2)) { yaw = 90f; pitch = 10f; }
        if (Input.GetKeyDown(KeyCode.Alpha3)) { yaw = 180f; pitch = 10f; }
        if (Input.GetKeyDown(KeyCode.Alpha4)) { yaw = 35f; pitch = 62f; }

        if (autoOrbit && !_dragging) yaw += autoSpeed * Time.deltaTime;

        // --- слежение ---
        Vector3 want = target.position + Vector3.up * lookHeight;
        if (followSpeed > 0.01f)
            _pivot = Vector3.Lerp(_pivot, want, Mathf.Clamp01(followSpeed * Time.deltaTime));
        else
            _pivot = want;

        var rot = Quaternion.Euler(pitch, yaw, 0f);
        transform.position = _pivot + rot * new Vector3(0f, 0f, -distance);
        transform.LookAt(_pivot + target.forward * lookAhead);
    }
}
