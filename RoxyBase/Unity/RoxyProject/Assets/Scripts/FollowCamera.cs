using UnityEngine;

/// <summary>
/// Камера от третьего лица с ручным вращением.
///
///   правая кнопка мыши + движение      — вращать вокруг персонажа
///   колесо мыши                        — приблизить / отдалить
///   средняя кнопка + движение          — тоже вращение
///   C                                  — вернуть камеру за спину
///
/// Камера автоматически разворачивается за персонажем только когда
/// игрок её не трогает, поэтому ручной обзор не «выдёргивается».
/// </summary>
public class FollowCamera : MonoBehaviour
{
    public Transform target;

    [Header("Дистанция")]
    public float distance = 4.0f;
    public float minDistance = 1.5f;
    public float maxDistance = 9f;
    public float zoomSpeed = 3f;

    [Header("Высота")]
    public float height = 1.45f;
    public float lookHeight = 0.95f;

    [Header("Управление мышью")]
    public float mouseSensitivity = 3.2f;
    public float keyboardTurnSpeed = 90f;
    public float minPitch = -25f;
    public float maxPitch = 65f;

    /// <summary>Публичный поворот для скриптов и автотестов.</summary>
    public void RotateBy(float yawDelta, float pitchDelta = 0f)
    {
        yaw += yawDelta;
        pitch = Mathf.Clamp(pitch + pitchDelta, minPitch, maxPitch);
        lastInputTime = Time.time;
        rotatedByMouse = true;
    }

    public bool rotatedByMouse;

    [Header("Сглаживание")]
    public float positionSmooth = 0.10f;
    public float rotationSmooth = 9f;

    [Header("Автоповорот за спину")]
    [Range(0f, 1f)] public float autoFollow = 0.6f;
    [Tooltip("Секунд без ввода мыши, после которых камера снова едет за спину")]
    public float autoFollowDelay = 1.6f;

    float yaw;            // текущий угол вокруг персонажа
    float pitch;          // наклон
    float lastInputTime = -99f;
    Vector3 velocity;

    void Start()
    {
        if (target != null) yaw = target.eulerAngles.y;
        pitch = 12f;
        Snap();
    }

    void Update()
    {
        if (target == null) return;

        // ---- вращение мышью ----
        bool rotating = Input.GetMouseButton(1) || Input.GetMouseButton(2);
        if (rotating)
        {
            yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            lastInputTime = Time.time;
            rotatedByMouse = true;
        }

        // ---- вращение с клавиатуры (если мышь недоступна) ----
        float ky = 0f, kp = 0f;
        if (Input.GetKey(KeyCode.Comma)) ky -= 1f;
        if (Input.GetKey(KeyCode.Period)) ky += 1f;
        if (Input.GetKey(KeyCode.Semicolon)) kp += 1f;
        if (Input.GetKey(KeyCode.Quote)) kp -= 1f;

        if (Mathf.Abs(ky) > 0.01f || Mathf.Abs(kp) > 0.01f)
        {
            yaw += ky * keyboardTurnSpeed * Time.deltaTime;
            pitch = Mathf.Clamp(pitch + kp * keyboardTurnSpeed * Time.deltaTime,
                                minPitch, maxPitch);
            lastInputTime = Time.time;
        }

        // ---- зум ----
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.001f)
        {
            distance = Mathf.Clamp(distance - scroll * zoomSpeed, minDistance, maxDistance);
            lastInputTime = Time.time;
        }

        // ---- вернуть за спину ----
        if (Input.GetKeyDown(KeyCode.C))
        {
            yaw = target.eulerAngles.y;
            pitch = 12f;
            lastInputTime = Time.time;
        }

        // ---- автоповорот, только если игрок давно не трогал камеру ----
        if (Time.time - lastInputTime > autoFollowDelay)
        {
            float targetYaw = target.eulerAngles.y;
            yaw = Mathf.LerpAngle(yaw, targetYaw, autoFollow * Time.deltaTime * 2f);
        }
    }

    void LateUpdate()
    {
        if (target == null) return;

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + Vector3.up * height;

        Vector3 desired = pivot - rot * Vector3.forward * distance;

        transform.position = Vector3.SmoothDamp(
            transform.position, desired, ref velocity, positionSmooth);

        Vector3 lookAt = target.position + Vector3.up * lookHeight;
        Quaternion want = Quaternion.LookRotation(lookAt - transform.position);
        transform.rotation = Quaternion.Slerp(transform.rotation, want,
                                               Time.deltaTime * rotationSmooth);
    }

    public void Snap()
    {
        if (target == null) return;
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + Vector3.up * height;
        transform.position = pivot - rot * Vector3.forward * distance;
        Vector3 lookAt = target.position + Vector3.up * lookHeight;
        transform.rotation = Quaternion.LookRotation(lookAt - transform.position);
    }
}
