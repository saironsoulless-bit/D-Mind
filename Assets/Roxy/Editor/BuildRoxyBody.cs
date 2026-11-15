// BuildRoxyBody.cs  (Editor)
// Собирает тело Роксаны из bones_unity.json + OBJ-мешей на ArticulationBody.
// Запуск: Unity -batchmode -executeMethod BuildRoxyBody.Build
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public class BuildRoxyBody
{
    [System.Serializable]
    public class Bone
    {
        public string name;
        public string parent;
        public float x, y, z;
        // ПОВОРОТ кости (локальный, из glTF). Без него части тела «лежат».
        public float qx, qy, qz, qw;
        public string joint;
        public string muscle;
        public float mass;
    }
    [System.Serializable]
    public class BoneList { public Bone[] items; }

    [MenuItem("Roxy/Build Body")]
    public static void Build()
    {
        string json = File.ReadAllText("Assets/Roxy/bones_unity.json");
        BoneList list = JsonUtility.FromJson<BoneList>("{\"items\":" + json + "}");
        Bone[] bones = list.items;

        // СНАЧАЛА чистая сцена, потом строим (иначе NewScene сотрёт созданное)
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var byName = bones.ToDictionary(b => b.name, b => b);
        BuildLengths(bones);
        var parent = new GameObject("Roxanne");

        var created = new Dictionary<string, GameObject>();
        int guard = 0;
        while (created.Count < bones.Length && guard++ < 1000)
        {
            foreach (var b in bones)
            {
                if (created.ContainsKey(b.name)) continue;
                if (!string.IsNullOrEmpty(b.parent) && !created.ContainsKey(b.parent)) continue;

                GameObject go = new GameObject(b.name);
                go.transform.SetParent(!string.IsNullOrEmpty(b.parent) ? created[b.parent].transform : parent.transform, false);
                go.transform.localPosition = new Vector3(b.x, b.y, b.z);
                // ПОВОРОТ КОСТИ из glTF: без него все части остаются в исходной
                // ориентации файла и «лежат» (тело вертикально, части — плашмя).
                go.transform.localRotation = new Quaternion(b.qx, b.qy, b.qz, b.qw);

                var ab = go.AddComponent<ArticulationBody>();
                ab.mass = b.mass;
                // ГОЛЕНОСТОП — РЕВОЛЬВЕРНЫЙ (одна ось, как motor в MuJoCo).
                // Измерено: сферический голеностоп гасил момент на трёх осях —
                // при target=+20° таз не двигался. Револьверный передаёт напрямую.
                bool isAnkle = b.name.Contains("Ankle_jnt");
                ab.jointType = (b.joint == "revolute" || isAnkle) ? ArticulationJointType.RevoluteJoint
                             : b.joint == "spherical" ? ArticulationJointType.SphericalJoint
                             : ArticulationJointType.FixedJoint;
                ab.matchAnchors = true;
                ab.anchorPosition = Vector3.zero;
                ab.collisionDetectionMode = CollisionDetectionMode.Continuous;

                // визуальный меш
                AddMesh(go, b.name);

                // коллизия
                AddCollider(go, b);

                // мышца (для баланса и позы)
                AddMuscle(go, b);

                created[b.name] = go;
            }
        }

        Debug.Log("BuildRoxyBody: создано тел " + created.Count + " / " + bones.Length);

        // контроллер на корень
        var rootGo = created["Root_jnt_02"];
        var ctrl = rootGo.AddComponent<RoxyStandingController>();
        ctrl.root = rootGo.transform;

        // ОТКЛЮЧИТЬ САМОКОЛЛИЗИЮ ТЕЛА: иначе коллайдеры соседних костей
        // расталкивают друг друга и тело «надувается» (было в MuJoCo).
        foreach (var go in created.Values) go.layer = 8;   // слой тела
        Physics.IgnoreLayerCollision(8, 8, true);          // тело не бьётся о себя
        Physics.IgnoreLayerCollision(8, 0, false);         // но бьётся о пол (слой 0)

        // ФИЗИЧЕСКИЙ МАТЕРИАЛ С ТРЕНИЕМ — В САМОЙ СЦЕНЕ, а не в тестах.
        // Без него (материал=null, трение=-1) стопа скользила 11 см за 0.3 с,
        // и весь момент бедра уходил в проскальзывание, а не в наклон корпуса.
        var boot = new PhysicsMaterial("BootRubber");
        boot.staticFriction = 10f;
        boot.dynamicFriction = 10f;
        boot.bounciness = 0f;
        boot.frictionCombine = PhysicsMaterialCombine.Maximum;
        AssetDatabase.CreateAsset(boot, "Assets/Roxy/BootRubber.asset");
        AssetDatabase.SaveAssets();

        int frictionApplied = 0;
        foreach (var go in created.Values)
            foreach (var c in go.GetComponents<Collider>())
                if (c is BoxCollider) { c.sharedMaterial = boot; frictionApplied++; }
        Debug.Log($"BuildRoxyBody: трение применено к {frictionApplied} коллайдерам стоп");

        // пол и сохранение
        parent.transform.position = Vector3.zero;
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Floor";
        var fc = floor.GetComponent<Collider>();
        if (fc != null) fc.sharedMaterial = boot;
        floor.layer = 0;

        // КАМЕРА — без неё на Play «No camera rendering» (не было в сборщике).
        if (Camera.main == null)
        {
            var cam = new GameObject("MainCamera");
            cam.tag = "MainCamera";
            cam.AddComponent<Camera>();
            cam.transform.position = new Vector3(2.5f, 1.8f, 2.5f);
            cam.transform.LookAt(new Vector3(0f, 1.1f, 0f));
            cam.AddComponent<AudioListener>();
            var sun = new GameObject("Sun");
            sun.AddComponent<Light>().type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(45f, 35f, 0f);
        }

        EditorSceneManager.SaveScene(scene, "Assets/Roxy/RoxyScene.unity");
        Debug.Log("BuildRoxyBody: сцена сохранена в Assets/Roxy/RoxyScene.unity");
        EditorApplication.Exit(0);
    }

    static void AddMesh(GameObject go, string name)
    {
        string path = "Assets/Roxy/mesh/" + name + ".obj";
        if (!File.Exists(path)) return;
        Mesh m = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is Mesh mm) { m = mm; break; }
        if (m == null) return;
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = m;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = new Material(Shader.Find("Standard"));
    }

    static Dictionary<string, float> LENGTHS = new Dictionary<string, float>();

    static void BuildLengths(Bone[] bones)
    {
        LENGTHS.Clear();
        foreach (var b in bones)
        {
            float best = 0f;
            foreach (var c in bones)          // ищем детей: у них parent == b.name
            {
                if (c.parent != b.name) continue;
                float d = new Vector3(c.x, c.y, c.z).magnitude;
                if (d > best) best = d;
            }
            LENGTHS[b.name] = best;
        }
    }

    static void AddCollider(GameObject go, Bone b)
    {
        float len = LENGTHS.ContainsKey(b.name) ? LENGTHS[b.name] : 0.1f;

        if (b.name.Contains("Ankle_jnt"))
        {
            // ступня: ДЛИННАЯ вдоль хода (ось Z в Unity), пятка назад от сустава
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.11f, 0.06f, 0.24f);
            box.center = new Vector3(0f, 0.02f, 0.06f);   // вперёд, как настоящая ступня
            return;
        }
        if (b.name.Contains("Toe_jnt"))
        {
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.10f, 0.05f, 0.10f);
            box.center = new Vector3(0f, 0.01f, 0.02f);
            return;
        }
        // ТАЗ: коробка вокруг центра таза (капсула к бедру смещала массу вперёд)
        if (b.name == "Root_jnt_02")
        {
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.26f, 0.26f, 0.17f);
            box.center = new Vector3(0f, -0.03f, 0f);
            return;
        }

        // капсула ПО ДЛИНЕ КОСТИ (иначе капсулы перекрываются и расталкивают тело)
        float r = Mathf.Clamp(len * 0.18f, 0.012f, 0.055f);
        float h = Mathf.Max(len - 2f * r, 0.01f);
        if (len < 0.03f)
        {
            var sp = go.AddComponent<SphereCollider>();
            sp.radius = 0.015f;
            return;
        }
        var cap = go.AddComponent<CapsuleCollider>();
        cap.direction = 1;                       // вдоль локальной Y
        cap.radius = r;
        cap.height = h;
        cap.center = new Vector3(0f, -h * 0.5f, 0f);   // вниз от сустава
    }

    static void AddMuscle(GameObject go, Bone b)
    {
        if (b.joint == "root" || b.muscle == "none") return;
        var ab = go.GetComponent<ArticulationBody>();
        bool isAnkle = b.name.Contains("Ankle_jnt");

        // ГОЛЕНОСТОП (револьверный, 1 ось X) — балансовая мышца «камбаловидная»
        if (isAnkle || b.joint == "revolute")
        {
            var m = go.AddComponent<RoxyMuscle>();
            m.body = ab;
            m.axis = ArticulationDriveAxis.X;
            if (b.muscle == "calf" || isAnkle)
            {
                m.role = "anklePitch";
                // ЖЁСТКИЙ голеностоп прямо в сборщике: тело должно стоять на
                // одних мышцах ещё до первого решения агента. Слабые 5000/120/900
                // давали «тряпичную» стопу и мгновенное падение.
                m.stiffness = 40000f; m.damping = 800f; m.forceLimit = 4000f;
            }
            else
            {
                m.role = "posture";
                if (b.muscle == "quad" || b.muscle == "glute") { m.stiffness = 40000f; m.damping = 500f; m.forceLimit = 2500f; }
                if (b.muscle == "spine") { m.stiffness = 4000f; m.damping = 120f; m.forceLimit = 1500f; }
                if (b.muscle == "arm") { m.stiffness = 2500f; m.damping = 500f; m.forceLimit = 800f; }
            }
            m.restAngle = 0f;
            return;
        }

        if (b.joint == "spherical")
        {
            // бёдра/плечи/спина/шея/голова/кисти: три оси позы
            float stiff = b.muscle == "spine" ? 4000f : 40000f;
            float damp = b.muscle == "spine" ? 120f : 500f;
            float fl = b.muscle == "spine" ? 1500f : 2500f;
            foreach (var ax in new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z })
            {
                var m = go.AddComponent<RoxyMuscle>();
                m.body = ab; m.axis = ax; m.role = "posture";
                m.stiffness = stiff; m.damping = damp; m.forceLimit = fl; m.restAngle = 0f;
            }
            return;
        }
    }
}
