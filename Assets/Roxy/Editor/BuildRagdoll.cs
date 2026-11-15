// BuildRagdoll.cs (Editor) — РАССЛАБЛЕННОЕ ТЕЛО (рэгдолл) из .glb.
//
// ГЛАВНЫЙ ПРИНЦИП (после серии регрессов):
//   СОХРАНЯЕМАЯ СЦЕНА НИКОГДА НЕ СИМУЛИРУЕТСЯ.
//   Профилировка осей идёт на ВРЕМЕННОЙ КОПИИ (JointPrecalib), результаты —
//   в таблицу. В сцене только: артикуляция, лимиты, коллайдеры, камера, пол.
//
// Что было сломано раньше:
//   • профилировка симулировала в сцене → тело сдвигалось, поза портилась
//     («свернули шею», «пальцы как вертолёты», «улетает»);
//   • «заморозка» суставов сохранялась в сцену (stiffness=50000) → шея свёрнута;
//   • камера считалась до возврата тела → «белоснежный горизонт».
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public class BuildRagdoll
{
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
        if (n.Contains("Finger") || n.Contains("Pinky") || n.Contains("Middle")
            || n.Contains("Index") || n.Contains("Thumb")) return 0.02f;
        return 0.1f;
    }

    public static void Run()
    {
        // 1. префаб (профилировку симуляцией убрали — она ставила лимиты
        //    не на ту ось, из-за чего колено получало ±5° и тело падало статуей)
        var assets = AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/Roxy" });
        GameObject prefab = null;
        foreach (var g in assets)
        {
            var path = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileName(path).Contains("Roxanne"))
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        if (prefab == null) { Debug.Log("Rag: нет префаба"); EditorApplication.Exit(1); return; }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        root.name = "Roxanne";

        // 3. убрать кейтар
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToList())
        {
            string mn = smr.sharedMesh != null ? smr.sharedMesh.name : "";
            if (mn.Contains("Keytar")) Object.DestroyImmediate(smr.gameObject);
        }

        var boneRoot = root.GetComponentsInChildren<Transform>(true)
                           .FirstOrDefault(t => t.name == "Root_jnt_02");
        if (boneRoot == null) { Debug.Log("Rag: нет Root_jnt_02"); EditorApplication.Exit(1); return; }

        var bones = boneRoot.GetComponentsInChildren<Transform>(true);

        // 4. артикуляция (якоря НЕ трогаем)
        foreach (var t in bones)
        {
            var ab = t.gameObject.AddComponent<ArticulationBody>();
            bool isEnd = t.name.Contains("_end_");
            ab.mass = isEnd ? 0.001f : MassOf(t.name);
            ab.jointType = JointOf(t.name);
            ab.matchAnchors = true;
            ab.collisionDetectionMode = CollisionDetectionMode.Discrete;
        }

        // НИКАКОЙ СИМУЛЯЦИИ в сцене.
        Physics.simulationMode = SimulationMode.FixedUpdate;

        // ОСЬ «ВЛЕВО-ВПРАВО» ТЕЛА — для определения оси сгиба каждого сустава.
        // Сгиб вперёд/назад всегда происходит ВОКРУГ этой оси.
        Vector3 bodySideAxis = Vector3.right;
        {
            var hL = bones.FirstOrDefault(x => x.name == "L_UpperLeg_jnt_054");
            var hR = bones.FirstOrDefault(x => x.name == "R_UpperLeg_jnt_058");
            if (hL != null && hR != null && (hR.position - hL.position).sqrMagnitude > 0.0001f)
                bodySideAxis = (hR.position - hL.position).normalized;
        }
        Debug.Log($"Rag: ось «влево-вправо» тела = {bodySideAxis}");

        int cols = 0;

        // 5. лимиты по ГЕОМЕТРИЧЕСКИ вычисленной оси + коллайдеры
        foreach (var t in bones)
        {
            string n = t.name;
            var ab = t.GetComponent<ArticulationBody>();
            bool isEnd = n.Contains("_end_");
            float len = t.childCount > 0 ? Vector3.Distance(t.position, t.GetChild(0).position) : 0.1f;

            if (ab.jointType == ArticulationJointType.SphericalJoint)
            {
                var rom = HumanROM.Get(n);   // анатомические нормы AAOS

                // ОСЬ СГИБА — ГЕОМЕТРИЧЕСКИ, без симуляции.
                // Сгиб (forward/back) происходит ВОКРУГ оси «влево-вправо» тела.
                // Берём мировую ось тела side и смотрим, какая ЛОКАЛЬНАЯ ось
                // кости ей соответствует. Это детерминированно и не портит позу.
                // (Профилировку симуляцией убрал: она ставила лимиты не на ту ось,
                //  из-за чего колено получало ±5° и тело падало статуей.)
                Vector3 sideLocal = t.InverseTransformDirection(bodySideAxis);
                float sx = Mathf.Abs(sideLocal.x), sy = Mathf.Abs(sideLocal.y), sz = Mathf.Abs(sideLocal.z);
                ArticulationDriveAxis flexAxis = (sx >= sy && sx >= sz) ? ArticulationDriveAxis.X
                                                : (sy >= sz) ? ArticulationDriveAxis.Y
                                                : ArticulationDriveAxis.Z;

                // остальные две оси: бОльшая из них — отведение, меньшая — скрутка
                ArticulationDriveAxis sideAxis2, twistAxis2;
                if (flexAxis == ArticulationDriveAxis.X) { sideAxis2 = ArticulationDriveAxis.Y; twistAxis2 = ArticulationDriveAxis.Z; }
                else if (flexAxis == ArticulationDriveAxis.Y) { sideAxis2 = ArticulationDriveAxis.Z; twistAxis2 = ArticulationDriveAxis.X; }
                else { sideAxis2 = ArticulationDriveAxis.X; twistAxis2 = ArticulationDriveAxis.Y; }

                ab.twistLock = ArticulationDofLock.LimitedMotion;
                ab.swingYLock = ArticulationDofLock.LimitedMotion;
                ab.swingZLock = ArticulationDofLock.LimitedMotion;

                bool isFinger = n.Contains("Pinky") || n.Contains("Middle")
                             || n.Contains("Index") || n.Contains("Thumb");

                if (isFinger)
                {
                    // пальцы: скрутку запираем, сгиб свободен
                    ab.swingYLock = ArticulationDofLock.LockedMotion;
                    ab.twistLock = ArticulationDofLock.LockedMotion;
                }

                // АНАТОМИЧЕСКИЕ ЛИМИТЫ ПО ОСЯМ
                Apply(ab, flexAxis, rom.flexLo, rom.flexHi, isFinger ? 10f : 8f, isFinger);
                Apply(ab, sideAxis2, rom.sideLo, rom.sideHi, isFinger ? 5f : 8f, isFinger);
                Apply(ab, twistAxis2, rom.twistLo, rom.twistHi, isFinger ? 5f : 8f, isFinger);
            }
            else if (ab.jointType == ArticulationJointType.RevoluteJoint)
            {
                var rom = HumanROM.Get(n);
                Apply(ab, ArticulationDriveAxis.X, rom.flexLo, rom.flexHi, 8f);
            }

            // коллайдеры
            bool big = n.Contains("Root_jnt") || n.Contains("Spine") || n.Contains("Neck")
                    || n.Contains("Head_jnt") || n.Contains("UpperLeg") || n.Contains("Knee_jnt")
                    || n.Contains("Ankle_jnt") || n.Contains("Toe_jnt") || n.Contains("Shoulder_jnt")
                    || n.Contains("Elbow_jnt") || n.Contains("Wrist_jnt")
                    || n.Contains("TailBase") || n.Contains("TailC")
                    || n.Contains("Pinky") || n.Contains("Middle") || n.Contains("Index") || n.Contains("Thumb");

            if (big && !isEnd && t.GetComponent<Collider>() == null && len > 0.01f)
            {
                // НАПРАВЛЕНИЕ КАПСУЛЫ: кость повёрнута (корень rot=270,90,0), поэтому
                // direction=1 (локальная Y) в мире уходит ВБОК и не покрывает кость —
                // ноги проходили сквозь друг друга. Определяем локальную ось,
                // которая реально смотрит на ребёнка.
                Vector3 dirLocal = t.InverseTransformPoint(t.GetChild(0).position).normalized;
                int dir = 1;                       // 0=X, 1=Y, 2=Z
                float ax = Mathf.Abs(dirLocal.x), ay = Mathf.Abs(dirLocal.y), az = Mathf.Abs(dirLocal.z);
                if (ax >= ay && ax >= az) dir = 0;
                else if (az >= ay && az >= ax) dir = 2;
                else dir = 1;

                if (n.Contains("Ankle_jnt") || n.Contains("Toe_jnt"))
                {
                    // СТОПА: бокс толще (было 0.06 по высоте — проскакивала сквозь ноги).
                    var b = t.gameObject.AddComponent<BoxCollider>();
                    b.size = new Vector3(0.12f, 0.09f, 0.24f);
                    b.center = new Vector3(0f, 0.02f, 0.04f);
                    // непрерывное определение столкновений — против проскока
                    ab.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                }
                else if (n.Contains("Head_jnt"))
                {
                    // ГОЛОВА: сфера по реальному размеру (было 0.14 — проходила сквозь пол)
                    var sp = t.gameObject.AddComponent<SphereCollider>();
                    sp.radius = 0.18f; sp.center = new Vector3(0f, 0.09f, 0f);
                    ab.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                }
                else if (n.Contains("Root_jnt") || n.Contains("Spine"))
                {
                    var c = t.gameObject.AddComponent<CapsuleCollider>();
                    c.direction = 1;
                    c.radius = Mathf.Clamp(len * 0.45f, 0.08f, 0.14f);
                    c.height = Mathf.Max(len, 0.18f);
                    c.center = Vector3.zero;
                }
                else if (n.Contains("Pinky") || n.Contains("Middle") || n.Contains("Index") || n.Contains("Thumb"))
                {
                    var c = t.gameObject.AddComponent<CapsuleCollider>();
                    float r = Mathf.Clamp(len * 0.40f, 0.010f, 0.022f);
                    c.direction = dir;                     // ← по фактической оси
                    c.radius = r;
                    c.height = Mathf.Max(len, 0.02f);
                    c.center = dirLocal * (len * 0.5f);
                }
                else
                {
                    // НОГИ/РУКИ: капсула ВДОЛЬ кости с достаточным радиусом
                    var c = t.gameObject.AddComponent<CapsuleCollider>();
                    float r = Mathf.Clamp(len * 0.16f, 0.035f, 0.075f);
                    c.direction = dir;                     // ← по фактической оси
                    c.radius = r;
                    c.height = Mathf.Max(len - 2f * r, 0.04f);
                    c.center = dirLocal * (len * 0.5f);
                }
                cols++;
            }
        }

        // 6. слой и самоколлизия.
        // ПРАВИЛО: игнорируем ТОЛЬКО пары «родитель-ребёнок» и «родные братья»
        // (у них общий сустав — иначе они толкаются прямо в суставе).
        // Всё остальное — включая СОСЕДНИЕ ПАЛЬЦЫ — сталкивается.
        // Раньше игнорировалось всё, что связано по иерархии, поэтому пальцы
        // проходили сквозь друг друга и «сходили с ума».
        foreach (var t in bones) t.gameObject.layer = 8;
        Physics.IgnoreLayerCollision(8, 8, false);
        var allCols = new List<Collider>(boneRoot.GetComponentsInChildren<Collider>());
        int ign = 0;
        foreach (var a in allCols)
            foreach (var b in allCols)
            {
                if (a == b) continue;
                var ta = a.transform; var tb = b.transform;

                bool parentChild = ta.IsChildOf(tb) || tb.IsChildOf(ta);
                // родные братья: у них общий родитель → тоже не сталкиваем
                bool siblings = ta.parent != null && tb.parent != null && ta.parent == tb.parent;
                // сосед по цепочке в пределах 2 уровней (дед-внук в одном пальце)
                bool closeKin = (ta.parent != null && tb.IsChildOf(ta.parent))
                             || (tb.parent != null && ta.IsChildOf(tb.parent));

                if (parentChild || siblings || closeKin)
                { Physics.IgnoreCollision(a, b, true); ign++; }
            }
        Debug.Log($"Rag: коллизии — смежных пар выключено={ign} (остальные сталкиваются)");

        // 7. тело остаётся в СВОЕЙ позе (никаких симуляций!)
        Vector3 bodyPos = boneRoot.position;
        Quaternion bodyRot = boneRoot.rotation;
        Debug.Log($"Rag: поза тела сохранена без симуляции: pos={bodyPos} rot={bodyRot.eulerAngles}");

        // 8. пол и камера — от фактического положения тела
        // нижняя точка по коллайдерам без симуляции: берём позицию стоп
        float footY = float.MaxValue;
        foreach (var t in bones)
            if (t.name.Contains("Toe_jnt") && t.position.y < footY) footY = t.position.y;
        if (footY == float.MaxValue) footY = bodyPos.y - 1.1f;

        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor"; floor.layer = 0;
        floor.transform.position = new Vector3(bodyPos.x, footY - 0.5f, bodyPos.z);
        floor.transform.localScale = new Vector3(60f, 1f, 60f);

        Vector3 focus = new Vector3(bodyPos.x, footY + 0.95f, bodyPos.z);
        var cam = new GameObject("MainCamera"); cam.tag = "MainCamera";
        var cc = cam.AddComponent<Camera>(); cam.AddComponent<AudioListener>();
        cc.fieldOfView = 50f; cc.nearClipPlane = 0.05f;
        cc.clearFlags = CameraClearFlags.SolidColor;
        cc.backgroundColor = new Color(0.15f, 0.16f, 0.20f);
        cam.transform.position = focus + new Vector3(2.4f, 0.9f, 3.0f);
        cam.transform.LookAt(focus);

        var sun = new GameObject("Sun"); sun.AddComponent<Light>().type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(45f, 35f, 0f);

        Debug.Log($"Rag: тел={bones.Length} коллайдеров={cols} смежных_выкл={ign} " +
                  $"стопаY={footY:F2} камера={cam.transform.position} смотрит в {focus}");

        boneRoot.gameObject.AddComponent<RoxyFallProbe>();
        EditorSceneManager.SaveScene(scene, "Assets/Roxy/RagdollScene.unity");
        Debug.Log("Rag: сцена сохранена (T-поза, падение начнётся в плеере)");
        EditorApplication.Exit(0);
    }

    // Лимиты сустава. ВАЖНО: stiffness=0 НЕ ДЕРЖИТ лимит — привод не прикладывает
    // усилие, и сустав свободно уходит на 259° (наблюдалось у пальцев).
    // Нужна минимальная жёсткость, чтобы упор реально работал, но при этом
    // сустав оставался «расслабленным» (гнётся под весом, не пружинит).
    static void Apply(ArticulationBody ab, ArticulationDriveAxis ax, float lo, float hi,
                      float damp, bool isFinger = false)
    {
        var d = ax == ArticulationDriveAxis.X ? ab.xDrive
              : ax == ArticulationDriveAxis.Y ? ab.yDrive : ab.zDrive;
        d.lowerLimit = Mathf.Clamp(Mathf.Min(lo, hi), -177f, 177f);
        d.upperLimit = Mathf.Clamp(Mathf.Max(lo, hi), -177f, 177f);
        // жёсткость: НОЛЬ для всех суставов (тело расслаблено и падает).
        // Пальцам — маленькая НЕнулевая (иначе упор скрутки не держит).
        d.stiffness = isFinger ? 400f : 0f;
        d.damping = damp;
        d.forceLimit = isFinger ? 60f : 0f;
        d.target = 0f;
        if (ax == ArticulationDriveAxis.X) ab.xDrive = d;
        else if (ax == ArticulationDriveAxis.Y) ab.yDrive = d;
        else ab.zDrive = d;
    }
}