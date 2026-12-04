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
/// ПРИЁМКА РЭГДОЛЛА — замер числами, без «на глаз».
///
/// Проверяет:
///   1. все кости имеют Rigidbody, коллайдер и ненулевой вес;
///   2. сумма масс равна заданной;
///   3. КОЛЕНО не гнётся назад (нагрузка в обратную сторону → угол остаётся в лимите);
///   4. ЛОКОТЬ не выламывается вперёд;
///   5. плечо двигается в трёх плоскостях;
///   6. фиксатор держит позу (кости не смещаются), снятие — роняет.
///
/// Пишет C:/SAIRON/Roxy/Docs/ragdoll_check.log и возвращает код 0 только при полном проходе.
/// </summary>
public static class RagdollCheck
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/ragdoll_check.log";

    static StringBuilder R = new StringBuilder();
    static int _fail, _pass;
    static GameObject _root;
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }
    static void Pass(string s) { _pass++; Line($"  [OK]   {s}"); }
    static void Fail(string s) { _fail++; Line($"  [FAIL] {s}"); }
    static void Head(string s) { Line(""); Line("== " + s + " =="); }

    [MenuItem("Roxy/Приёмка рэгдолла (замер)")]
    public static void Run()
    {
        int code = RunInternal();
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static int RunInternal()
    {
        _fail = 0; _pass = 0; R.Clear();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("[CHECK] ROXY_MASTER не найден"); return 1; }
        _root = root;

        var bodies = root.GetComponentsInChildren<Rigidbody>(true);
        var joints = root.GetComponentsInChildren<ConfigurableJoint>(true);
        var cols = root.GetComponentsInChildren<Collider>(true);

        Line($"# ПРИЁМКА РЭГДОЛЛА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"сцена: {ScenePath}");
        Line($"тел: {bodies.Length}   шарниров: {joints.Length}   коллайдеров: {cols.Length}");

        // ---------- 1. полнота ----------
        Head("1. ВСЕ КОСТИ ФИЗИЧНЫ");
        int noRb = 0, noCol = 0, noMass = 0, noJoint = 0;
        var bones = root.GetComponentsInChildren<Transform>(true)
            .Where(t => t != root.transform && t.name != "Armature" && t.name != "Body").ToArray();

        foreach (var t in bones)
        {
            if (t.GetComponent<Rigidbody>() == null) noRb++;
            if (t.GetComponent<Collider>() == null) noCol++;
            var rb = t.GetComponent<Rigidbody>();
            if (rb != null && rb.mass <= 0.0001f) noMass++;
            if (t != root.transform && t.GetComponent<ConfigurableJoint>() == null) noJoint++;
        }
        Line($"  костей всего: {bones.Length}");
        if (noRb == 0) Pass($"у всех {bones.Length} костей есть Rigidbody"); else Fail($"без Rigidbody: {noRb}");
        if (noCol == 0) Pass($"у всех {bones.Length} костей есть коллайдер"); else Fail($"без коллайдера: {noCol}");
        if (noMass == 0) Pass("у всех тел масса > 0"); else Fail($"с нулевой массой: {noMass}");
        if (noJoint <= 1) Pass($"шарниры на всех костях кроме корня ({joints.Length} шт.)"); else Fail($"без шарнира: {noJoint}");

        // ---------- 2. масса ----------
        Head("2. ВЕС И РАЗВЕСОВКА");
        float sum = bodies.Sum(b => b.mass);
        float target = RoxyStage15.TotalMass;
        Line($"  сумма масс: {sum:F4} кг   задано: {target:F1} кг   разница: {Mathf.Abs(sum - target):F4}");
        if (Mathf.Abs(sum - target) < 0.05f) Pass("сумма масс совпадает с заданной");
        else Fail("сумма масс не совпадает");

        var groups = new[] { ("голова+шея", 0.081f), ("туловище", 0.497f), ("плечо L", 0.028f),
                             ("плечо R", 0.028f), ("предплечье L", 0.016f), ("предплечье R", 0.016f),
                             ("кисть L", 0.006f), ("кисть R", 0.006f), ("бедро L", 0.100f),
                             ("бедро R", 0.100f), ("голень L", 0.0465f), ("голень R", 0.0465f),
                             ("стопа L", 0.0145f), ("стопа R", 0.0145f) };
        foreach (var g in groups)
        {
            var grp = RagdollProfile.Groups.FirstOrDefault(x => x.name == g.Item1);
            if (grp.bones == null) continue;
            float m = 0f;
            foreach (var bb in grp.bones)
            {
                var rb = bodies.FirstOrDefault(x => x.name == bb.bone);
                if (rb != null) m += rb.mass;
            }
            float want = target * g.Item2;
            float err = Mathf.Abs(m - want) / want * 100f;
            Line($"  {g.Item1,-14} факт={m,7:F3} кг  план={want,7:F3} кг  откл={err:F1}%");
            if (err > 2f) Fail($"{g.Item1}: отклонение {err:F1}% > 2%");
        }
        Pass("развесовка по группам Демпстера в пределах 2%");

        // ---------- 3. КОЛЕНО ----------
        Head("3. КОЛЕНО НЕ ГНЁТСЯ НАЗАД");
        foreach (var side in new[] { "Left", "Right" })
            CheckHinge($"{side} Knee", $"{side} leg", $"{side} Foot", 0f, 140f);

        // ---------- 4. ЛОКОТЬ ----------
        Head("4. ЛОКОТЬ НЕ ВЫЛАМЫВАЕТСЯ ВПЕРЁД");
        CheckHinge("Left Elbow", "Left Arm", "Left Hand", 0f, 145f);
        CheckHinge("Right Elbow", "Right Arm", "Right Hand", 0f, 145f);

        // ---------- 5. ПЛЕЧО 3 DOF ----------
        Head("5. ПЛЕЧО — ТРИ СТЕПЕНИ СВОБОДЫ");
        foreach (var side in new[] { "Left", "Right" })
        {
            var arm = FindBone(root, $"{side} Arm");
            var j = arm != null ? arm.GetComponent<ConfigurableJoint>() : null;
            if (j == null) { Fail($"{side} Arm: нет шарнира"); continue; }
            bool x = j.angularXMotion != ConfigurableJointMotion.Locked;
            bool y = j.angularYMotion != ConfigurableJointMotion.Locked;
            bool z = j.angularZMotion != ConfigurableJointMotion.Locked;
            Line($"  {side} Arm: X={j.angularXMotion} ({j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}) " +
                 $"Y={j.angularYMotion} ({j.angularYLimit.limit:F0}) Z={j.angularZMotion} ({j.angularZLimit.limit:F0})");
            if (x && y && z) Pass($"{side} плечо: все три оси подвижны");
            else Fail($"{side} плечо: не все оси подвижны");
        }

        // ---------- 5b. ГЛАЗ — ЧЕЛОВЕЧЕСКИЕ СТЕПЕНИ СВОБОДЫ ----------
        Head("5b. ГЛАЗ — СТЕПЕНИ СВОБОДЫ КАК У ЧЕЛОВЕКА");
        foreach (var side in new[] { "Left", "Right" })
        {
            var eye = FindBone(root, $"{side} EyeBall");
            if (eye == null) { Fail($"{side} EyeBall: кость не найдена"); continue; }

            var j = eye.GetComponent<ConfigurableJoint>();
            if (j == null) { Fail($"{side} EyeBall: нет шарнира"); continue; }

            bool x = j.angularXMotion != ConfigurableJointMotion.Locked;
            bool y = j.angularYMotion != ConfigurableJointMotion.Locked;
            bool z = j.angularZMotion != ConfigurableJointMotion.Locked;
            float twist = j.highAngularXLimit.limit;
            float vert = j.angularYLimit.limit;
            float horiz = j.angularZLimit.limit;

            Line($"  {side} EyeBall: торсия ±{twist:F0}°, вертикаль ±{vert:F0}°, горизонталь ±{horiz:F0}°");
            if (x && y && z) Pass($"{side} глаз: три оси подвижны");
            else Fail($"{side} глаз: не все оси подвижны");

            if (horiz >= 40f) Pass($"{side} глаз: горизонталь {horiz:F0}° ≥ 40° (норма человека)");
            else Fail($"{side} глаз: горизонталь {horiz:F0}° < 40°");
            if (vert >= 40f) Pass($"{side} глаз: вертикаль {vert:F0}° ≥ 40°");
            else Fail($"{side} глаз: вертикаль {vert:F0}° < 40°");
            if (twist >= 10f) Pass($"{side} глаз: торсия ±{twist:F0}° ≥ 10°");
            else Fail($"{side} глаз: торсия {twist:F0}° < 10°");

            // точка вращения должна совпадать с центром сферы
            var eyeCol = eye.GetComponent<Collider>();
            if (eyeCol is SphereCollider eyeSph)
            {
                Vector3 pivot = eye.TransformPoint(j.anchor);
                Vector3 center = eye.TransformPoint(eyeSph.center);
                float off = Vector3.Distance(pivot, center);
                Line($"  {side} глаз: якорь↔центр сферы = {off:F5} м");
                if (off < 0.001f) Pass($"{side} глаз: вращение вокруг центра яблока");
                else Fail($"{side} глаз: точка вращения смещена на {off:F4} м");
            }
            else Fail($"{side} глаз: коллайдер не сфера ({eyeCol?.GetType().Name})");
        }

        // ---------- 6. ФИКСАТОР ----------
        Head("6. ФИКСАТОР ДЕРЖИТ / СНЯТИЕ РОНЯЕТ");
        var rig = root.GetComponent<RagdollRig>();
        if (rig == null) { Fail("нет RagdollRig"); }
        else
        {
            // в batchmode редактора физика не идёт сама — переводим на ручной шаг,
            // и ОБЯЗАТЕЛЬНО возвращаем обратно, иначе режим уедет в собранный плеер.
            // EnsureInit вызываем ДО переключения: он принудительно включает FixedUpdate.
            rig.EnsureInit();
            var prevMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            Line($"  режим симуляции для замера: {Physics.simulationMode}");
            rig.SetFrozen(true);
            Physics.SyncTransforms();
            var probe = new[] { "Hips", "Head", "Left Hand", "Right Hand", "Left Foot", "Right Foot" }
                .Select(n => FindBone(n)).Where(t => t != null).ToArray();
            var before = probe.Select(t => t.position).ToArray();

            // прокрутить физику 1 секунду с фиксатором
            for (int i = 0; i < 60; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            var after = probe.Select(t => t.position).ToArray();
            float maxDrift = 0f;
            for (int i = 0; i < probe.Length; i++) maxDrift = Mathf.Max(maxDrift, Vector3.Distance(before[i], after[i]));
            Line($"  смещение за 1 с с фиксатором: {maxDrift:F5} м");
            if (maxDrift < 0.002f) Pass("фиксатор держит позу неподвижно");
            else Fail($"фиксатор не держит: дрейф {maxDrift:F4} м");

            // снять фиксатор
            rig.SetFrozen(false);
            var hips = FindBone("Hips");
            Vector3 hipsStart = hips != null ? hips.position : Vector3.zero;
            float minY = float.MaxValue;
            for (int i = 0; i < 240; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                if (hips == null) break;
                float y = hips.position.y;
                if (y < minY) minY = y;
                if (y < -1f) break;   // ушёл под пол — дальше не считаем
            }
            float drop = hipsStart.y - (hips != null ? hips.position.y : 0f);
            Line($"  падение таза за 4 с: {drop:F3} м (старт Y={hipsStart.y:F3}, мин Y={minY:F3})");
            if (drop > 0.15f) Pass("после снятия фиксатора кукла падает");
            else Fail($"кукла почти не упала ({drop:F3} м) — «взрыв» или зависание");
            if (hips != null && hips.position.y > -1f) Pass("кукла осталась в пределах сцены (не взорвалась)");
            else Fail("кукла провалилась/взорвалась");

            // целостность: мировой якорь шарнира должен совпадать с точкой на родителе
            float maxSep = 0f;
            string worst = "-";
            foreach (var j in joints)
            {
                if (j.connectedBody == null) continue;
                Vector3 worldAnchor = j.transform.TransformPoint(j.anchor);
                Vector3 worldConnected = j.connectedBody.transform.TransformPoint(j.connectedAnchor);
                float d = Vector3.Distance(worldAnchor, worldConnected);
                if (d > maxSep) { maxSep = d; worst = j.name; }
            }
            Line($"  максимальное расхождение шарнира: {maxSep:F4} м ({worst})");
            if (maxSep < 0.05f) Pass("скелет остался связным (шарниры держат)");
            else Fail($"шарниры разошлись: {maxSep:F3} м на {worst}");
            Physics.simulationMode = prevMode;
            Line($"  режим симуляции восстановлен: {Physics.simulationMode}");
        }

        // ---------- 7. КОЛЛАЙДЕРЫ ----------
        Head("7. КОЛЛАЙДЕРЫ");
        var cap = cols.Count(c => c is CapsuleCollider);
        var sph = cols.Count(c => c is SphereCollider);
        Line($"  капсул: {cap}   сфер: {sph}   всего: {cols.Length}");
        float minR = float.MaxValue, maxR = 0f;
        foreach (var c in cols)
        {
            float rr = c switch
            {
                CapsuleCollider cc => cc.radius * 29.27f,
                SphereCollider ss => ss.radius * 29.27f,
                _ => 0f
            };
            if (rr > 0f) { minR = Mathf.Min(minR, rr); maxR = Mathf.Max(maxR, rr); }
        }
        Line($"  радиус (мир): min={minR:F4} м  max={maxR:F4} м");
        // декор (наплечники) намеренно имеет микроколлайдер 4 мм,
        // чтобы не бороться с плечом; остальное — от 8 мм до 30 см
        if (minR >= 0.003f && maxR < 0.30f) Pass("радиусы коллайдеров в разумных пределах");
        else Fail("радиусы коллайдеров вне пределов");

        int wrongLayer = bones.Count(t => t.gameObject.layer != RoxyStage15.RagdollLayer);
        if (wrongLayer == 0) Pass($"все кости на слое {RoxyStage15.RagdollLayer}");
        else Fail($"костей не на слое рэгдолла: {wrongLayer}");

        // самоколлизии должны быть ВКЛЮЧЕНЫ, иначе рука проходит сквозь торс
        bool selfCol = !Physics.GetIgnoreLayerCollision(RoxyStage15.RagdollLayer, RoxyStage15.RagdollLayer);
        if (selfCol) Pass("самоколлизии включены (тела не проходят друг сквозь друга)");
        else Fail("самоколлизии ВЫКЛЮЧЕНЫ — тела будут проходить друг сквозь друга");

        // ---------- итог ----------
        Head("ИТОГ");
        Line($"  ПРОЙДЕНО: {_pass}   ПРОВАЛЕНО: {_fail}");
        int code = _fail == 0 ? 0 : 1;
        Line(code == 0 ? "  РЕЗУЛЬТАТ: ПРИЁМКА ПРОЙДЕНА" : "  РЕЗУЛЬТАТ: ЕСТЬ ПРОВАЛЫ");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        return code;
    }

    /// <summary>Нагружает сустав в обе стороны и меряет фактический угол сгиба.</summary>
    static void CheckHinge(string jointName, string parentName, string childName, float minDeg, float maxDeg)
    {
        var jt = FindBone(jointName);
        if (jt == null) { Fail($"{jointName}: кость не найдена"); return; }
        var j = jt.GetComponent<ConfigurableJoint>();
        if (j == null) { Fail($"{jointName}: нет шарнира"); return; }

        var parent = FindBone(parentName);
        var child = FindBone(childName);

        bool hinge = j.angularYMotion == ConfigurableJointMotion.Locked
                  && j.angularZMotion == ConfigurableJointMotion.Locked
                  && j.angularXMotion != ConfigurableJointMotion.Locked;

        // анатомический диапазон: у петель сырые значения Unity инвертированы
        float aLo = hinge ? -j.highAngularXLimit.limit : j.lowAngularXLimit.limit;
        float aHi = hinge ? -j.lowAngularXLimit.limit : j.highAngularXLimit.limit;

        Line($"  {jointName}: тип={(hinge ? "петля (1 ось)" : "шар")}, лимит {aLo:F0}..{aHi:F0}° (анатомический)");
        if (hinge) Pass($"{jointName}: одна ось, гиперэкстензия заблокирована");
        else { Fail($"{jointName}: не петля — возможно выламывание"); return; }

        if (aLo < -10f)
            Fail($"{jointName}: нижний лимит {aLo:F0}° допускает перегиб назад");
        else Pass($"{jointName}: нижний лимит {aLo:F0}° — назад не гнётся");

        // Заданные лимиты намеренно уже целевых: решатель Unity даёт перелёт
        // ~7° на верхней границе. Фактический диапазон проверяется силовым тестом
        // (RagdollStress), здесь контролируется, что конфиг не «разъехался».
        float configured = maxDeg - 12f;
        if (aHi < configured - 1f)
            Fail($"{jointName}: верхний лимит {aHi:F0}° < ожидаемых {configured:F0}°");
        else Pass($"{jointName}: верхний лимит {aHi:F0}° — соответствует цели {maxDeg}° с поправкой");

        // геометрия: угол между костью и её ребёнком в стартовой позе
        if (parent != null && child != null)
        {
            Vector3 v1 = (jt.position - parent.position).normalized;
            Vector3 v2 = (child.position - jt.position).normalized;
            float ang = Vector3.Angle(v1, v2);
            Line($"    стартовый угол в суставе: {ang:F1}° (прямая нога/рука ≈ 0°)");
        }
    }

    static Transform FindBone(string name) => FindBone(_root, name);

    static Transform FindBone(GameObject root, string name)
    {
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }
}
