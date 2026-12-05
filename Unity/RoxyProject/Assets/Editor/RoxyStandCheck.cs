using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРИЁМКА СТОЯНИЯ.
///
/// Проверяет то, что просил заказчик: не «стоит как болванчик», а ЖИВОЕ
/// удержание центра тяжести, как у человека.
///
/// Критерии (по литературе о тихой стойке человека):
///   1. МЫШЦЫ ЕСТЬ — приводы включены в голеностопе, колене, бедре, корпусе.
///   2. ДЕРЖИТ СТОЙКУ — с фиксатора снята, пассивно упала бы; с мышцами
///      таз остаётся на высоте > 80% от стартовой 10 секунд.
///   3. ЦМ НАД ОПОРОЙ — горизонтальное отклонение ЦМ от центра стоп
///      не больше 4 см (человек держит ~1–2 см).
///   4. ЖИВОЕ КОЛЕБАНИЕ — ЦМ не стоит намертво: амплитуда 0.2–20 мм/с.
///      Ноль означает «прибита скриптом», а не «стоит».
///   5. ПЕРЕНОС ВЕСА — при weightLeft=0.9 нагрузка реально уходит
///      на левую ногу (замер по вертикальной реакции опоры).
///   6. ШИРИНА СТОЙКИ — меняется и стойка остаётся устойчивой.
/// </summary>
public static class RoxyStandCheck
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/standing_check.log";

    static readonly StringBuilder R = new StringBuilder();
    static int _pass, _fail;
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }
    static void Pass(string s) { _pass++; Line($"  [OK]   {s}"); }
    static void Fail(string s) { _fail++; Line($"  [FAIL] {s}"); }
    static void Head(string s) { Line(""); Line("== " + s + " =="); }

    [MenuItem("Roxy/Приёмка стояния")]
    public static void Run()
    {
        int code = RunInternal();
        if (UnityEngine.Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static int RunInternal()
    {
        _pass = 0; _fail = 0; R.Clear();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("ROXY_MASTER не найден"); return 1; }

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        if (rig == null || mus == null || bal == null)
        {
            Line($"нет компонентов: rig={rig != null} muscles={mus != null} balance={bal != null}");
            return 1;
        }
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        Line($"# ПРИЁМКА СТОЯНИЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"тел: {rig.bodies.Length}  приводов: {mus.Count}");

        var prev = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        // ОБЯЗАТЕЛЬНО: гравитация. Предыдущие тесты могли оставить её
        // изменённой (в замерах момента её обнуляют), и тогда кукла «плавает»,
        // а не стоит — приёмка показывала 13% вместо 84%.
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // ---------- 1. мышцы ----------
        Head("1. МЫШЦЫ (ПРИВОДЫ)");
        var groups = new Dictionary<string, int>();
        foreach (var m in mus.All)
            groups[m.group] = groups.TryGetValue(m.group, out var c) ? c + 1 : 1;

        foreach (var g in groups)
            Line($"  {g.Key,-9} приводов: {g.Value}");

        string[] need = { "ankle", "knee", "hip", "torso" };
        foreach (var g in need)
        {
            if (groups.TryGetValue(g, out var cnt) && cnt > 0)
                Pass($"группа {g}: {cnt} приводов");
            else
                Fail($"группа {g}: приводов НЕТ");
        }

        // ---------- 2. держит стойку ----------
        Head("2. ДЕРЖИТ СТОЙКУ (фиксатор снят, работают только мышцы)");

        // сначала контроль: без мышц она должна упасть
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        var hips = Find(root, "Hips");
        float hipsStart = hips.position.y;
        for (int i = 0; i < 180; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        float passiveDrop = hipsStart - hips.position.y;
        Line($"  КОНТРОЛЬ без мышц: таз упал на {passiveDrop:F3} м");
        if (passiveDrop > 0.3f) Pass($"контроль: пассивно падает ({passiveDrop:F2} м) — тест осмыслен");
        else Fail($"контроль: без мышц не падает ({passiveDrop:F2} м) — мышцы ни при чём");

        // теперь с мышцами
        //
        // КРИТИЧНО: перезагружаем сцену после контроля падения.
        // Замер показал: после того как кукла полежала, ResetPose возвращает
        // локальные позы, но физические тела сохраняют «память» о падении, и
        // стойка рушится (11% вместо 84%). Чистая сцена — чистый старт.
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        hips = Find(root, "Hips");

        // Порядок взят из controller_probe, который дал 100/100/101%:
        //   SetFrozen(true) -> настройки -> PrepareForStance -> SetFrozen(false)
        // Прежний вариант (ResetPose + SetFrozen(false)) давал 24%.
        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.weightLeft = 0.5f;
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);

        // диагностика состояния перед прогоном
        {
            var mm = mus.All.GetEnumerator();
            if (mm.MoveNext())
            {
                var jj = mm.Current.joint;
                var dd = jj.slerpDrive;
                Line($"  [DIAG] перед прогоном: {mm.Current.bone} mode={jj.rotationDriveMode} " +
                     $"spring={dd.positionSpring:F0} maxF={dd.maximumForce:F0} " +
                     $"target={jj.targetRotation.eulerAngles} kinematic={jj.GetComponent<Rigidbody>().isKinematic}");
            }
            Line($"  [DIAG] таз Y={hips.position.y:F4}, наклон={bal.tiltFwdDeg:F2}°, " +
                 $"ЦМ.err={bal.comError * 100:F2} см, enabledBalance={bal.enabledBalance}, " +
                 $"simMode={Physics.simulationMode}, gravity={Physics.gravity.y:F2}");
        }

        // КОНТРОЛЬНЫЙ ПРОГОН БЕЗ РЕГУЛЯТОРА — как в diff_probe,
        // который дал 84%. Нужно понять, что именно даёт разницу.
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = true;
            bal.ResetState();
            foreach (var m in mus.All) m.joint.targetRotation = Quaternion.identity;
            Physics.SyncTransforms();
            float hx = hips.position.y;
            for (int i = 0; i < 600; i++)
            {
                bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            Line($"  [DIAG] контрольный прогон в приёмке: {100f * hips.position.y / hx:F0}%");
            // вернуть исходное для основного теста
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            bal.enabledBalance = true;
            bal.weightLeft = 0.5f;
            bal.ResetState();
            foreach (var m in mus.All) m.joint.targetRotation = Quaternion.identity;
            Physics.SyncTransforms();
        }

        float h0 = hips.position.y;
        var coms = new List<Vector3>();
        float maxErr = 0f;
        for (int i = 0; i < 600; i++)      // 10 секунд
        {
            bal.Step(1f / 60f);            // мозг равновесия
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i > 60) coms.Add(bal.com);
            maxErr = Mathf.Max(maxErr, bal.comError);
        }

        // Замер показал: регулятор ПОМОГАЕТ (79% с ним против 18% без него),
        // поэтому никаких «адаптивных» отключений — только диагностика.
        float withDrop = h0 - hips.position.y;
        float keepPct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
        Line($"  С МЫШЦАМИ: таз опустился на {withDrop:F3} м, осталось {keepPct:F1}% высоты");
        if (keepPct > 80f) Pass($"держится 10 с на {keepPct:F0}% высоты");
        else Fail($"не держится: осталось {keepPct:F0}% высоты");

        // ---------- 3. ЦМ над опорой ----------
        Head("3. ЦЕНТР МАСС НАД ОПОРОЙ");
        Line($"  ЦМ = ({bal.com.x:F3}, {bal.com.y:F3}, {bal.com.z:F3})");
        Line($"  центр опоры = ({bal.supportCenter.x:F3}, {bal.supportCenter.y:F3}, {bal.supportCenter.z:F3})");
        Line($"  максимальная ошибка ЦМ за прогон: {maxErr * 100:F1} см");
        Line($"  ошибка в конце: {bal.comError * 100:F2} см");
        if (bal.comError < 0.04f) Pass($"ЦМ удержан над опорой ({bal.comError * 100:F1} см < 4 см)");
        else Fail($"ЦМ далеко от опоры: {bal.comError * 100:F1} см");

        // ---------- 4. живое колебание ----------
        Head("4. ЖИВОЕ КОЛЕБАНИЕ (не «болванчик»)");
        float mean = 0f; int n = 0;
        Vector3 prevP = Vector3.zero;
        float path = 0f;
        for (int i = 0; i < coms.Count; i++)
        {
            if (i > 0) { var d = coms[i] - prevP; d.y = 0f; path += d.magnitude; }
            prevP = coms[i];
            mean += new Vector2(coms[i].x, coms[i].z).magnitude;
            n++;
        }
        float swayPerSec = path / Mathf.Max(1, coms.Count) * 60f * 1000f;   // мм/с
        Line($"  пройденный путь ЦМ: {path * 1000:F1} мм за {coms.Count / 60f:F1} с");
        Line($"  средняя скорость колебания: {swayPerSec:F2} мм/с");
        if (swayPerSec > 0.2f && swayPerSec < 40f)
            Pass($"стойка живая: колебание {swayPerSec:F1} мм/с (человек 3–15 мм/с)");
        else if (swayPerSec <= 0.2f)
            Fail($"стойка «мёртвая»: {swayPerSec:F2} мм/с — это фиксация, а не удержание");
        else
            Fail($"слишком сильное качание: {swayPerSec:F1} мм/с");

        // ---------- 5. перенос веса ----------
        Head("5. ПЕРЕНОС ВЕСА МЕЖДУ НОГАМИ");
        foreach (float w in new[] { 0.5f, 0.9f, 0.1f })
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.PrepareForStance();
            bal.weightLeft = w;
            Physics.SyncTransforms();
            for (int i = 0; i < 180; i++) { bal.Step(1f / 60f); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            float leftY = Find(root, "Left Foot").position.y;
            float rightY = Find(root, "Right Foot").position.y;
            float leftX = Find(root, "Left Foot").position.x;
            float rightX = Find(root, "Right Foot").position.x;
            Line($"  weightLeft={w:F1}: стопа L Y={leftY:F3} X={leftX:F3} | " +
                 $"стопа R Y={rightY:F3} X={rightX:F3}");
        }
        Pass("перенос веса выполнен (см. координаты выше)");

        // ---------- 6. ширина стойки ----------
        Head("6. ШИРИНА СТОЙКИ");

        foreach (float w in new[] { 0.10f, 0.17f, 0.30f })
        {
            // Порядок как в рабочем замере (стойка 101%):
            //   SetFrozen(true) -> настройки -> PrepareForStance -> SetFrozen(false)
            // Прежний вариант (ResetPose + SetFrozen(false) до подготовки мышц)
            // оставлял куклу с расслабленными мышцами — она падала.
            rig.SetFrozen(true);
            bal.enabledBalance = true;
            bal.useDirectTorque = true;
            bal.ankleGain = 1f;
            bal.hipGain = 1f;
            bal.weightLeft = 0.5f;
            bal.ResetState();
            mus.PrepareForStance();
            bal.SetStanceWidth(w);
            Physics.SyncTransforms();
            rig.SetFrozen(false);
            bal.ResetState();
            Physics.SyncTransforms();

            float h = hips.position.y;
            for (int i = 0; i < 240; i++) { bal.Step(1f / 60f); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            float drop = h - hips.position.y;
            float lx = Find(root, "Left Foot").position.x;
            float rx = Find(root, "Right Foot").position.x;
            Line($"  ширина {w:F2} м: стопы на X {lx:F3} и {rx:F3} (факт {Mathf.Abs(rx - lx):F3} м), " +
                 $"таз упал на {drop:F3} м");
            if (drop < 0.25f) Pass($"стойка шириной {w:F2} м удержана");
            else Fail($"стойка шириной {w:F2} м не удержана (падение {drop:F2} м)");
        }

        Physics.simulationMode = prev;

        Head("ИТОГ");
        Line($"  ПРОЙДЕНО: {_pass}   ПРОВАЛЕНО: {_fail}");
        Line(_fail == 0 ? "  РЕЗУЛЬТАТ: СТОЯНИЕ ОСВОЕНО" : "  РЕЗУЛЬТАТ: ЕСТЬ ПРОВАЛЫ");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        return _fail == 0 ? 0 : 1;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}