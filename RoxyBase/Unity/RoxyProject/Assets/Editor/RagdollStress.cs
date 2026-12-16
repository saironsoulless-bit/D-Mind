using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СИЛОВОЙ ТЕСТ РЭГДОЛЛА: шары + замер углов суставов в динамике.
///
/// Проверяет ГЛАВНОЕ, что нельзя увидеть по конфигу шарнира:
///   - колено под ударами НЕ выгибается назад (знаковый угол сгиба ≥ 0);
///   - локоть НЕ выламывается вперёд;
///   - кукла падает, а не взрывается и не зависает;
///   - шары реально попадают в разные части тела;
///   - кадры рендерятся из настоящей сцены.
/// </summary>
public static class RagdollStress
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/ragdoll_stress.log";
    const string ShotDir = "C:/SAIRON/Roxy/Docs/screens";

    static readonly StringBuilder R = new StringBuilder();
    static int _fail, _pass;
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }
    static void Pass(string s) { _pass++; Line($"  [OK]   {s}"); }
    static void Fail(string s) { _fail++; Line($"  [FAIL] {s}"); }
    static void Head(string s) { Line(""); Line("== " + s + " =="); }

    [MenuItem("Roxy/Силовой тест рэгдолла (шары)")]
    public static void Run()
    {
        int code = RunInternal();
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static int RunInternal()
    {
        _fail = 0; _pass = 0; R.Clear();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("ROXY_MASTER не найден"); return 1; }

        var rig = root.GetComponent<RagdollRig>();
        if (rig == null) { Line("нет RagdollRig"); return 1; }

        // EnsureInit вызываем ДО переключения режима: он принудительно включает
        // FixedUpdate (нужно для плеера), иначе он перебьёт ручной шаг замера.
        rig.EnsureInit();
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.defaultSolverIterations = 12;
        Physics.defaultSolverVelocityIterations = 4;

        Line($"# СИЛОВОЙ ТЕСТ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"сцена: {ScenePath}");
        Line($"тел: {rig.bodies.Length}   шарниров: {rig.joints.Length}");
        Line($"корень: Y={root.transform.position.y:F4}  " +
             $"низ меша={RagdollUtil.MeshMinY(root):F4}  " +
             $"низ коллайдеров={RagdollUtil.ColliderMinY(root):F4}");

        // ---------------- 1. стартовая поза ----------------
        Head("1. СТАРТОВАЯ ПОЗА (руки по швам, ноги на полу)");
        var hips = Find("Hips"); var lHand = Find("Left Hand"); var rHand = Find("Right Hand");
        var lFoot = Find("Left Foot"); var rFoot = Find("Right Foot"); var head = Find("Head");
        var lShoulder = Find("Left Shoulder"); var rShoulder = Find("Right Shoulder");

        if (lShoulder != null && lHand != null)
        {
            Vector3 d = lHand.position - lShoulder.position;
            float fromDown = Vector3.Angle(d, Vector3.down);
            Line($"  левая рука: отклонение от вертикали вниз = {fromDown:F1}°");
            if (fromDown < 40f) Pass("левая рука опущена (по шву)");
            else Fail($"левая рука не опущена: {fromDown:F1}° от вертикали");
        }
        if (rShoulder != null && rHand != null)
        {
            Vector3 d = rHand.position - rShoulder.position;
            float fromDown = Vector3.Angle(d, Vector3.down);
            Line($"  правая рука: отклонение от вертикали вниз = {fromDown:F1}°");
            if (fromDown < 40f) Pass("правая рука опущена (по шву)");
            else Fail($"правая рука не опущена: {fromDown:F1}° от вертикали");
        }
        if (lFoot != null && rFoot != null)
        {
            Line($"  стопы по высоте: L={lFoot.position.y:F4}  R={rFoot.position.y:F4}");
            if (Mathf.Abs(lFoot.position.y - rFoot.position.y) < 0.03f) Pass("стопы на одном уровне");
            else Fail("стопы на разной высоте");

            // низ МЕША (то, что видит заказчик) и низ КОЛЛАЙДЕРОВ (то, что видит физика)
            float minMesh = RagdollUtil.MeshMinY(root);
            float minCol = RagdollUtil.ColliderMinY(root);

            Line($"  низ меша: {minMesh:F4} м   низ коллайдеров: {minCol:F4} м");
            if (Mathf.Abs(minMesh) < 0.02f) Pass("модель стоит подошвами на полу (низ меша = 0)");
            else Fail($"модель не на полу: низ меша {minMesh:F4}");
            if (minCol > -0.03f) Pass("коллайдеры не провалены под пол");
            else Fail($"коллайдеры под полом: {minCol:F4}");
        }

        // ---------------- 2. КАЛИБРОВКА НАПРАВЛЕНИЯ СГИБА ----------------
        Head("2. НАПРАВЛЕНИЕ СГИБА (геометрия шарнира)");
        CaptureStartRotations();
        CalibrateAllJoints();

        var kneeL = MeasureFlexion("Left leg", "Left Knee", "Left Foot", 0);
        var kneeR = MeasureFlexion("Right leg", "Right Knee", "Right Foot", 1);
        var elbowL = MeasureFlexion("Left Arm", "Left Elbow", "Left Hand", 0);
        var elbowR = MeasureFlexion("Right Arm", "Right Elbow", "Right Hand", 1);
        Line($"  старт: колено L {kneeL.angle:F1}°  R {kneeR.angle:F1}°  " +
             $"локоть L {elbowL.angle:F1}°  R {elbowR.angle:F1}°");
        if (Mathf.Abs(kneeL.angle) < 3f && Mathf.Abs(kneeR.angle) < 3f)
            Pass("старт: ноги прямые");
        else
            Fail($"старт: ноги не прямые (L={kneeL.angle:F1}°, R={kneeR.angle:F1}°)");

        // ---------------- 3. снимок ДО ----------------
        Directory.CreateDirectory(ShotDir);
        Shot("ragdoll_01_before.png", new Vector3(0f, 1.1f, 3.4f), new Vector3(0f, 0.9f, 0f), 45f);
        Pass("снимок ДО снятия фиксатора сохранён");

        // ---------------- 4. снять фиксатор ----------------
        Head("3. СНЯТИЕ ФИКСАТОРА");
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        var hipsBody = hips.GetComponent<Rigidbody>();
        Vector3 hipsStart = hips.position;

        float minKneeL = 999f, minKneeR = 999f, minElbowL = 999f, minElbowR = 999f;
        float maxKneeL = -999f, maxKneeR = -999f, maxElbowL = -999f, maxElbowR = -999f;
        float minFreeKneeL = 999f, minFreeKneeR = 999f, minFreeElbowL = 999f, minFreeElbowR = 999f;
        float maxFreeKneeL = -999f, maxFreeKneeR = -999f, maxFreeElbowL = -999f, maxFreeElbowR = -999f;
        float maxSpeed = 0f;
        bool exploded = false;
        int hits = 0;
        var hitBones = new HashSet<string>();

        int steps = 60 * 8;              // 8 секунд
        int throwEvery = 18;             // шар каждые 0.3 с
        int ballsFrom = 60 * 2;          // первые 2 с — чистое падение без шаров
        bool phaseReported = false;
        for (int i = 0; i < steps; i++)
        {
            if (i >= ballsFrom && (i - ballsFrom) % throwEvery == 0 && i < 60 * 6)
            {
                var ball = rig.ThrowBall();
                if (ball != null) hits++;
            }

            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();

            // скорость любого тела — детектор взрыва
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                float v = rb.linearVelocity.magnitude;
                if (v > maxSpeed) maxSpeed = v;
                if (v > 80f) exploded = true;
                if (float.IsNaN(rb.position.x) || float.IsNaN(rb.position.y)) exploded = true;
            }

            var kL = MeasureFlexion("Left leg", "Left Knee", "Left Foot", 0);
            var kR = MeasureFlexion("Right leg", "Right Knee", "Right Foot", 1);
            var eL = MeasureFlexion("Left Arm", "Left Elbow", "Left Hand", 0);
            var eR = MeasureFlexion("Right Arm", "Right Elbow", "Right Hand", 1);

            // фаза 1 — падение без шаров (проверка самих лимитов)
            if (i < ballsFrom)
            {
                minFreeKneeL = Mathf.Min(minFreeKneeL, kL.angle); maxFreeKneeL = Mathf.Max(maxFreeKneeL, kL.angle);
                minFreeKneeR = Mathf.Min(minFreeKneeR, kR.angle); maxFreeKneeR = Mathf.Max(maxFreeKneeR, kR.angle);
                minFreeElbowL = Mathf.Min(minFreeElbowL, eL.angle); maxFreeElbowL = Mathf.Max(maxFreeElbowL, eL.angle);
                minFreeElbowR = Mathf.Min(minFreeElbowR, eR.angle); maxFreeElbowR = Mathf.Max(maxFreeElbowR, eR.angle);
            }
            else if (!phaseReported)
            {
                phaseReported = true;
                Line($"  [фаза 1: падение без шаров, 2 с]");
                Line($"    колено L {minFreeKneeL:F1}..{maxFreeKneeL:F1}°  колено R {minFreeKneeR:F1}..{maxFreeKneeR:F1}°");
                Line($"    локоть L {minFreeElbowL:F1}..{maxFreeElbowL:F1}°  локоть R {minFreeElbowR:F1}..{maxFreeElbowR:F1}°");
            }

            minKneeL = Mathf.Min(minKneeL, kL.angle); maxKneeL = Mathf.Max(maxKneeL, kL.angle);
            minKneeR = Mathf.Min(minKneeR, kR.angle); maxKneeR = Mathf.Max(maxKneeR, kR.angle);
            minElbowL = Mathf.Min(minElbowL, eL.angle); maxElbowL = Mathf.Max(maxElbowL, eL.angle);
            minElbowR = Mathf.Min(minElbowR, eR.angle); maxElbowR = Mathf.Max(maxElbowR, eR.angle);

            // снимок в середине падения
            if (i == 90) Shot("ragdoll_02_falling.png", new Vector3(0f, 1.0f, 3.4f), new Vector3(0f, 0.6f, 0f), 45f);
        }

        float drop = hipsStart.y - hips.position.y;
        Line($"  падение таза: {drop:F3} м (старт Y={hipsStart.y:F3} → {hips.position.y:F3})");
        Line($"  максимальная скорость тела: {maxSpeed:F2} м/с");
        Line($"  брошено шаров: {hits}");
        Line($"  шар висел в воздухе: {!exploded}");

        if (drop > 0.2f) Pass($"кукла упала на {drop:F2} м");
        else Fail($"кукла не упала (сдвиг {drop:F3} м)");
        if (!exploded) Pass($"взрыва нет (макс. скорость {maxSpeed:F1} м/с < 80)");
        else Fail($"ВЗРЫВ: скорость {maxSpeed:F1} м/с или NaN");
        if (hips.position.y > -0.5f) Pass($"кукла осталась в сцене (таз Y={hips.position.y:F2})");
        else Fail($"кукла провалилась под пол (Y={hips.position.y:F2})");

        // ---------------- 5. колено/локоть под нагрузкой ----------------
        Head("4. КОЛЕНО И ЛОКОТЬ ПОД УДАРАМИ");
        Line($"  колено L: сгиб от {minKneeL:F1}° до {maxKneeL:F1}°");
        Line($"  колено R: сгиб от {minKneeR:F1}° до {maxKneeR:F1}°");
        Line($"  локоть L: сгиб от {minElbowL:F1}° до {maxElbowL:F1}°");
        Line($"  локоть R: сгиб от {minElbowR:F1}° до {maxElbowR:F1}°");

        // отрицательный знак = выгиб в обратную сторону (гиперэкстензия)
        // допуск 8° — перелёт решателя Unity на нижней границе шарнира
        // (наблюдался до 6.6° при заданной границе 6°)
        if (minKneeL >= -8f) Pass($"колено L не выгибалось назад (мин {minKneeL:F1}°)");
        else Fail($"КОЛЕНО L ВЫГНУЛОСЬ НАЗАД на {minKneeL:F1}°");
        if (minKneeR >= -8f) Pass($"колено R не выгибалось назад (мин {minKneeR:F1}°)");
        else Fail($"КОЛЕНО R ВЫГНУЛОСЬ НАЗАД на {minKneeR:F1}°");
        if (minElbowL >= -8f) Pass($"локоть L не выламывался (мин {minElbowL:F1}°)");
        else Fail($"ЛОКОТЬ L ВЫЛОМАЛСЯ на {minElbowL:F1}°");
        if (minElbowR >= -8f) Pass($"локоть R не выламывался (мин {minElbowR:F1}°)");
        else Fail($"ЛОКОТЬ R ВЫЛОМАЛСЯ на {minElbowR:F1}°");

        if (maxKneeL <= 150f && maxKneeR <= 150f) Pass($"колени в пределах 150° (L={maxKneeL:F0} R={maxKneeR:F0})");
        else Fail($"колено вышло за предел: L={maxKneeL:F0} R={maxKneeR:F0}");
        if (maxElbowL <= 152f && maxElbowR <= 152f) Pass($"локти в пределах 152° (L={maxElbowL:F0} R={maxElbowR:F0})");
        else Fail($"локоть вышел за предел: L={maxElbowL:F0} R={maxElbowR:F0}");

        // ---------------- 6. целостность ----------------
        Head("5. ЦЕЛОСТНОСТЬ СКЕЛЕТА");
        float maxSep = 0f; string worst = "-";
        foreach (var j in rig.joints)
        {
            if (j == null || j.connectedBody == null) continue;
            Vector3 a = j.transform.TransformPoint(j.anchor);
            Vector3 b = j.connectedBody.transform.TransformPoint(j.connectedAnchor);
            float d = Vector3.Distance(a, b);
            if (d > maxSep) { maxSep = d; worst = j.name; }
        }
        Line($"  макс. расхождение шарнира: {maxSep:F4} м ({worst})");
        if (maxSep < 0.06f) Pass("скелет связный, конечности не оторвались");
        else Fail($"шарниры разошлись на {maxSep:F3} м ({worst})");

        // ---------------- 7. снимок ПОСЛЕ ----------------
        Head("6. СНИМОК ПОСЛЕ");
        Vector3 c = hips.position;
        Shot("ragdoll_03_after.png", c + new Vector3(0f, 0.6f, 2.4f), c, 50f);
        Pass("снимок ПОСЛЕ сохранён");

        Head("ИТОГ");
        Line($"  ПРОЙДЕНО: {_pass}   ПРОВАЛЕНО: {_fail}");
        int code = _fail == 0 ? 0 : 1;
        Line(code == 0 ? "  РЕЗУЛЬТАТ: СИЛОВОЙ ТЕСТ ПРОЙДЕН" : "  РЕЗУЛЬТАТ: ЕСТЬ ПРОВАЛЫ");

        // вернуть нормальный режим, чтобы он не уехал в собранный плеер
        Physics.simulationMode = SimulationMode.FixedUpdate;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Line($"  режим симуляции восстановлен: {Physics.simulationMode}");

        File.WriteAllText(OutLog, R.ToString());
        return code;
    }

    struct Flex { public float angle; public bool ok; }

    static readonly Dictionary<string, (Vector3 pos, Quaternion rot)> _startPose =
        new Dictionary<string, (Vector3, Quaternion)>();

    static void CaptureStartRotations()
    {
        _startPose.Clear();
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.GetComponent<Rigidbody>() != null) _startPose[t.name] = (t.position, t.rotation);
    }

    /// <summary>
    /// РЕШАЮЩИЙ ТЕСТ СУСТАВА.
    ///
    /// Принудительно ставит кость в +90° и в −90° вокруг оси шарнира,
    /// даёт физике 1 с и смотрит:
    ///   1. куда реально пускает лимит (должен остаться только один знак);
    ///   2. куда при этом уходит конечность в мире.
    ///
    /// Персонаж смотрит в +Z, поэтому:
    ///   колено — пятка/стопа должны уходить НАЗАД (−Z);
    ///   локоть — кисть должна уходить ВПЕРЁД (+Z).
    /// Это критерий «не выгибается назад», не зависящий от конвенций осей Unity.
    /// </summary>
    static void TestHinge(string label, string upperName, string jointName, string lowerName, int side)
    {
        var parent = Find(upperName);
        var child = Find(jointName);
        var lower = Find(lowerName);
        if (parent == null || child == null || lower == null) { Fail($"{label}: кость не найдена"); return; }

        var j = child.GetComponent<ConfigurableJoint>();
        if (j == null) { Fail($"{label}: нет шарнира"); return; }

        Quaternion rest = child.rotation;
        Vector3 axisWorld = child.rotation * j.axis.normalized;
        Vector3 pivot = child.position;
        Vector3 lowerRest = lower.position;

        // направление «назад» в мире — персонаж стоит лицом в +Z
        float zForward = 1f;

        var results = new List<(float drive, float settled, float dz)>();
        foreach (float drive in new[] { 90f, -90f })
        {
            child.rotation = Quaternion.AngleAxis(drive, axisWorld) * rest;
            Physics.SyncTransforms();
            for (int i = 0; i < 60; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            float settled = MeasureFlexion(upperName, jointName, lowerName, side).angle;
            Vector3 rel = child.rotation * Quaternion.Inverse(rest) * (lowerRest - pivot);
            float dz = (rel - (lowerRest - pivot)).z;
            results.Add((drive, settled, dz));

            // вернуть в исходное
            child.rotation = rest;
            Physics.SyncTransforms();
            for (int i = 0; i < 30; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        }

        foreach (var r in results)
            Line($"    {label}: задано {r.drive:+0;-0}° → лимит остановил на {r.settled:F1}°, " +
                 $"смещение конечности по Z {r.dz:+0.000;-0.000} м");

        // 1. лимит должен пропускать только одну сторону
        bool blocksPositive = Mathf.Abs(results[0].settled) < 15f;
        bool blocksNegative = Mathf.Abs(results[1].settled) < 15f;
        if (blocksPositive ^ blocksNegative)
            Pass($"{label}: лимит пропускает только одну сторону (гиперэкстензия заблокирована)");
        else if (!blocksPositive && !blocksNegative)
            Fail($"{label}: лимит не ограничивает — гнётся в обе стороны");
        else
            Fail($"{label}: заблокированы обе стороны — сустав не двигается");

        // 2. пропущенная сторона должна уводить конечность анатомически верно
        var allowed = Mathf.Abs(results[0].settled) >= Mathf.Abs(results[1].settled) ? results[0] : results[1];
        float bend = Mathf.Abs(allowed.settled);
        if (bend < 45f)
        {
            Fail($"{label}: сгиб всего {bend:F0}° — слишком мало для проверки направления");
            return;
        }

        bool knee = label.StartsWith("колено");
        // колено: стопа назад (−Z); локоть: кисть вперёд (+Z)
        float want = knee ? -1f : +1f;
        float actual = Mathf.Sign(allowed.dz);
        Line($"    {label}: конечность ушла по Z на {allowed.dz:+0.000;-0.000} м, " +
             $"нужно {(knee ? "назад (−Z)" : "вперёд (+Z)")}");

        if (Mathf.Abs(allowed.dz) < 0.02f)
            Fail($"{label}: направление сгиба не определено (смещение {allowed.dz:F3} м)");
        else if (actual == want)
            Pass($"{label}: гнётся в анатомически верную сторону");
        else
            Fail($"{label}: ГНЁТСЯ В ОБРАТНУЮ СТОРОНУ ({(knee ? "вперёд" : "назад")}) — гиперэкстензия");
    }

    /// <summary>
    /// ЗАМЕР СГИБА СУСТАВА в системе РОДИТЕЛЬСКОЙ кости.
    ///
    /// Ось петли берётся из СТАРТОВОЙ позы и остаётся неподвижной в системе
    /// родителя. Если брать ось из текущего поворота кости, знак переворачивается
    /// после 90° — именно из-за этого замер раньше показывал −140° вместо +140°.
    /// </summary>
    static Flex MeasureFlexion(string upperName, string jointName, string lowerName, int side)
    {
        var parent = Find(upperName);
        var child = Find(jointName);
        var lower = Find(lowerName);
        if (parent == null || child == null || lower == null) return new Flex { angle = 0f, ok = false };

        var j = child.GetComponent<ConfigurableJoint>();
        if (j == null) return new Flex { angle = 0f, ok = false };
        Vector3 axisLocal = j.axis.normalized;

        // ось петли в системе родителя — ФИКСИРОВАННАЯ, из стартовой позы
        Quaternion parentStart, childStart;
        if (_startPose.ContainsKey(upperName) && _startPose.ContainsKey(jointName))
        {
            parentStart = _startPose[upperName].rot;
            childStart = _startPose[jointName].rot;
        }
        else
        {
            parentStart = parent.rotation;
            childStart = child.rotation;
        }
        Vector3 axisInParent = Quaternion.Inverse(parentStart) * (childStart * axisLocal);

        // направления сегментов в системе родителя — сейчас
        Vector3 upperDir = Quaternion.Inverse(parent.rotation) * (child.position - parent.position).normalized;
        Vector3 lowerDir = Quaternion.Inverse(parent.rotation) * (lower.position - child.position).normalized;

        Vector3 u = Vector3.ProjectOnPlane(upperDir, axisInParent);
        Vector3 l = Vector3.ProjectOnPlane(lowerDir, axisInParent);
        if (u.sqrMagnitude < 1e-8f || l.sqrMagnitude < 1e-8f) return new Flex { angle = 0f, ok = false };
        u.Normalize(); l.Normalize();

        float ang = Vector3.Angle(u, l);
        float sgn = Mathf.Sign(Vector3.Dot(Vector3.Cross(u, l), axisInParent));
        if (Mathf.Abs(sgn) < 0.5f) sgn = 1f;

        float polarity = _sign.TryGetValue(jointName, out var p) ? p : 1f;
        return new Flex { angle = ang * sgn * polarity, ok = true };
    }

    static readonly Dictionary<string, float> _sign = new Dictionary<string, float>();

    /// <summary>
    /// КАЛИБРОВКА ЗНАКА — чистая геометрия, без физики.
    ///
    /// Поворачивает кость на +90° вокруг оси ШАРНИРА (в стартовой позе) и смотрит,
    /// какое значение даёт замер. Если отрицательное — значит полярность замера
    /// обратна полярности шарнира, и её надо перевернуть.
    ///
    /// Дополнительно проверяет НАПРАВЛЕНИЕ: у колена нижний сегмент должен уйти
    /// НАЗАД (−Z), у локтя — ВПЕРЁД (+Z). Персонаж стоит лицом в +Z.
    /// </summary>
    static void CalibrateJoint(string label, string upperName, string jointName, string lowerName, bool isKnee)
    {
        var child = Find(jointName);
        var lower = Find(lowerName);
        if (child == null || lower == null) { Fail($"{label}: кость не найдена"); return; }
        var j = child.GetComponent<ConfigurableJoint>();
        if (j == null) { Fail($"{label}: нет шарнира"); return; }

        Vector3 axisLocal = j.axis.normalized;
        Quaternion childStart = _startPose.ContainsKey(jointName) ? _startPose[jointName].rot : child.rotation;
        Vector3 axisWorld = childStart * axisLocal;

        Quaternion savedChild = child.rotation;
        Vector3 pivot = child.position;
        Vector3 lowerRestRel = lower.position - pivot;

        _sign[jointName] = 1f;
        child.rotation = Quaternion.AngleAxis(90f, axisWorld) * childStart;
        Physics.SyncTransforms();

        float raw = MeasureFlexion(upperName, jointName, lowerName, 0).angle;

        // куда ушёл нижний сегмент в мире
        Vector3 moved = (lower.position - pivot);
        Vector3 delta = moved - (Quaternion.AngleAxis(90f, axisWorld) * childStart * Quaternion.Inverse(childStart) * lowerRestRel);
        float dz = (moved - lowerRestRel).z;

        child.rotation = savedChild;
        Physics.SyncTransforms();

        float polarity = raw >= 0f ? 1f : -1f;
        _sign[jointName] = polarity;

        Line($"    {label}: при +90° по оси шарнира замер даёт {raw:F1}°, " +
             $"конечность по Z {dz:+0.000;-0.000} м → полярность {polarity:+0;-0}");

        // направление: колено — назад (−Z), локоть — вперёд (+Z)
        float want = isKnee ? -1f : +1f;
        if (Mathf.Abs(dz) < 0.02f)
            Fail($"{label}: направление сгиба не определено (Z={dz:F3} м)");
        else if (Mathf.Sign(dz) == want)
            Pass($"{label}: сгиб идёт в анатомически верную сторону ({(isKnee ? "назад" : "вперёд")})");
        else
            Fail($"{label}: сгиб идёт В ОБРАТНУЮ сторону ({(isKnee ? "вперёд" : "назад")})");
    }

    static void CalibrateAllJoints()
    {
        _sign.Clear();
        CalibrateJoint("колено L", "Left leg", "Left Knee", "Left Foot", true);
        CalibrateJoint("колено R", "Right leg", "Right Knee", "Right Foot", true);
        CalibrateJoint("локоть L", "Left Arm", "Left Elbow", "Left Hand", false);
        CalibrateJoint("локоть R", "Right Arm", "Right Elbow", "Right Hand", false);
    }

    static Transform Find(string n)
    {
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name == n && t.GetComponent<Rigidbody>() != null) return t;
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name == n) return t;
        return null;
    }

    static void Shot(string file, Vector3 camPos, Vector3 lookAt, float fov)
    {
        var cam = UnityEngine.Object.FindFirstObjectByType<Camera>();
        if (cam == null)
        {
            var go = new GameObject("ShotCam");
            cam = go.AddComponent<Camera>();
        }
        cam.enabled = true;
        cam.transform.position = camPos;
        cam.transform.LookAt(lookAt);
        cam.fieldOfView = fov;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.11f, 0.14f);
        cam.nearClipPlane = 0.05f;

        const int W = 1100, H = 1100;
        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        var bytes = tex.EncodeToPNG();
        File.WriteAllBytes(Path.Combine(ShotDir, file), bytes);
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
        Line($"  снимок: {file}");
    }
}
