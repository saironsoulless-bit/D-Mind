// RoxyMini.cs  (Editor) — минимальный тест передачи момента.
// Цепочка: таз(2 кг) → бедро(1) → голеностоп(0.5) → стопа(0.3), всё ArticulationBody.
// Проверяем: 1) двигается ли стопа от серво; 2) наклоняется ли таз от момента стопы.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public class RoxyMini
{
    static GameObject AddBody(string name, Transform parent, Vector3 localPos, float mass,
                              ArticulationJointType jt, bool root = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var ab = go.AddComponent<ArticulationBody>();
        ab.mass = mass;
        ab.jointType = jt;
        ab.matchAnchors = true;
        ab.collisionDetectionMode = CollisionDetectionMode.Continuous;
        var col = go.AddComponent<CapsuleCollider>();
        col.direction = 1; col.radius = 0.03f; col.height = 0.12f;
        if (root) ab.immovable = false;
        return go;
    }

    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor"; floor.transform.position = new Vector3(0, -0.05f, 0);
        floor.transform.localScale = new Vector3(4, 0.1f, 4);

        // таз на высоте 0.5, дальше вниз
        var pelvis = AddBody("pelvis", null, new Vector3(0, 0.5f, 0), 2f,
                             ArticulationJointType.FixedJoint, true);
        var thigh = AddBody("thigh", pelvis.transform, new Vector3(0, -0.12f, 0), 1f,
                            ArticulationJointType.RevoluteJoint);
        var ankle = AddBody("ankle", thigh.transform, new Vector3(0, -0.12f, 0), 0.5f,
                            ArticulationJointType.RevoluteJoint);
        var foot = AddBody("foot", ankle.transform, new Vector3(0, -0.02f, 0.05f), 0.3f,
                           ArticulationJointType.RevoluteJoint);
        // стопа — коробка, длинная по Z
        var fc = foot.GetComponent<CapsuleCollider>();
        Object.DestroyImmediate(fc);
        var fbx = foot.AddComponent<BoxCollider>();
        fbx.size = new Vector3(0.1f, 0.03f, 0.24f);

        var abThigh = thigh.GetComponent<ArticulationBody>();
        var abAnkle = ankle.GetComponent<ArticulationBody>();
        var abFoot = foot.GetComponent<ArticulationBody>();

        // приводы: бедро/голеностоп — серво с жёсткостью, держат 0
        void SetServo(ArticulationBody b, float stiff)
        {
            var d = b.xDrive;
            d.stiffness = stiff; d.damping = stiff * 0.02f; d.forceLimit = 500f;
            d.lowerLimit = -60f; d.upperLimit = 60f; d.target = 0f;
            b.xDrive = d;
        }
        SetServo(abThigh, 20000f);
        SetServo(abAnkle, 5000f);
        SetServo(abFoot, 5000f);

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.005f;

        // опустить стопу на пол
        for (int it = 0; it < 8; it++)
        {
            float low = float.MaxValue;
            foreach (var c in pelvis.GetComponentsInChildren<Collider>())
                if (c.bounds.min.y < low) low = c.bounds.min.y;
            if (Mathf.Abs(low) < 0.004f) break;
            pelvis.GetComponent<ArticulationBody>().TeleportRoot(
                pelvis.transform.position - new Vector3(0, low, 0), pelvis.transform.rotation);
            Physics.SyncTransforms();
        }

        Debug.Log($"Mini: старт тазY={pelvis.transform.position.y:F3} upZ={pelvis.transform.up.z:F3}");

        // фаза 1: просто стоим (мышцы держат)
        for (int i = 0; i < 400; i++) Physics.Simulate(Time.fixedDeltaTime);
        Debug.Log($"Mini: после 2 с стояния: тазY={pelvis.transform.position.y:F3} upZ={pelvis.transform.up.z:F3} "
                  + $"ankleQ={abAnkle.jointPosition[0] * Mathf.Rad2Deg:F1}°");

        // фаза 2: даём момент голеностопу, смотрим, наклоняется ли таз
        var beforeUpZ = pelvis.transform.up.z;
        for (int i = 0; i < 200; i++)
        {
            abAnkle.AddRelativeTorque(Vector3.right * 50f);   // момент 50 Н·м
            Physics.Simulate(Time.fixedDeltaTime);
        }
        Debug.Log($"Mini: после момента 50 Н·м 1 с: upZ {beforeUpZ:F3} → {pelvis.transform.up.z:F3} "
                  + $"(изменился ли наклон таза?)");

        // фаза 3: задаём таргет голеностопа, смотрим реакцию таза
        var d2 = abAnkle.xDrive;
        d2.target = 20f; abAnkle.xDrive = d2;
        beforeUpZ = pelvis.transform.up.z;
        for (int i = 0; i < 200; i++) Physics.Simulate(Time.fixedDeltaTime);
        Debug.Log($"Mini: после target=20°: upZ {beforeUpZ:F3} → {pelvis.transform.up.z:F3} "
                  + $"ankleQ={abAnkle.jointPosition[0] * Mathf.Rad2Deg:F1}°");

        EditorApplication.Exit(0);
    }
}