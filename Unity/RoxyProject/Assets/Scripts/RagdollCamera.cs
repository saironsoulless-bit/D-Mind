using UnityEngine;

/// <summary>Орбитальная камера вокруг куклы: ЛКМ — вращение, колесо — зум.</summary>
public class RagdollCamera : MonoBehaviour
{
    public Transform target;
    public float distance = 3.2f;
    public float minDistance = 1.2f;
    public float maxDistance = 8f;
    public float yaw = 25f;
    public float pitch = 12f;
    public float lookHeight = 0.95f;
    public float sensitivity = 4f;
    public bool autoFrame = true;
    public float minHeight = 0.25f;

    Vector3 _lastMouse;
    Vector3 _focus;

    void Start()
    {
        if (target != null) _focus = target.position + Vector3.up * lookHeight;
    }

    void LateUpdate()
    {
        if (target == null) return;

        // при падении кукла уходит вниз — камера плавно опускается за ней,
        // иначе после снятия фиксатора она уходит из кадра
        Vector3 want = target.position + Vector3.up * lookHeight;
        if (autoFrame)
        {
            if (_focus == Vector3.zero) _focus = want;
            float k = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
            _focus = Vector3.Lerp(_focus, want, k);
        }
        else _focus = want;
        _focus.y = Mathf.Max(_focus.y, minHeight);

        if (Input.GetMouseButtonDown(0)) _lastMouse = Input.mousePosition;
        if (Input.GetMouseButton(0))
        {
            Vector3 d = Input.mousePosition - _lastMouse;
            yaw += d.x * sensitivity * 0.25f;
            pitch -= d.y * sensitivity * 0.25f;
            pitch = Mathf.Clamp(pitch, -70f, 80f);
            _lastMouse = Input.mousePosition;
        }

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.01f)
            distance = Mathf.Clamp(distance - scroll * 0.4f, minDistance, maxDistance);

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pos = _focus + rot * new Vector3(0f, 0f, -distance);

        transform.position = pos;
        transform.rotation = Quaternion.LookRotation(_focus - pos, Vector3.up);
    }
}
