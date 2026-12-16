using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ВОЗМОЖНА ЛИ СТОЙКА ФИЗИЧЕСКИ — проверка штатным PD-балансом.
///
/// ЗАЧЕМ. Kill-критерий сработал: политика на честной физике не живёт дольше
/// 1.5-2 с. Это может быть (а) проблема обучения, (б) проблема физики/мышц.
/// Чтобы различить, включаем готовый скриптовый регулятор RoxyBalance
/// (он в проекте с самого начала и когда-то держал стойку) и смотрим:
///   • если он держит 15 с на НОВЫХ мышцах — физика в порядке, виновато
///     обучение (награда/наблюдения/исследование);
///   • если не держит — виноваты мышцы/геометрия, и никакой PPO не поможет.
///
/// Важно: это ТОЛЬКО диагностика, в обучении скрипт не используется.
/// </summary>
public static class RoxyPdBoundProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\pd_bound.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[PD] " + s); }

    [MenuItem("Roxy/Стойка: возможна ли физически (PD)")]
    public static void Run()
    {
        R.Clear();
        L($"# ВОЗМОЖНА ЛИ СТОЙКА ФИЗИЧЕСКИ (PD)  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        mus.StanceAbduction = 20f;

        var hips = Find(root, "Hips");
        var chest = Find(root, "Chest");

        float totalMass = 0f;
        for (int i = 0; i < rig.bodies.Length; i++) if (rig.bodies[i] != null) totalMass += rig.bodies[i].mass;
        L($"МАССА ВСЕГО ТЕЛА: {totalMass:F1} кг (у человека 80); тел {rig.bodies.Length}");
        L($"мышцы: hip {RoxyMuscles.ForceFor("hip")} knee {RoxyMuscles.ForceFor("knee")} " +
          $"ankle {RoxyMuscles.ForceFor("ankle")} торс {RoxyMuscles.ForceFor("torso")}");
        L($"на кг массы: hip {RoxyMuscles.ForceFor("hip") / totalMass:F2} knee {RoxyMuscles.ForceFor("knee") / totalMass:F2} " +
          $"ankle {RoxyMuscles.ForceFor("ankle") / totalMass:F2} (человек: hip ~3, knee ~2.5, ankle ~1.5)");
        L($"PD: kp={bal.kp} kd={bal.kd} tiltGain={bal.tiltGain} " +
          $"maxAnkle={bal.maxAnkleDeg} maxHip={bal.maxHipDeg}");
        L("");

        // ---- РЕШАЮЩАЯ ПРОВЕРКА: что если колени и корпус держать МАКСИМУМОМ ----
        // PD в RoxyBalance управляет только бёдрами и лодыжками. Колени
        // остаются на тонусе (0.7*300=210 Н·м). Если с максимальной силой
        // коленей и всего тела стойка держится — дело в силе/распределении;
        // если нет — дело в управлении (PD не тот регулятор).
        L("");
        L("--- МАКСИМАЛЬНАЯ СИЛА ВСЕМ МЫШЦАМ (act=1) ---");
        float savedAssist = 0f;
        RunCaseMax(root, rig, mus, bal, hips, chest, true);
        RunCaseMax(root, rig, mus, bal, hips, chest, false);

        // ---- ГЛАВНАЯ ПРОВЕРКА: ЦМ ВНУТРИ ОПОРЫ? ОПОРА ЕСТЬ? ----
        // Если площадь опоры крошечная (сферы!!), то никакое управление не
        // поможет: ЦМ выходит за контакт и тело опрокидывается.
        L("");
        L("--- ОПОРА: ПОЛ И КОНТАКТЫ ---");
        InspectGround(root);

        // ---- ПЕРЕБОР УСИЛЕНИЙ PD: держит ли стойку ХОТЬ КАКОЙ-ТО регулятор ----
        // ЗАМЕР: штатный PD (kp=180) настроен под старые жёсткости (spring 60000).
        // С мягкими человеческими мышцами он может просто дестабилизировать.
        // Поэтому перебираем усиления и ищем, есть ли рабочая комбинация:
        // если есть — стойка физически возможна, и дело в управлении.
        float bestT = 0f; string bestCfg = "нет";
        foreach (float kp in new[] { 50f, 180f, 500f })
            foreach (float kd in new[] { 10f, 45f, 120f })
                foreach (float tg in new[] { 100f, 220f, 500f })
                {
                    bal.kp = kp; bal.kd = kd; bal.tiltGain = tg;
                    float tt = RunCase(root, rig, mus, bal, hips, chest, true, 1f,
                        $"kp={kp:F0} kd={kd:F0} tilt={tg:F0}", false);
                    if (tt > bestT) { bestT = tt; bestCfg = $"kp={kp:F0} kd={kd:F0} tilt={tg:F0}"; }
                }
        L("");
        L($"ЛУЧШАЯ КОМБИНАЦИЯ: {bestCfg} -> {bestT:F2} с");

        // ---- ПРОВЕРКА ЗНАКА: PD валил БЫСТРЕЕ тонуса (0.93 против 1.50) ----
        // Это признак того, что регулятор тянет НЕ в ту сторону (знак ошибки).
        // Инвертируем все три усиления и смотрим, появятся ли комбинации,
        // которые держат стойку.
        L("");
        L("--- ИНВЕРСИЯ ЗНАКА PD ---");
        float bestInvT = 0f; string bestInvCfg = "нет";
        foreach (float kp in new[] { -50f, -180f, -500f })
            foreach (float kd in new[] { -10f, -45f, -120f })
                foreach (float tg in new[] { -100f, -220f, -500f })
                {
                    bal.kp = kp; bal.kd = kd; bal.tiltGain = tg;
                    float tt = RunCase(root, rig, mus, bal, hips, chest, true, 1f,
                        $"kp={kp:F0} kd={kd:F0} tilt={tg:F0}", false);
                    if (tt > bestInvT) { bestInvT = tt; bestInvCfg = $"kp={kp:F0} kd={kd:F0} tilt={tg:F0}"; }
                }
        L($"ЛУЧШАЯ С ИНВЕРСИЕЙ: {bestInvCfg} -> {bestInvT:F2} с");
        L($"БЕЗ УПРАВЛЕНИЯ (тонус): 1.50 с (из опыта выше)");
        if (bestInvT > 5f) L("ВЫВОД: знак PD был неверным — стойка ЩИЕМА в принципе и регулятор надо чинить.");
        else L($"ВЫВОД: инверсия не помогла ({bestInvT:F2} с) — дело не только в знаке.");

        L("");
        L("ВЕРДИКТ:");
        L("  если PD держит 15 с -> физика и мышцы годны, проблема в обучении;");
        L("  если PD не держит -> виноваты мышцы/геометрия.");

        Finish();
    }

    static float RunCase(GameObject root, RagdollRig rig, RoxyMuscles mus, RoxyBalance bal,
                        Transform hips, Transform chest, bool pd, float forceScale, string label, bool verbose = true)
    {
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.25f);
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);

        // масштабируем приводы, если задано
        if (forceScale != 1f)
            foreach (var m in mus.All)
            {
                var j = m.joint;
                if (j == null) continue;
                var d = j.slerpDrive;
                d.positionSpring *= forceScale;
                d.positionDamper *= forceScale;
                d.maximumForce *= forceScale;
                j.slerpDrive = d;
            }

        bal.enabledBalance = pd;

        float t = 0f, dt = 1f / 60f, maxTilt = 0f, y0 = hips != null ? hips.position.y : 0f;
        bool fell = false;
        float fallT = 0f;

        for (int i = 0; i < 900; i++)   // 15 секунд
        {
            // как агент: цели из PD-регулятора (он внутри сам ставит углы)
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
            if (hy < y0 - 0.3f || tilt > 40f)
            {
                fell = true; fallT = t; break;
            }
        }

        if (verbose || !fell) L($"{label}: {(fell ? $"ПАЛА на {fallT:F2} с" : "ПРОСТОЯЛА 15 с")}, " +
          $"макс. наклон {maxTilt:F1}°, таз {(hips != null ? hips.position.y : 0f):F3}");
        return fell ? fallT : 15f;
    }

    static void RunCaseMax(GameObject root, RagdollRig rig, RoxyMuscles mus, RoxyBalance bal,
                           Transform hips, Transform chest, bool pd)
    {
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.25f);
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        // МАКСИМАЛЬНАЯ активация всем мышцам (act = tone + 1*0.6 -> берём 1.0)
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 1f);
        // и всем остальным (руки/торс/голова) — чтобы не болтались
        foreach (var m in mus.All) { var j = m.joint; if (j == null) continue;
            j.rotationDriveMode = RotationDriveMode.Slerp;
            var d = j.slerpDrive; d.maximumForce = RoxyMuscles.ForceFor(m.group); j.slerpDrive = d;
        }

        bal.enabledBalance = pd;
        float t = 0f, dt = 1f / 60f, maxTilt = 0f, y0 = hips != null ? hips.position.y : 0f;
        bool fell = false, fellH = false;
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
            if (tilt > 40f && !fell) { fell = true; fellH = false; break; }
            if (hy < y0 - 0.3f && !fell) { fell = true; fellH = true; break; }
        }
        L($"{(pd ? "MAX PD  " : "MAX тонус")}: {(fell ? $"ПАЛА на {t:F2} с ({(fellH ? "просела по высоте" : "наклон >40°")})" : "ПРОСТОЯЛА 15 с")}, " +
          $"макс. наклон {maxTilt:F1}°, таз {(hips != null ? hips.position.y : 0f):F3}");
    }

    static void InspectGround(GameObject root)
    {
        // ПОЛ ИЩЕМ ПО ВСЕЙ СЦЕНЕ (он не внутри ROXY_MASTER).
        // ЗАМЕР: у пола bounds могли быть не там, где мы думаем — если пол
        // не бесконечный или шероховатость/трение другие, стойка невозможна.
        Collider best = null; float bestTop = 999f;
        foreach (var c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c == null || c.transform.IsChildOf(root.transform)) continue;
            float span = c.bounds.max.x - c.bounds.min.x;
            if (span < 1f) continue;                     // не пол
            if (c.bounds.max.y < bestTop && c.bounds.max.y < 0.5f)
            { best = c; bestTop = c.bounds.max.y; }
        }
        L($"  ПОЛ: {(best != null ? best.name + " (" + best.GetType().Name + ")" : "НЕ НАЙДЕН")}");
        if (best != null)
        {
            var m = best.sharedMaterial;
            L($"    bounds: x [{best.bounds.min.x:F2},{best.bounds.max.x:F2}] " +
              $"y [{best.bounds.min.y:F3},{best.bounds.max.y:F3}] " +
              $"z [{best.bounds.min.z:F2},{best.bounds.max.z:F2}]");
            L($"    материал: {(m == null ? "(нет)" : $"{m.name}: static={m.staticFriction:F2} dynamic={m.dynamicFriction:F2}")}");
            var rb = best.attachedRigidbody;
            L($"    rigidbody: {(rb == null ? "нет (статичный)" : rb.isKinematic + " kinematic")}");
        }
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
