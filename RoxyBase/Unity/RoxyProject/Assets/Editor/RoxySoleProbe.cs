using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЧЕМУ СТОЙКА НЕ ДЕРЖИТСЯ: ФОРМА ОПОРЫ (сфера vs плита подошвы).
///
/// ЗАМЕР (pd_bound): ни одна комбинация PD-усилений не держит стойку дольше
/// 1.2 с, и даже сила мышц x8 не помогает. Это говорит о ГЕОМЕТРИИ ОПОРЫ, а
/// не о силе или управлении.
///
/// ГИПОТЕЗА (биомеханика): у человека стопа — ПЛИТА 26 см, центр давления
/// может ходить от пятки до носка, и лодыжка управляет этим рычагом
/// (ankle strategy). У нас стопа набрана сферами: контакт — точка, центра
/// давления нет, рычаг «пятка-носок» отсутствует. Поэтому любой наклон тела
/// превращается в опрокидывание вокруг точки контакта.
///
/// ЭКСПЕРИМЕНТ (в редакторе, сцена не сохраняется):
///   1) печатаем, из чего сейчас состоят коллайдеры стоп;
///   2) временно добавляем под каждой стопой плоскую плиту-подошву
///      (BoxCollider 0.09 x 0.02 x 0.24 под костью стопы);
///   3) повторяем тот же опыт PD и тонус.
/// Если с плитой PD держит 15 с — причина найдена, и решение ясно.
/// </summary>
public static class RoxySoleProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\sole_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static readonly System.Collections.Generic.List<BoxCollider> _addedColliders = new System.Collections.Generic.List<BoxCollider>();
    static readonly System.Collections.Generic.List<Collider> _disabledColliders = new System.Collections.Generic.List<Collider>();
    static void L(string s) { R.AppendLine(s); Debug.Log("[SOLE] " + s); }

    [MenuItem("Roxy/Стопа: сфера или плита")]
    public static void Run()
    {
        R.Clear();
        L($"# ОПОРА СТОП: СФЕРА ИЛИ ПЛИТА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        // ДИАГНОСТИКА: печатаем, что именно у стопы (bounds, позиция кости),
        // чтобы плита вставала правильно, а не внутрь пола.
        L("");
        foreach (var f in new[] { lf, rf })
        {
            if (f == null) { L("стопа: кость не найдена"); continue; }
            L($"{f.name}: pos y={f.position.y:F3}; коллайдеров {f.GetComponents<Collider>().Length}");
            foreach (var c in f.GetComponents<Collider>())
                L($"   {c.GetType().Name}: bounds y [{c.bounds.min.y:F3}, {c.bounds.max.y:F3}], x [{c.bounds.min.x:F3},{c.bounds.max.x:F3}], z [{c.bounds.min.z:F3},{c.bounds.max.z:F3}]");
        }

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        mus.StanceAbduction = 20f;


        // 1) что сейчас в коллайдерах стоп
        int spheres = 0, capsules = 0, boxes = 0, other = 0;
        float minY = float.MaxValue, maxY = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (var f in new[] { lf, rf })
        {
            if (f == null) continue;
            foreach (var c in f.GetComponents<Collider>())
            {
                if (c is SphereCollider sc) { spheres++; }
                else if (c is CapsuleCollider) capsules++;
                else if (c is BoxCollider) boxes++;
                else other++;
            }
        }
        L($"КОЛЛАЙДЕРЫ СТОП (Left/Right Foot): сфер {spheres}, капсул {capsules}, " +
          $"коробок {boxes}, прочих {other}");

        // ОПОРA СТОПЫ НА САМОМ ДЕЛЕ: 15 сфер радиусом 3 см, т.е. подошва ~21x21 см.
        // Это НЕ точка — площадь опоры есть. Значит дело не в форме стопы.
        // Тогда главный подозреваемый — УГЛЫ ПОКОЯ СУСТАВОВ: если в исходной
        // позе сустав стоит далеко от target=0, тонус его ТЯНЕТ и валит тело.
        L("");
        L("--- ПОЗА ПОКОЯ vs ЦЕЛЬ 0 (перекос суставов) ---");
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        foreach (var jn in RoxyStanceAgent.AllJoints)
        {
            var tr = Find(root, jn);
            if (tr == null) continue;
            var j = tr.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            // угол между текущей позой кости и её позой при target=0
            // (target=0 == identity относительно connectedBody)
            Quaternion local = j.connectedBody != null
                ? Quaternion.Inverse(j.connectedBody.rotation) * tr.rotation
                : tr.localRotation;
            float ang = Quaternion.Angle(local, Quaternion.identity);
            Vector3 axis = j.axis.normalized;
            Vector3 d = local * Vector3.up - Vector3.up;
            L($"  {jn,-12}: угол от нуля {ang,5:F1}°  (ось привода {axis.x:F2},{axis.y:F2},{axis.z:F2})");
        }

        // ТРЕНИЕ И КАЧЕНИЕ. Сфера стопы при нулевом трении КАТИТСЯ, а не
        // упирается: момент лодыжки тогда не передаётся на пол, и равновесие
        // невозможно в принципе. У человека контакт плоский и с трением.
        var mat = new System.Collections.Generic.HashSet<string>();
        foreach (var f in new[] { lf, rf })
        {
            if (f == null) continue;
            foreach (var c in f.GetComponents<Collider>())
            {
                var m = c.sharedMaterial;
                if (m == null) mat.Add("(нет материала -> дефолт Unity)");
                else mat.Add($"{m.name}: static={m.staticFriction:F2} dynamic={m.dynamicFriction:F2} bounce={m.bounciness:F2}");
            }
        }
        foreach (var s in mat) L($"  материал стоп: {s}");

        // пол
        var ground = GameObject.Find("Ground");
        L(ground != null ? $"  пол найден: {ground.name}" : "  пол по имени Ground не найден");
        if (ground != null)
        {
            foreach (var c in ground.GetComponents<Collider>())
            {
                var m = c.sharedMaterial;
                L($"  материал пола: {(m == null ? "(нет)" : $"{m.name}: static={m.staticFriction:F2} dynamic={m.dynamicFriction:F2}")}");
            }
        }

        // 2) исходный опыт: тонус / PD без плиты
        L("");
        L("--- БЕЗ ПЛИТЫ ---");
        L($"  тонус: {StandDummy(root, rig, mus, bal, lf, rf, false)}");
        bal.kp = 180; bal.kd = 45; bal.tiltGain = 220;
        L($"  PD   : {StandDummy(root, rig, mus, bal, lf, rf, true)}");

        // 3) временные плиты подошвы
        var soles = new System.Collections.Generic.List<GameObject>();
        foreach (var f in new[] { lf, rf })
        {
            if (f == null) continue;
            // ПЛИТА СТАВИТСЯ ТОЧНО ПО НИЖНЕЙ ТОЧКЕ СТОПЫ, иначе она
            // пересекается с полом и её выталкивает (замер: падение 0.17 с).
            var bounds = new Bounds(f.position, Vector3.zero);
            bool has = false;
            foreach (var c in f.GetComponents<Collider>())
            {
                if (c == null || !c.enabled) continue;
                if (!has) { bounds = c.bounds; has = true; }
                else bounds.Encapsulate(c.bounds);
            }
            if (!has) continue;
            // ПЛИТА НА ТЕЛЕ СТОПЫ + СФЕРЫ ПОГАШЕНЫ (иначе плита пересекается
            // со сферами и с полом, тело выбрасывает вверх — замер 0.08 с).
            // Это и есть честная проверка гипотезы: стопа как ПЛОСКАЯ ПОДОШВА.
            foreach (var c in f.GetComponents<Collider>())
            {
                if (c == null || !c.enabled) continue;
                c.enabled = false;
                _disabledColliders.Add(c);
            }
            var bc = f.gameObject.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.09f, 0.024f, 0.26f);
            Vector3 localBottom = f.InverseTransformPoint(
                new Vector3(bounds.center.x, bounds.min.y + 0.012f, bounds.center.z));
            bc.center = localBottom;
            _addedColliders.Add(bc);
        }
        Physics.SyncTransforms();
        L("");
        L("--- С ПЛИТОЙ ПОДОШВЫ (временно, сцена не сохраняется) ---");
        L($"  тонус: {StandDummy(root, rig, mus, bal, lf, rf, false)}");
        L($"  PD   : {StandDummy(root, rig, mus, bal, lf, rf, true)}");

        foreach (var bc in _addedColliders) if (bc != null) UnityEngine.Object.DestroyImmediate(bc);
        _addedColliders.Clear();
        foreach (var c in _disabledColliders) if (c != null) c.enabled = true;
        _disabledColliders.Clear();

        // ---- гипотеза «катится»: плита + трение 0.9 ----
        L("");
        L("--- ПЛИТА + ТРЕНИЕ 0.9 ---");
        var fm = new PhysicsMaterial("SoleProbeFriction")
        {
            staticFriction = 0.9f, dynamicFriction = 0.9f, bounciness = 0f
        };
        var soles2 = new System.Collections.Generic.List<GameObject>();
        var oldMats = new System.Collections.Generic.List<Collider>();
        var oldMatRefs = new System.Collections.Generic.List<PhysicsMaterial>();
        foreach (var f in new[] { lf, rf })
        {
            if (f == null) continue;
            foreach (var c in f.GetComponents<Collider>())
            {
                oldMats.Add(c); oldMatRefs.Add(c.sharedMaterial); c.sharedMaterial = fm;
            }
            var bounds = new Bounds(f.position, Vector3.zero);
            bool has = false;
            foreach (var c in f.GetComponents<Collider>())
            {
                if (c == null || !c.enabled) continue;
                if (!has) { bounds = c.bounds; has = true; }
                else bounds.Encapsulate(c.bounds);
            }
            if (!has) continue;
            var go = new GameObject("SoleProbe2_" + f.name);
            go.transform.position = new Vector3(bounds.center.x, bounds.min.y + 0.012f, bounds.center.z);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.09f, 0.024f, 0.26f);
            bc.sharedMaterial = fm;
            soles2.Add(go);
        }
        Physics.SyncTransforms();
        L($"  тонус: {StandDummy(root, rig, mus, bal, lf, rf, false)}");
        L($"  PD   : {StandDummy(root, rig, mus, bal, lf, rf, true)}");

        foreach (var g in soles2) UnityEngine.Object.DestroyImmediate(g);
        for (int i = 0; i < oldMats.Count; i++) oldMats[i].sharedMaterial = oldMatRefs[i];

        // HOLD_WEIGHT_SWEEP: сколько силы нужно ногам, чтобы ДЕРЖАТЬ ВЕС.
        // ЗАМЕР (phase4): падение на 2.5-4.5 с при наклоне всего 6-8° —
        // это проседание, а не опрокидывание. Значит при человеческих силах
        // ноги не держат 105 кг. Перебираем силу коленей и смотрим, где
        // проседание прекращается.
        // FACING + ЦМ: куда смотрит персонаж и где ЦМ относительно носка/пятки.
        // Прошлый вывод «ЦМ на 0.6 см впереди» сравнивал с центром стоп, но не
        // смотрел, куда направлены НОСКИ. Если носки в -Z, то «вперёд» — это -Z.
        L("");
        L("--- FACING: где носки относительно стоп ---");
        var toeL = Find(root, "Left Toe"); var toeR = Find(root, "Right Toe");
        L($"  Left Foot z={lf.position.z:F3}, Left Toe z={(toeL != null ? toeL.position.z : 0f):F3} " +
          $"-> носок в {(toeL != null && toeL.position.z < lf.position.z ? "-Z" : "+Z")}");
        var hipsT = Find(root, "Hips");
        L($"  Left Knee z={Find(root, "Left Knee").position.z:F3}; Hips z={(hipsT != null ? hipsT.position.z : 0f):F3}");
        if (bal != null)
        {
            bal.Step(0.0167f);
            Vector3 com = bal.com, sup = bal.supportCenter;
            float fwdSign = (toeL != null && toeL.position.z < lf.position.z) ? -1f : 1f;
            L($"  ЦМ z={com.z:F3}, опора z={sup.z:F3}, смещение к НОСКУ = " +
              $"{(com.z - sup.z) * fwdSign * 100f:F1} см (человек: +5 см к носку)");
        }

        L("");
        L("--- HOLD_WEIGHT_SWEEP: сила коленей vs проседание ---");
        foreach (float kmul in new[] { 1f, 2f, 4f, 8f })
        {
            rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
            Physics.SyncTransforms();
            bal.SetStanceWidth(0.25f);
            foreach (var rb in rig.bodies)
                if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            foreach (var m in mus.All)
            {
                if (m.group != "knee" && m.group != "hip") continue;
                var j = m.joint; if (j == null) continue;
                var d = j.slerpDrive;
                d.maximumForce *= kmul; d.positionSpring *= kmul;
                j.slerpDrive = d;
            }
            foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
            foreach (var m in mus.All) { var j = m.joint; if (j == null) continue;
                j.rotationDriveMode = RotationDriveMode.Slerp;
                var d = j.slerpDrive; if (!j.name.Contains("x")) { }
            }
            // тонус: прямой вызов (SetActivation перезаписывает spring/force по group)
            foreach (var m in mus.All)
            {
                if (m.group != "knee" && m.group != "hip") continue;
                var j = m.joint; if (j == null) continue;
                var d = j.slerpDrive;
                d.maximumForce *= kmul; d.positionSpring *= kmul;
                j.slerpDrive = d;
            }
            float hmax = 0f, hmin = 9f, tt = 0f, dtk = 1f / 60f;
            for (int i = 0; i < 300; i++)
            {
                Physics.Simulate(dtk);
                Physics.SyncTransforms();
                tt += dtk;
                float hy = 0f; var htr = Find(root, "Hips"); if (htr != null) hy = htr.position.y;
                hmax = Mathf.Max(hmax, hy); hmin = Mathf.Min(hmin, hy);
            }
            L($"  knee/hip x{kmul:F0}: таз min {hmin:F3} max {hmax:F3} (стойка 0.865)");
        }
        L("");
        L("замечание: плита стоит по нижней точке стопы (не под землёй), сфера стопы");

        L("");
        L("ЧТО ЭТО ЗНАЧИТ: если с плитой стойка держится — причина в форме стопы");
        L("(сфера = точка контакта, нет рычага пятка-носок), и менять надо коллайдер стопы.");

        Finish();
    }

    static string StandDummy(GameObject root, RagdollRig rig, RoxyMuscles mus, RoxyBalance bal,
                             Transform lf, Transform rf, bool pd)
    {
        var hips = Find(root, "Hips");
        var chest = Find(root, "Chest");

        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.25f);
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
        bal.enabledBalance = pd;

        float t = 0f, dt = 1f / 60f, maxTilt = 0f;
        float y0 = hips != null ? hips.position.y : 0f;
        bool fell = false;
        for (int i = 0; i < 900; i++)
        {
            if (pd) bal.Step(dt);
            Physics.Simulate(dt);
            Physics.SyncTransforms();
            t += dt;
            float tilt = 0f;
            if (hips != null && chest != null)
            {
                Vector3 up = (chest.position - hips.position).normalized;
                tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
            }
            if (tilt > maxTilt) maxTilt = tilt;
            float hy = hips != null ? hips.position.y : 0f;
            if (hy < y0 - 0.3f || tilt > 40f) { fell = true; break; }
        }
        return fell
            ? $"ПАЛА на {t:F2} с, макс. наклон {maxTilt:F1}°, таз {(hips != null ? hips.position.y : 0f):F3}"
            : $"ПРОСТОЯЛА 15 с, макс. наклон {maxTilt:F1}°";
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
