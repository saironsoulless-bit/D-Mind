using UnityEngine;

/// <summary>
/// Строит тестовую сцену физики целиком из кода.
/// Ничего не нужно расставлять руками в редакторе.
///
/// Проверка настроек проекта:
///   - пол: Box Collider + PhysicMaterial(bounciness = 0)
///   - тело: куб, Rigidbody (mass 1, drag 0.5, angularDrag 0.5)
///   - куб падает с высоты, не пружинит и не проваливается => проект настроен верно,
///     значит причина проблем в самом скелете рэгдолла (коллайдеры/суставы)
///   - если пружинит: правим Bounce Threshold / Solver Iterations
/// </summary>
public class PhysicsProbeScene : MonoBehaviour
{
    [Header("Пол")]
    public Vector3 groundSize = new Vector3(20f, 0.5f, 20f);
    public float groundBounciness = 0f;
    public float groundFriction = 0.6f;

    [Header("Тело")]
    public float bodyMass = 1f;
    public float bodyDrag = 0.5f;
    public float bodyAngularDrag = 0.5f;
    public float dropHeight = 3f;

    [Header("Солвер")]
    public float bounceThreshold = 1f;
    public int solverIterations = 6;
    public int solverVelocityIterations = 1;

    public GameObject Body { get; private set; }
    public Rigidbody BodyRb { get; private set; }

    private Vector3 bodyStart;
    private GUIStyle label;
    private bool landedClean;
    private float landedSpeed;

    void Awake()
    {
        Physics.bounceThreshold = bounceThreshold;
        Physics.defaultSolverIterations = solverIterations;
        Physics.defaultSolverVelocityIterations = solverVelocityIterations;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        BuildLight();
        BuildGround();
        BuildBody();
        BuildCamera();
    }

    void BuildLight()
    {
        var go = new GameObject("Directional Light");
        var l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = 1.1f;
        l.shadows = LightShadows.Soft;
        go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
    }

    void BuildGround()
    {
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Ground";
        ground.transform.SetParent(transform, false);
        ground.transform.localScale = groundSize;
        ground.transform.position = new Vector3(0f, -groundSize.y * 0.5f, 0f);

        var col = ground.GetComponent<BoxCollider>();
        col.size = Vector3.one;               // масштаб задаёт размер
        col.material = new PhysicsMaterial("GroundPM")
        {
            bounciness = groundBounciness,
            dynamicFriction = groundFriction,
            staticFriction = groundFriction,
            bounceCombine = PhysicsMaterialCombine.Minimum,
            frictionCombine = PhysicsMaterialCombine.Average
        };

        var r = ground.GetComponent<MeshRenderer>();
        r.material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        r.material.color = new Color(0.22f, 0.26f, 0.32f);
    }

    void BuildBody()
    {
        Body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Body.name = "RagdollProbeBody";
        Body.transform.SetParent(transform, false);
        Body.transform.localScale = Vector3.one;
        bodyStart = new Vector3(0f, dropHeight, 0f);
        Body.transform.position = bodyStart;

        BodyRb = Body.AddComponent<Rigidbody>();
        BodyRb.mass = bodyMass;
        BodyRb.linearDamping = bodyDrag;
        BodyRb.angularDamping = bodyAngularDrag;
        BodyRb.useGravity = true;
        BodyRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        BodyRb.interpolation = RigidbodyInterpolation.Interpolate;

        var r = Body.GetComponent<MeshRenderer>();
        r.material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        r.material.color = new Color(0.85f, 0.35f, 0.30f);
    }

    void BuildCamera()
    {
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.08f, 0.10f);
        cam.fieldOfView = 55f;
        camGo.transform.position = new Vector3(5.5f, 3.2f, -6.5f);
        camGo.transform.LookAt(new Vector3(0f, 1f, 0f));
        camGo.AddComponent<AudioListener>();
    }

    void OnCollisionEnter(Collision c)
    {
        if (c.rigidbody == BodyRb && !landedClean)
        {
            landedSpeed = Mathf.Abs(c.relativeVelocity.y);
            if (landedSpeed < 0.25f) landedClean = true;
            Debug.Log($"[Probe] контакт, |Vy| = {landedSpeed:F3} м/с");
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space)) ResetBody();
        if (Input.GetKeyDown(KeyCode.UpArrow))
        {
            Physics.bounceThreshold += 0.25f;
            Debug.Log($"[Probe] Bounce Threshold = {Physics.bounceThreshold:F2}");
        }
        if (Input.GetKeyDown(KeyCode.DownArrow))
        {
            Physics.bounceThreshold = Mathf.Max(0.01f, Physics.bounceThreshold - 0.25f);
            Debug.Log($"[Probe] Bounce Threshold = {Physics.bounceThreshold:F2}");
        }
        if (Input.GetKeyDown(KeyCode.RightArrow))
        {
            Physics.defaultSolverIterations = Mathf.Min(20, Physics.defaultSolverIterations + 1);
            Debug.Log($"[Probe] Solver Iterations = {Physics.defaultSolverIterations}");
        }
        if (Input.GetKeyDown(KeyCode.LeftArrow))
        {
            Physics.defaultSolverIterations = Mathf.Max(1, Physics.defaultSolverIterations - 1);
            Debug.Log($"[Probe] Solver Iterations = {Physics.defaultSolverIterations}");
        }
    }

    public void ResetBody()
    {
        BodyRb.position = bodyStart;
        BodyRb.rotation = Quaternion.identity;
        BodyRb.linearVelocity = Vector3.zero;
        BodyRb.angularVelocity = Vector3.zero;
        BodyRb.Sleep();
        BodyRb.WakeUp();
        landedClean = false;
        landedSpeed = 0f;
    }

    void OnGUI()
    {
        if (label == null)
        {
            label = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                richText = true,
                normal = { textColor = new Color(0.85f, 0.9f, 1f) }
            };
        }

        float vy = BodyRb != null ? Mathf.Abs(BodyRb.linearVelocity.y) : 0f;
        string verdict;
        if (BodyRb == null) verdict = "—";
        else if (BodyRb.position.y < -5f) verdict = "<color=#ff5555>ПРОВАЛ: тело ушло под пол</color>";
        else if (!BodyRb.IsSleeping() && vy > 0.3f) verdict = "<color=#ffcc55>ещё движется</color>";
        else if (landedClean || BodyRb.IsSleeping()) verdict = "<color=#66dd88>OK: лежит без отскока</color>";
        else verdict = "<color=#aaddff>покой</color>";

        string text =
            "<b>ЭТАП 1 — Проверка физики проекта</b>\n" +
            $"Bounce Threshold: {Physics.bounceThreshold:F2}   (↑ / ↓)\n" +
            $"Solver Iterations: {Physics.defaultSolverIterations}   (→ / ←)\n" +
            $"Rigidbody: mass={bodyMass}, drag={bodyDrag}, angularDrag={bodyAngularDrag}\n" +
            $"Пол bounciness: {groundBounciness}\n" +
            $"|Vy|: {vy:F3}   Последний контакт: {landedSpeed:F3}\n" +
            $"Статус: {verdict}\n" +
            "<b>SPACE</b> — сбросить тело заново";

        GUI.Box(new Rect(12, 12, 470, 172), GUIContent.none);
        GUI.Label(new Rect(24, 20, 450, 160), text, label);
    }
}