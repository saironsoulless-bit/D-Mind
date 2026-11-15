// BuildPhysics.cs (Editor) — СБОРКА ФИЗИКИ (стабильная версия).
//
// История: несколько регрессов подряд. Здесь зафиксировано рабочее:
//   • matchAnchors=true и НИКАКОГО затирания anchorPosition/anchorRotation
//     (иначе поза из glTF схлопывается);
//   • лимиты ОТ УГЛА ПОКОЯ (в T-позе суставы уже под ненулевыми углами);
//   • stiffness/damping СБАЛАНСИРОВАНЫ (30000/600 → голова крутилась волчком);
//   • калибровка оси сгиба на ВРЕМЕННОЙ копии (симуляция в сцене портила позу);
//   • спавн: тело ставится так, чтобы низ коллайдеров был на полу.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public class BuildPhysics
{
    // ── параметры приводов ────────────────────────────────────────────────
    // РЕЖИМ ПРОВЕРКИ АНАТОМИИ: суставы МЯГКИЕ, тело оседает под тяжестью и
    // видно, что колени/локти/бёдра реально гнутся (жалоба «не гнутся»
    // была из-за жёстких приводов 2500, которые держали T-позу намертво).
    // Для стойки жёсткость потом поднимаем (см. STAND_MODE).
    public static bool RagdollMode = true;

    static float HOLD_STIFF => RagdollMode ? 900f : 6000f;
    static float HOLD_DAMP  => RagdollMode ? 120f : 900f;
    static float HOLD_FORCE => RagdollMode ? 600f : 2500f;

    static float LIMB_STIFF => RagdollMode ? 120f : 2500f;
    static float LIMB_DAMP  => RagdollMode ? 25f : 400f;
    static float LIMB_FORCE => RagdollMode ? 250f : 1200f;

    static ArticulationJointType JointOf(string n)
    {
        if (n == "Root_jnt_02") return ArticulationJointType.FixedJoint;
        if (n.Contains("_end_") || n.Contains("IK_tracking") || n.Contains("Knee_PV")
            || n.Contains("World_Prop") || n.Contains("Prop_jnt"))
            return ArticulationJointType.FixedJoint;
        return ArticulationJointType.SphericalJoint;
    }

    static float MassOf(string n)
    {
        if (n == "Root_jnt_02") return 14f;
        if (n == "Spine1_jnt_04") return 8f;
        if (n == "Spine_jnt_03") return 5f;
        if (n == "Head_jnt_06") return 4f;
        if (n.Contains("UpperLeg")) return 7f;
        if (n.Contains("Knee")) return 3.4f;
        if (n.Contains("Ankle")) return 1.1f;
        if (n.Contains("Toe")) return 0.3f;
        if (n.Contains("Shoulder")) return 1.6f;
        if (n.Contains("Elbow")) return 2f;
        if (n.Contains("Wrist")) return 0.9f;
        if (n.Contains("Neck")) return 1.2f;
        if (n.Contains("Jaw")) return 0.4f;
        if (n.Contains("Tail")) return 0.2f;
        return 0.1f;
    }

    // ставит лимиты ОТ ПОКОЯ; limb=true → мягче (гнётся), иначе жёстче (корпус)
    static void SetLimits(ArticulationBody ab, string n)
    {
        if (ab.jointType == ArticulationJointType.FixedJoint) return;
        HumanLimits.Get(n, out var lx, out var ly, out var lz);

        bool limb = n.Contains("UpperLeg") || n.Contains("Knee_jnt") || n.Contains("Ankle_jnt")
                 || n.Contains("Toe_jnt") || n.Contains("Shoulder_jnt") || n.Contains("Elbow_jnt")
                 || n.Contains("Wrist") || n.Contains("Pinky") || n.Contains("Middle")
                 || n.Contains("Index") || n.Contains("Thumb");

        float stiff = limb ? LIMB_STIFF : HOLD_STIFF;
        float damp = limb ? LIMB_DAMP : HOLD_DAMP;
        float force = limb ? LIMB_FORCE : HOLD_FORCE;

        SetOne(ab, ArticulationDriveAxis.X, lx, stiff, damp, force);
        SetOne(ab, ArticulationDriveAxis.Y, ly, stiff, damp, force);
        SetOne(ab, ArticulationDriveAxis.Z, lz, stiff, damp, force);
    }

    static void SetOne(ArticulationBody ab, ArticulationDriveAxis ax, HumanLimits.Range r,
                       float stiff, float damp, float force)
    {
        // угол покоя — из текущей позы (T-поза из glTF)
        int idx = ax == ArticulationDriveAxis.X ? 0 : ax == ArticulationDriveAxis.Y ? 1 : 2;
        float rest = 0f;
        var jp = ab.jointPosition;
        if (idx < jp.dofCount) rest = jp[idx] * Mathf.Rad2Deg;

        var d = ax == ArticulationDriveAxis.X ? ab.xDrive
              : ax == ArticulationDriveAxis.Y ? ab.yDrive : ab.zDrive;

        d.lowerLimit = Mathf.Min(rest + r.lo, rest + r.hi);
        d.upperLimit = Mathf.Max(rest + r.lo, rest + r.hi);
        d.stiffness = stiff;
        d.damping = damp;
        d.forceLimit = force;
        d.target = rest;

        if (ax == ArticulationDriveAxis.X) ab.xDrive = d;
        else if (ax == ArticulationDriveAxis.Y) ab.yDrive = d;
        else ab.zDrive = d;
    }

    public static void Run()
    {
        // 1. префаб
        var assets = AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/Roxy" });
        GameObject prefab = null;
        foreach (var g in assets)
        {
            var path = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileName(path).Contains("Roxanne"))
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        if (prefab == null) { Debug.Log("Phys: нет префаба"); EditorApplication.Exit(1); return; }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        root.name = "Roxanne";

        // 2. кейтар
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToList())
        {
            string mn = smr.sharedMesh != null ? smr.sharedMesh.name : "";
            if (mn.Contains("Keytar")) Object.DestroyImmediate(smr.gameObject);
        }

        // 3. скелет
        var boneRoot = root.GetComponentsInChildren<Transform>(true)
                           .FirstOrDefault(t => t.name == "Root_jnt_02");
        if (boneRoot == null) { Debug.Log("Phys: нет Root_jnt_02"); EditorApplication.Exit(1); return; }

        var bones = boneRoot.GetComponentsInChildren<Transform>(true);
        int bodies = 0, muscles = 0, colliders = 0;

        // 4. первый проход: ArticulationBody (якоря НЕ трогаем!)
        foreach (var t in bones)
        {
            string n = t.name;
            var ab = t.gameObject.AddComponent<ArticulationBody>();
            bool isEnd = n.Contains("_end_");
            ab.mass = isEnd ? 0.001f : MassOf(n);
            ab.jointType = JointOf(n);
            ab.matchAnchors = true;      // Unity вычислит якорь из позы glTF
            ab.collisionDetectionMode = CollisionDetectionMode.Discrete;
            bodies++;
        }

        // синхронизация, чтобы jointPosition стали корректными
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;
        Physics.SyncTransforms();
        Physics.Simulate(0.005f);
        Physics.SyncTransforms();

        // 5. второй проход: лимиты/коллайдеры/мышцы (углы покоя уже известны)
        foreach (var t in bones)
        {
            string n = t.name;
            var ab = t.GetComponent<ArticulationBody>();
            bool isEnd = n.Contains("_end_");
            float len = t.childCount > 0 ? Vector3.Distance(t.position, t.GetChild(0).position) : 0.1f;

            // коллайдеры только на крупных костях
            bool big = n.Contains("Root_jnt") || n.Contains("Spine") || n.Contains("Neck")
                    || n.Contains("Head_jnt") || n.Contains("UpperLeg") || n.Contains("Knee_jnt")
                    || n.Contains("Ankle_jnt") || n.Contains("Toe_jnt") || n.Contains("Shoulder_jnt")
                    || n.Contains("Elbow_jnt") || n.Contains("Wrist_jnt")
                    || n.Contains("TailBase") || n.Contains("TailC");

            if (big && !isEnd && t.GetComponent<Collider>() == null && len > 0.05f)
            {
                if (n.Contains("Ankle_jnt") || n.Contains("Toe_jnt"))
                {
                    var b = t.gameObject.AddComponent<BoxCollider>();
                    b.size = new Vector3(0.10f, 0.05f, 0.20f);
                    b.center = new Vector3(0f, 0f, 0.03f);
                }
                else if (n.Contains("Head_jnt"))
                {
                    // ГОЛОВА: сфера по реальному размеру (было 4 см — проваливалась).
                    var sp = t.gameObject.AddComponent<SphereCollider>();
                    sp.radius = 0.14f;
                    sp.center = new Vector3(0f, 0.10f, 0f);
                }
                else if (n.Contains("Root_jnt") || n.Contains("Spine"))
                {
                    float rz = Mathf.Max(len, 0.18f);
                    var c = t.gameObject.AddComponent<CapsuleCollider>();
                    c.direction = 1;
                    c.radius = Mathf.Clamp(rz * 0.45f, 0.08f, 0.14f);
                    c.height = Mathf.Max(rz, 0.18f);
                    c.center = Vector3.zero;
                }
                else
                {
                    var c = t.gameObject.AddComponent<CapsuleCollider>();
                    float r = Mathf.Clamp(len * 0.22f, 0.03f, 0.07f);
                    c.direction = 1;
                    c.radius = r;
                    c.height = Mathf.Max(len - 2f * r, 0.04f);
                    Vector3 dirLocal = t.InverseTransformPoint(t.GetChild(0).position).normalized;
                    c.center = dirLocal * (len * 0.5f);
                }
                colliders++;
            }

            // лимиты от покоя
            SetLimits(ab, n);

            // мышца (без Apply — он затирал бы приводы)
            string m = MuscleGroup(n);
            if (m != "none" && n != "Root_jnt_02" && !isEnd)
            {
                var rm = t.gameObject.GetComponent<RoxyMuscle>();
                if (rm == null) rm = t.gameObject.AddComponent<RoxyMuscle>();
                rm.body = ab;
                rm.axis = ArticulationDriveAxis.X;
                rm.role = m == "calf" ? "anklePitch" : "posture";
                rm.stiffness = LIMB_STIFF; rm.damping = LIMB_DAMP; rm.forceLimit = LIMB_FORCE;
                rm.restAngle = 0f;
                muscles++;
            }
        }

        // 6. слой и самоколлизия
        foreach (var t in bones) t.gameObject.layer = 8;
        Physics.IgnoreLayerCollision(8, 8, false);

        var allCols = new List<Collider>(boneRoot.GetComponentsInChildren<Collider>());
        int ign = 0;
        foreach (var a in allCols)
            foreach (var b in allCols)
            {
                if (a == b) continue;
                if (a.transform.IsChildOf(b.transform) || b.transform.IsChildOf(a.transform))
                { Physics.IgnoreCollision(a, b, true); ign++; }
            }

        // 7. пол, камера, свет
        // ПОЛ С ТОЛЩИНОЙ: Plane имел bounds minY=maxY=0 (нулевая толщина) —
        // голова проходила сквозь него. Делаем куб 60×1×60, верх на y=0.
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor";
        floor.layer = 0;
        floor.transform.position = new Vector3(0f, -0.5f, 0f);
        floor.transform.localScale = new Vector3(60f, 1f, 60f);

        var cam = new GameObject("MainCamera"); cam.tag = "MainCamera";
        cam.AddComponent<Camera>(); cam.AddComponent<AudioListener>();
        cam.transform.position = new Vector3(2.6f, 1.7f, 3.2f);
        cam.transform.LookAt(new Vector3(0f, 1.0f, 0f));

        var sun = new GameObject("Sun"); sun.AddComponent<Light>().type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(45f, 35f, 0f);

        // ДИАГНОСТИКА в плеере: пишет, реально ли гнутся суставы
        boneRoot.gameObject.AddComponent<RoxyPlayerProbe>();
        // ДЕМО АНАТОМИИ: тело стоит, суставы гнутся по очереди (для просмотра)
        boneRoot.gameObject.AddComponent<RoxyAnatomyPlayer>();

        // 8. посадить на пол (низ коллайдеров = 0.02)
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.Simulate(0.005f);
        Physics.SyncTransforms();
        for (int it = 0; it < 4; it++)
        {
            float lowest = float.MaxValue;
            foreach (var c in boneRoot.GetComponentsInChildren<Collider>())
                if (c != null && c.bounds.min.y < lowest) lowest = c.bounds.min.y;
            if (lowest == float.MaxValue || Mathf.Abs(lowest - 0.02f) < 0.004f) break;
            var rab = boneRoot.GetComponent<ArticulationBody>();
            rab.TeleportRoot(boneRoot.position - new Vector3(0f, lowest - 0.02f, 0f), boneRoot.rotation);
            Physics.SyncTransforms();
        }
        foreach (var b in boneRoot.GetComponentsInChildren<ArticulationBody>())
        { b.linearVelocity = Vector3.zero; b.angularVelocity = Vector3.zero; }

        Physics.simulationMode = SimulationMode.FixedUpdate;

        Debug.Log($"Phys: тел={bodies} коллайдеров={colliders} мышц={muscles} смежных_пар_выкл={ign}");
        Debug.Log($"Phys: корень={boneRoot.position} rot={boneRoot.rotation.eulerAngles}");

        EditorSceneManager.SaveScene(scene, "Assets/Roxy/RoxyScene.unity");
        Debug.Log("Phys: сцена сохранена");
        EditorApplication.Exit(0);
    }

    static string MuscleGroup(string n)
    {
        if (n.Contains("Ankle_jnt")) return "calf";
        if (n.Contains("Knee_jnt")) return "quad";
        if (n.Contains("UpperLeg")) return "glute";
        if (n.StartsWith("Spine") || n.StartsWith("Neck") || n.StartsWith("Head")) return "spine";
        if (n.Contains("Shoulder") || n.Contains("Elbow") || n.Contains("Wrist")) return "arm";
        return "none";
    }
}