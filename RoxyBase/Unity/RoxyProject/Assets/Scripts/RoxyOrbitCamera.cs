using UnityEngine;

/// <summary>
/// КАМЕРА С ВРАЩЕНИЕМ вокруг цели.
///
/// Заказчик: «в плеере вижу только клона сверху — дай вращение камеры».
/// Поэтому:
///   • ЛКМ + движение мыши — вращение вокруг цели,
///   • колесо — зум,
///   • клавиши 1..4 — готовые ракурсы (спереди / сбоку / сзади / сверху),
///   • ортографический режим — удобно для сравнения двух кукол.
///
/// Если target не задан, камера статична и только вращается вокруг
/// собственной точки взгляда — так сделана статичная сцена с двумя Roxy.
/// </summary>
public class RoxyOrbitCamera : MonoBehaviour
{
    public Transform target;
    public float distance = 4.2f;
    public float minDistance = 1.5f;
    public float maxDistance = 12f;
    public float yaw = 20f;
    public float pitch = 12f;
    public float lookHeight = 0.95f;
    public float sensitivity = 3.5f;
    public bool autoOrbit = false;
    public float autoSpeed = 8f;

    [Header("Ортографический режим")]
    public bool ortho = false;
    public float orthographicSize = 1.05f;

    Vector3 _lastMouse;
    bool _dragging;
    Vector3 _pivot;

    void Start() { _pivot = target != null ? target.position + Vector3.up * lookHeight : Vector3.zero; }

    void LateUpdate()
    {
        if (Input.GetMouseButtonDown(0)) { _dragging = true; _lastMouse = Input.mousePosition; }
        if (Input.GetMouseButtonUp(0)) _dragging = false;

        if (_dragging)
        {
            var d = Input.mousePosition - _lastMouse;
            yaw += d.x * sensitivity * 0.25f;
            pitch -= d.y * sensitivity * 0.25f;
            pitch = Mathf.Clamp(pitch, -35f, 80f);
            _lastMouse = Input.mousePosition;
        }

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.01f)
        {
            if (ortho) { orthographicSize = Mathf.Clamp(orthographicSize - scroll * 0.08f, 0.4f, 6f); }
            else distance = Mathf.Clamp(distance - scroll * 0.35f, minDistance, maxDistance);
        }

        if (Input.GetKeyDown(KeyCode.Alpha1)) { yaw = 0f; pitch = 8f; }
        if (Input.GetKeyDown(KeyCode.Alpha2)) { yaw = 90f; pitch = 8f; }
        if (Input.GetKeyDown(KeyCode.Alpha3)) { yaw = 180f; pitch = 8f; }
        if (Input.GetKeyDown(KeyCode.Alpha4)) { yaw = 0f; pitch = 78f; }

        if (autoOrbit && !_dragging) yaw += autoSpeed * Time.deltaTime;

        // ортографическому режиму расстояние не нужно: он смотрит с большого
        // удаления, чтобы модель не «плыла» по размеру
        if (target != null) _pivot = target.position + Vector3.up * lookHeight;

        var rot = Quaternion.Euler(pitch, yaw, 0f);
        float dist = ortho ? 12f : distance;
        transform.position = _pivot + rot * new Vector3(0f, 0f, -dist);
        transform.LookAt(_pivot);

        var cam = GetComponent<Camera>();
        if (cam != null)
        {
            cam.orthographic = ortho;
            if (ortho) cam.orthographicSize = orthographicSize;
        }
    }
}
