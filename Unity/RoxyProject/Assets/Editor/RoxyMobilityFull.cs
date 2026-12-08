using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОЛНАЯ ДИАГНОСТИКА MOBILITY ВСЕХ СУСТАВОВ.
///
/// НИЧЕГО НЕ МЕНЯЕТ. Только замер и лог.
///   • инвентаризация: мышца есть/нет, тип joint, мировые оси, лимиты, drive, maxForce
///   • проба: для каждого сустава С МЫШЦЕЙ поворот ±25° вокруг каждой оси,
///     достигнутый угол + смещение конечности в мировых координатах
///   • для локтей/коленей дополнительно −90° и +52°
///   • флаги-блокеры
///   • сводка
///
/// УСЛОВИЯ ЗАМЕРА (чтобы не повторять прошлые баги):
///   • rig.SetFrozen(false) — иначе все тела kinematic и дают 0.0°
///   • mus.RestoreAll() перед чтением drive — иначе spring=0 у всех
///   • таз кинематический — тело не падает, конечность свободна
///   • гравитация ВКЛЮЧЕНА — иначе слабые мышцы «дотягивают» без нагрузки
///   • перед каждым тестом: ResetPose + RelaxAll + обнуление скоростей + 0.5 с покоя
///
/// ВЫХОД:
///   C:/SAIRON/Roxy/Docs/mobility_full.log   — читаемый лог
///   C:/SAIRON/Roxy/Docs/mobility_full.csv   — таблица (разделитель ;)
/// </summary>
public static class RoxyMobilityFull
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/mobility_full.log";
    const string OutCsv = "C:/SAIRON/Roxy/Docs/mobility_full.csv";

    static readonly StringBuilder R = new StringBuilder();
    static readonly StringBuilder CSV = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const float PROBE = 25f;
    const int SETTLE = 30;     // 0.5 с покоя перед замером
    const int DRIVE = 90;      // 1.5 с на отработку цели

    // Для сводки: смещение вперёд/назад по суставам парных конечностей
    static readonly Dictionary<string, (float fwd, float back)> Extremes =
        new Dictionary<string, (float, float)>();

    static readonly List<string> Blockers = new List<string>();

    struct JInfo
    {
        public Transform bone;
        public ConfigurableJoint cj;
        public Joint anyJoint;
        public string type;
        public bool hasMuscle;
        public string group;
        public Vector3 wPrimary, wSecondary, wTertiary;
        public Vector3 lPrimary, lSecondary, lTertiary;
        public string limPrimary, limSecondary, limTertiary;
        public string motionPrimary, motionSecondary, motionTertiary;
        public float maxForce;
        public string driveMode;
    }

    [MenuItem("Roxy/ПОЛНАЯ диагностика mobility")]
    public static void Run()
    {
        R.Clear(); CSV.Clear(); Blockers.Clear(); Extremes.Clear();

        Line($"# ПОЛНАЯ ДИАГНОСТИКА MOBILITY  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("Режим: ТОЛЬКО ЗАМЕР. Ничего не меняется.");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("НЕТ ROXY_MASTER"); Finish(); return; }
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        // отключить сторонние драйверы, чтобы не мешали
        foreach (var d in UnityEngine.Object.FindObjectsByType<RoxyDriver>(FindObjectsSortMode.None))
            d.enabled = false;

        rig.SetFrozen(false);
        mus.RestoreAll();
        Physics.SyncTransforms();

        // таз держим: тело не падает, конечности свободны
        var pelvisRb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        if (pelvisRb != null) pelvisRb.isKinematic = true;

        // ---------- ЧАСТЬ 1: ИНВЕНТАРИЗАЦИЯ ----------
        var infos = Inventory(rig, mus);

        // ---------- ЧАСТЬ 2: ПРОБА ----------
        Probe(rig, mus, infos);

        // ---------- ЧАСТЬ 3+4: БЛОКЕРЫ И СВОДКА ----------
        Summary(infos);

        Finish();
    }

    // =====================================================================
    static List<JInfo> Inventory(RagdollRig rig, RoxyMuscles mus)
    {
        Line("================ ЧАСТЬ 1: ИНВЕНТАРИЗАЦИЯ ================");
        Line("");

        // имена, которые мышца знает
        var known = new HashSet<string>();
        foreach (var m in mus.All) if (m.bone != null) known.Add(m.bone);

        Line($"мышц в RoxyMuscles: {mus.Count}");
        Line($"костей в скелете: {rig.bones.Length}");
        Line("");

        CSV.AppendLine("Сустав;Мышца;Ось;Достигнуто +25 (%);Смещение +25 (см);" +
                       "Достигнуто -25 (%);Смещение -25 (см);Лимиты;maxForce");

        var list = new List<JInfo>();
        var seen = new HashSet<string>();

        foreach (var b in rig.bones)
        {
            if (b == null) continue;
            if (!seen.Add(b.name)) continue;

            var cj = b.GetComponent<ConfigurableJoint>();
            var any = b.GetComponent<Joint>();
            if (any == null) continue;   // не сустав

            var info = new JInfo
            {
                bone = b,
                cj = cj,
                anyJoint = any,
                type = any.GetType().Name,
                hasMuscle = known.Contains(b.name),
                group = RoxyMuscles.GroupOf(b.name) ?? "—",
            };

            if (cj != null)
            {
                info.lPrimary = cj.axis.normalized;
                info.lSecondary = cj.secondaryAxis.normalized;
                info.lTertiary = Vector3.Cross(info.lPrimary, info.lSecondary).normalized;

                info.wPrimary = b.TransformDirection(info.lPrimary);
                info.wSecondary = b.TransformDirection(info.lSecondary);
                info.wTertiary = b.TransformDirection(info.lTertiary);

                info.limPrimary = $"{cj.lowAngularXLimit.limit:F0}..{cj.highAngularXLimit.limit:F0}";
                info.limSecondary = $"±{cj.angularYLimit.limit:F0}";
                info.limTertiary = $"±{cj.angularZLimit.limit:F0}";

                info.motionPrimary = cj.angularXMotion.ToString();
                info.motionSecondary = cj.angularYMotion.ToString();
                info.motionTertiary = cj.angularZMotion.ToString();

                info.maxForce = cj.slerpDrive.maximumForce;
                info.driveMode = cj.rotationDriveMode.ToString();
            }

            list.Add(info);
        }

        // --- читаемый вывод инвентаризации ---
        Line($"{"сустав",-22} | {"мышца",5} | {"тип",-17} | {"primary мир",-24} | {"предел",10} | {"motion",-7} | {"maxF",6}");
        Line("-----------------------|-------|-------------------|--------------------------|------------|---------|-------");

        foreach (var i in list)
        {
            if (i.cj == null)
            {
                Line($"{i.bone.name,-22} | {(i.hasMuscle ? "да" : "НЕТ"),5} | {i.type,-17} | " +
                     $"(нет ConfigurableJoint)");
                continue;
            }
            Line($"{i.bone.name,-22} | {(i.hasMuscle ? "да" : "НЕТ"),5} | {i.type,-17} | " +
                 $"({i.wPrimary.x,6:F2},{i.wPrimary.y,6:F2},{i.wPrimary.z,6:F2}) | " +
                 $"{i.limPrimary,10} | {i.motionPrimary,-7} | {i.maxForce,6:F0}");
        }

        Line("");
        Line("--- ОСИ ПОДРОБНО (только суставы С МЫШЦЕЙ) ---");
        foreach (var i in list)
        {
            if (!i.hasMuscle || i.cj == null) continue;
            Line($"{i.bone.name}  (группа {i.group}, drive {i.driveMode})");
            Line($"    primary   local=({i.lPrimary.x,7:F3},{i.lPrimary.y,7:F3},{i.lPrimary.z,7:F3})  " +
                 $"мир=({i.wPrimary.x,7:F3},{i.wPrimary.y,7:F3},{i.wPrimary.z,7:F3})  " +
                 $"лимит {i.limPrimary}  {i.motionPrimary}");
            Line($"    secondary local=({i.lSecondary.x,7:F3},{i.lSecondary.y,7:F3},{i.lSecondary.z,7:F3})  " +
                 $"мир=({i.wSecondary.x,7:F3},{i.wSecondary.y,7:F3},{i.wSecondary.z,7:F3})  " +
                 $"лимит {i.limSecondary}  {i.motionSecondary}");
            Line($"    tertiary  local=({i.lTertiary.x,7:F3},{i.lTertiary.y,7:F3},{i.lTertiary.z,7:F3})  " +
                 $"мир=({i.wTertiary.x,7:F3},{i.wTertiary.y,7:F3},{i.wTertiary.z,7:F3})  " +
                 $"лимит {i.limTertiary}  {i.motionTertiary}");
            Line($"    drive: spring={i.cj.slerpDrive.positionSpring:F0} " +
                 $"damper={i.cj.slerpDrive.positionDamper:F0} maxForce={i.cj.slerpDrive.maximumForce:F0}");
        }
        Line("");

        // --- блокеры инвентаризации ---
        int noMuscle = 0;
        foreach (var i in list) if (!i.hasMuscle) noMuscle++;
        Line($"ИТОГО суставов: {list.Count}, с мышцей: {list.Count - noMuscle}, без мышцы: {noMuscle}");
        Line("");

        return list;
    }

    // =====================================================================
    static void Probe(RagdollRig rig, RoxyMuscles mus, List<JInfo> infos)
    {
        Line("================ ЧАСТЬ 2: ПРОБА MOBILITY ================");
        Line($"Цель ±{PROBE:F0}°, покой {SETTLE / 60f:F1} с, отработка {DRIVE / 60f:F1} с.");
        Line("Меряем МИРОВЫЕ координаты конечности. Вперёд = +Z, вбок = +X.");
        Line("");

        var results = new Dictionary<string, Dictionary<string, (float pos, float posDisp, float neg, float negDisp)>>
            (StringComparer.Ordinal);

        foreach (var i in infos)
        {
            if (!i.hasMuscle || i.cj == null) continue;

            var eff = Effector(i.bone);
            Line($"=== {i.bone.name} -> {eff.name} (группа {i.group}) ===");

            var perAxis = new Dictionary<string, (float, float, float, float)>(StringComparer.Ordinal);
            results[i.bone.name] = new Dictionary<string, (float, float, float, float)>(StringComparer.Ordinal);

            foreach (var (axisName, axisLocal) in new[] {
                ("primary", i.lPrimary), ("secondary", i.lSecondary), ("tertiary", i.lTertiary) })
            {
                // если ось заблокирована — сразу отмечаем
                var motion = axisName == "primary" ? i.cj.angularXMotion
                           : axisName == "secondary" ? i.cj.angularYMotion
                           : i.cj.angularZMotion;
                if (motion == ConfigurableJointMotion.Locked)
                {
                    Line($"  {axisName,-10}: ОСЬ ЗАБЛОКИРОВАНА (Locked)");
                    CSV.AppendLine($"{i.bone.name};{(i.hasMuscle ? "да" : "нет")};{axisName};" +
                                   $"LOCKED;0;LOCKED;0;{LimFor(i, axisName)};{i.maxForce:F0}");
                    continue;
                }

                var plus = Measure(rig, mus, i, eff, axisLocal, +PROBE);
                var minus = Measure(rig, mus, i, eff, axisLocal, -PROBE);

                float pPct = PROBE > 0.1f ? 100f * plus.angle / PROBE : 0f;
                float mPct = PROBE > 0.1f ? 100f * minus.angle / -PROBE : 0f;

                perAxis[axisName] = (plus.angle, plus.dist, minus.angle, minus.dist);
                results[i.bone.name][axisName] = (plus.angle, plus.dist, minus.angle, minus.dist);

                Line($"  {axisName,-10}: +{PROBE:F0}° -> {plus.angle,7:F1}° ({pPct,4:F0}%) " +
                     $"смещение {plus.dist,5:F1} см  ({plus.dx,6:F1},{plus.dy,6:F1},{plus.dz,6:F1})");
                Line($"  {"",-10}  -{PROBE:F0}° -> {minus.angle,7:F1}° ({mPct,4:F0}%) " +
                     $"смещение {minus.dist,5:F1} см  ({minus.dx,6:F1},{minus.dy,6:F1},{minus.dz,6:F1})");

                CSV.AppendLine($"{i.bone.name};{(i.hasMuscle ? "да" : "нет")};{axisName};" +
                               $"{pPct:F0};{plus.dist:F1};{mPct:F0};{minus.dist:F1};" +
                               $"{LimFor(i, axisName)};{i.maxForce:F0}");

                // запоминаем для сводки вперёд/назад по главной оси
                if (axisName == "primary")
                {
                    string key = CleanName(i.bone.name);
                    if (!Extremes.ContainsKey(key)) Extremes[key] = (plus.dz, minus.dz);
                }

                // БЛОКЕР 4: достигнуто < 50% цели
                if (Mathf.Abs(pPct) < 50f || Mathf.Abs(mPct) < 50f)
                    Blockers.Add($"{i.bone.name} / {axisName}: сила — достигнуто " +
                                 $"+{pPct:F0}% / {mPct:F0}% от цели (порог 50%)");

                // БЛОКЕР 5: асимметрия лимитов (вперёд много, назад почти нет)
                if (axisName == "primary")
                {
                    bool fwdBigBackSmall = plus.dz > 5f && minus.dz > -2f;
                    bool backBigFwdSmall = minus.dz < -5f && plus.dz < 2f;
                    if (fwdBigBackSmall || backBigFwdSmall)
                        Blockers.Add($"{i.bone.name} / primary: асимметрия лимитов — " +
                                     $"вперёд {plus.dz:F1} см, назад {minus.dz:F1} см");
                }
            }

            // БЛОКЕР 2: вертикальная primary у бедра
            if (i.bone.name == "Left leg" || i.bone.name == "Right leg")
            {
                if (Mathf.Abs(i.wPrimary.y) > 0.9f)
                    Blockers.Add($"{i.bone.name}: primary ВЕРТИКАЛЬНА (|y|={Mathf.Abs(i.wPrimary.y):F2} > 0.9) " +
                                 "— вынос вперёд невозможен");
            }

            // дополнительная проба для локтей и коленей
            if (i.bone.name.Contains("Elbow") || i.bone.name.Contains("Knee"))
            {
                var bend = Measure(rig, mus, i, eff, i.lPrimary, -90f);
                var ext = Measure(rig, mus, i, eff, i.lPrimary, 52f);
                Line($"  ДОПОЛНИТЕЛЬНО: цель -90° -> {bend.angle,7:F1}° " +
                     $"({100f * bend.angle / -90f,4:F0}%), смещение {bend.dist:F1} см");
                Line($"  {"",-10}       цель +52° -> {ext.angle,7:F1}° " +
                     $"({100f * ext.angle / 52f,4:F0}%), смещение {ext.dist:F1} см");

                if (bend.angle > -85f)
                    Blockers.Add($"{i.bone.name}: НЕ сгибается до -90° (достиг {bend.angle:F1}°)");
                if (i.bone.name.Contains("Elbow") && ext.angle < 8f)
                    Blockers.Add($"{i.bone.name}: НЕ разгибается до +8° (достиг {ext.angle:F1}°)");
            }

            Line("");
        }

        // БЛОКЕР 3: левая/правая различаются больше чем в 2 раза
        Line("--- СИММЕТРИЯ ЛЕВО/ПРАВО ---");
        foreach (var pair in new[] {
            ("Left leg", "Right leg"), ("Left Knee", "Right Knee"),
            ("Left Foot", "Right Foot"), ("Left Shoulder", "Right Shoulder"),
            ("Left Arm", "Right Arm"), ("Left Elbow", "Right Elbow"),
            ("Left Toe", "Right Toe") })
        {
            if (!results.ContainsKey(pair.Item1) || !results.ContainsKey(pair.Item2)) continue;
            var a = results[pair.Item1]["primary"];
            var b = results[pair.Item2]["primary"];
            float da = Mathf.Abs(a.Item2), db = Mathf.Abs(b.Item2);
            float ratio = (Mathf.Min(da, db) < 0.01f) ? 999f : Mathf.Max(da, db) / Mathf.Min(da, db);
            string verdict = ratio > 2f ? "БЛОКЕР СИММЕТРИИ" : "ок";
            Line($"  {pair.Item1,-15} {da,5:F1} см | {pair.Item2,-15} {db,5:F1} см | " +
                 $"отношение {ratio,5:F2} | {verdict}");
            if (ratio > 2f)
                Blockers.Add($"{pair.Item1} vs {pair.Item2}: смещение различается в {ratio:F1} раза " +
                             $"({da:F1} см vs {db:F1} см) — блокер симметрии");
        }
        Line("");
    }

    // =====================================================================
    struct MResult { public float angle, dist, dx, dy, dz; }

    static MResult Measure(RagdollRig rig, RoxyMuscles mus, JInfo i,
                           Transform eff, Vector3 axisLocal, float targetDeg)
    {
        // --- привести в нейтраль ---
        ResetNeutral(rig, mus, i);

        Quaternion rest = i.bone.localRotation;
        Vector3 p0 = eff.position;

        // --- цель ---
        i.cj.targetRotation = Quaternion.AngleAxis(targetDeg, axisLocal);
        var d = i.cj.slerpDrive;
        if (d.maximumForce < 1f)
        {
            // если привод пуст — включить штатный (это НЕ изменение настроек,
            // а приведение к рабочему состоянию для корректного замера)
            d.positionSpring = RoxyMuscles.SpringFor(i.group);
            d.positionDamper = RoxyMuscles.DamperFor(i.group);
            d.maximumForce = RoxyMuscles.ForceFor(i.group);
            i.cj.slerpDrive = d;
        }
        i.cj.rotationDriveMode = RotationDriveMode.Slerp;
        Physics.SyncTransforms();

        for (int s = 0; s < DRIVE; s++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        Quaternion now = i.bone.localRotation;
        Quaternion delta = now * Quaternion.Inverse(rest);
        float a = 2f * Mathf.Atan2(
            Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), axisLocal.normalized),
            delta.w) * Mathf.Rad2Deg;
        if (a > 180f) a -= 360f;
        if (a < -180f) a += 360f;

        Vector3 p1 = eff.position;
        Vector3 dd = p1 - p0;

        return new MResult
        {
            angle = a,
            dist = dd.magnitude * 100f,
            dx = dd.x * 100f,
            dy = dd.y * 100f,
            dz = dd.z * 100f,
        };
    }

    static void ResetNeutral(RagdollRig rig, RoxyMuscles mus, JInfo i)
    {
        mus.RelaxAll();
        i.cj.targetRotation = Quaternion.identity;
        rig.ResetPose();
        Physics.SyncTransforms();

        // покой: дать устояться
        for (int s = 0; s < SETTLE; s++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        // обнулить скорости
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic)
            { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        // вернуть привод (RelaxAll его обнулил)
        var d = i.cj.slerpDrive;
        d.positionSpring = RoxyMuscles.SpringFor(i.group);
        d.positionDamper = RoxyMuscles.DamperFor(i.group);
        d.maximumForce = RoxyMuscles.ForceFor(i.group);
        i.cj.slerpDrive = d;
        i.cj.rotationDriveMode = RotationDriveMode.Slerp;
        Physics.SyncTransforms();
    }

    static Transform Effector(Transform bone)
    {
        for (int i = 0; i < bone.childCount; i++)
        {
            var c = bone.GetChild(i);
            if (c.GetComponent<Rigidbody>() != null) return c;
        }
        return bone;
    }

    static string LimFor(JInfo i, string axis)
    {
        if (axis == "primary") return i.limPrimary;
        if (axis == "secondary") return i.limSecondary;
        return i.limTertiary;
    }

    static string CleanName(string n)
    {
        return n.Replace("Left ", "L_").Replace("Right ", "R_").Replace(" ", "");
    }

    // =====================================================================
    static void Summary(List<JInfo> infos)
    {
        Line("================ ЧАСТЬ 3: БЛОКЕРЫ ================");
        Line("");
        if (Blockers.Count == 0)
        {
            Line("  Блокеров не найдено.");
        }
        else
        {
            // сгруппировать по типу
            var byType = new Dictionary<string, List<string>>();
            foreach (var b in Blockers)
            {
                string key = b.Contains("сила —") ? "СИЛА"
                           : b.Contains("асимметрия лимитов") ? "АСИММЕТРИЯ ЛИМИТОВ"
                           : b.Contains("блокер симметрии") ? "СИММЕТРИЯ ЛЕВО/ПРАВО"
                           : b.Contains("ВЕРТИКАЛЬНА") ? "ОСЬ БЕДРА"
                           : b.Contains("НЕ сгибается") || b.Contains("НЕ разгибается") ? "СГИБ/РАЗГИБ"
                           : "ПРОЧЕЕ";
                if (!byType.ContainsKey(key)) byType[key] = new List<string>();
                byType[key].Add(b);
            }
            foreach (var kv in byType)
            {
                Line($"--- {kv.Key} ({kv.Value.Count}) ---");
                foreach (var s in kv.Value) Line("  " + s);
                Line("");
            }
        }

        Line("================ ЧАСТЬ 4: СВОДКА ================");
        Line("");

        var withMuscle = new List<string>();
        var noMuscle = new List<string>();
        foreach (var i in infos)
        {
            if (i.hasMuscle) withMuscle.Add($"{i.bone.name}({i.group})");
            else noMuscle.Add(i.bone.name);
        }

        Line($"С МЫШЦЕЙ ({withMuscle.Count}):");
        for (int k = 0; k < withMuscle.Count; k += 6)
            Line("  " + string.Join(", ", withMuscle.GetRange(k, Mathf.Min(6, withMuscle.Count - k))));
        Line("");
        Line($"БЕЗ МЫШЦЫ ({noMuscle.Count}) — пассивные, управлять нельзя:");
        for (int k = 0; k < noMuscle.Count; k += 6)
            Line("  " + string.Join(", ", noMuscle.GetRange(k, Mathf.Min(6, noMuscle.Count - k))));
        Line("");

        Line("--- ВПЕРЁД / НАЗАД (primary ось, см) ---");
        Line($"{"сустав",-16} | {"вперёд",8} | {"назад",8} | симметрично?");
        Line("-----------------|----------|----------|-------------");
        foreach (var kv in Extremes)
        {
            float f = kv.Value.fwd, b = kv.Value.back;
            bool sym = Mathf.Abs(f + b) < Mathf.Max(3f, Mathf.Abs(f) * 0.6f);
            Line($"{kv.Key,-16} | {f,8:F1} | {b,8:F1} | {(sym ? "да" : "НЕТ")}");
        }

        Line("");
        Line("================ КОНЕЦ ================");
        Line("Ничего не изменено. Ожидание решения.");
    }

    // =====================================================================
    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        File.WriteAllText(OutCsv, CSV.ToString());
        Debug.Log($"[MOB] лог: {OutLog}");
        Debug.Log($"[MOB] csv: {OutCsv}");
        EditorApplication.Exit(0);
    }
}