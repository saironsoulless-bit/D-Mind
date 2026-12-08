using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// С ЧЕМ СТАЛКИВАЕТСЯ ПРАВАЯ НОГА.
///
/// ЗАМЕР (right_leg_diag): без коллайдеров правой ноги угол +25° растёт
/// с 8.6° до 48.9° (+40.2°). Значит коллайдеры блокируют вращение.
/// Параметры, массы, геометрия и оси у левой и правой ИДЕНТИЧНЫ.
///
/// Вопрос: с ЧЕМ именно сталкивается правая нога?
///
/// Метод: в момент, когда сустав уже упёрся (после 2 с удержания цели),
/// берём все коллайдеры правой ноги и через Physics.OverlapBox по их
/// границам находим ВСЕ пересечения. Исключаем собственную цепочку.
/// То же для левой — сравнить.
///
/// НИЧЕГО НЕ МЕНЯЕТ. Отключения коллайдеров временные, внутри замера.
/// </summary>
public static class RoxyLegContact
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/leg_contact.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    const int SETTLE = 30;
    const int DRIVE = 120;

    static RagdollRig rig;
    static RoxyMuscles mus;
    static Transform root;

    [MenuItem("Roxy/С чем сталкивается нога")]
    public static void Run()
    {
        R.Clear();
        Line($"# КОНТАКТЫ НОГ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        root = GameObject.Find("ROXY_MASTER").transform;
        rig = root.GetComponent<RagdollRig>();
        mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();
        foreach (var d in UnityEngine.Object.FindObjectsByType<RoxyDriver>(FindObjectsSortMode.None))
            d.enabled = false;
        rig.SetFrozen(false);
        mus.RestoreAll();
        Physics.SyncTransforms();

        var prb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        if (prb != null) prb.isKinematic = true;

        // ============ ПУНКТ 1: ПЕРЕСЕЧЕНИЯ ПРИ УПОРЕ ============
        Line("================ ПУНКТ 1: ПЕРЕСЕЧЕНИЯ ПРИ ПОВОРОТЕ +25° ================");
        Line("");

        var leftHits = HoldAndFindOverlaps("Left leg", "Left Knee", "Left Foot", "Left Toe");
        var rightHits = HoldAndFindOverlaps("Right leg", "Right Knee", "Right Foot", "Right Toe");

        // ============ ПУНКТ 2: ТАБЛИЦА ============
        Line("================ ПУНКТ 2: ТАБЛИЦА ПЕРЕСЕЧЕНИЙ ================");
        Line("");
        Line($"{"Сторона",-8} | {"Объект пересечения",-32} | {"Слой",4} | {"Тип",-16} | {"Часть Roxy",-10} | позиция");
        Line("---------|----------------------------------|------|------------------|------------|-----------------------");

        bool anyLeft = false, anyRight = false;
        foreach (var h in leftHits)
        {
            Line($"  {"Left",-6} | {h.name,-32} | {h.layer,4} | {h.type,-16} | {h.isRoxy,-10} | " +
                 $"({h.pos.x,6:F3},{h.pos.y,6:F3},{h.pos.z,6:F3})");
            anyLeft = true;
        }
        foreach (var h in rightHits)
        {
            Line($"  {"Right",-6} | {h.name,-32} | {h.layer,4} | {h.type,-16} | {h.isRoxy,-10} | " +
                 $"({h.pos.x,6:F3},{h.pos.y,6:F3},{h.pos.z,6:F3})");
            anyRight = true;
        }
        if (!anyLeft) Line("  Left  | (пересечений нет)");
        if (!anyRight) Line("  Right | (пересечений нет)");
        Line("");

        // ============ ПУНКТ 3: ГИПОТЕЗА «ПРАВАЯ УПИРАЕТСЯ В ЛЕВУЮ» ============
        Line("================ ПУНКТ 3: ПРАВАЯ УПИРАЕТСЯ В ЛЕВУЮ? ================");
        Line("");

        float baseR = Measure("Right leg", "Right Foot", +25f);
        Line($"  база (все коллайдеры): угол {baseR:F1}°");

        // отключить коллайдеры ЛЕВОЙ ноги
        var leftCols = CollectColliders("Left leg", "Left Knee", "Left Foot", "Left Toe");
        var savedL = SaveAndDisable(leftCols);
        Physics.SyncTransforms();

        float noLeftR = Measure("Right leg", "Right Foot", +25f);
        Line($"  коллайдеры ЛЕВОЙ ноги отключены: угол {noLeftR:F1}°  " +
             $"прирост {noLeftR - baseR:+0.0;-0.0}°");

        Restore(leftCols, savedL);
        Physics.SyncTransforms();
        Line("  коллайдеры левой ВКЛЮЧЕНЫ обратно");
        Line("");

        bool leftIsCause = (noLeftR - baseR) > 5f;
        Line($"  ВЕРДИКТ: {(leftIsCause ? "ДА, правая упирается в ЛЕВУЮ" : "НЕТ, левая ни при чём")}");
        Line("");

        // ============ ПУНКТ 4: ТОРС / ДЕКОР ============
        Line("================ ПУНКТ 4: ТОРС / ДЕКОР? ================");
        Line("");

        float torsoGain = 0f;
        if (!leftIsCause)
        {
            var torsoCols = CollectColliders("Spine", "Chest", "Hips");
            var savedT = SaveAndDisable(torsoCols);
            Physics.SyncTransforms();
            float noTorsoR = Measure("Right leg", "Right Foot", +25f);
            torsoGain = noTorsoR - baseR;
            Line($"  коллайдеров торса отключено: {torsoCols.Count}");
            Line($"  угол {noTorsoR:F1}°  прирост {torsoGain:+0.0;-0.0}°");
            Restore(torsoCols, savedT);
            Physics.SyncTransforms();
            Line("  коллайдеры торса ВКЛЮЧЕНЫ обратно");
            Line($"  ВЕРДИКТ: {(torsoGain > 5f ? "ДА, торс мешает" : "НЕТ, торс ни при чём")}");
        }
        else
        {
            Line("  пропущено: причина уже найдена в пункте 3");
        }
        Line("");

        // ============ ПУНКТ 5: ВЫВОД ============
        Line("================ ПУНКТ 5: ВЫВОД ================");
        Line("");
        Line($"  правая: база {baseR:F1}°");
        Line($"  без коллайдеров левой: {noLeftR:F1}° (прирост {noLeftR - baseR:+0.0;-0.0}°)");
        if (!leftIsCause) Line($"  без коллайдеров торса: прирост {torsoGain:+0.0;-0.0}°");
        Line("");

        if (leftIsCause)
            Line("  ПРИЧИНА: правая нога упирается в ЛЕВУЮ ногу.");
        else if (torsoGain > 5f)
            Line("  ПРИЧИНА: правая нога упирается в ТОРС.");
        else
            Line("  ПРИЧИНА: ни левая, ни торс. Смотреть декор (хвост, волосы, юбка) — по таблице пункта 2.");

        Line("");
        Line("  Ничего не изменено постоянно. Ждём решения.");

        Finish();
    }

    // ------------------------------------------------------------------
    struct Hit
    {
        public string name, type, isRoxy;
        public int layer;
        public Vector3 pos;
    }

    static List<Hit> HoldAndFindOverlaps(string hip, string knee, string foot, string toe)
    {
        // привести сустав в упор
        var ht = Find(hip); var ft = Find(foot);
        if (ht == null || ft == null) return new List<Hit>();
        var j = ht.GetComponent<ConfigurableJoint>();

        Neutral(ht, j);
        // ВАЖНО: захватить опорную позу ПОСЛЕ Neutral, иначе delta считается
        // от identity и даёт абсолютный угол (−156°) вместо прироста.
        Quaternion rest = ht.localRotation;

        j.targetRotation = Quaternion.AngleAxis(25f, j.axis.normalized);
        Physics.SyncTransforms();
        for (int s = 0; s < DRIVE; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        Quaternion delta = ht.localRotation * Quaternion.Inverse(rest);
        float gotAng = 2f * Mathf.Atan2(
            Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), j.axis.normalized),
            delta.w) * Mathf.Rad2Deg;
        if (gotAng > 180f) gotAng -= 360f;
        if (gotAng < -180f) gotAng += 360f;
        Line($"  [{hip}] +25° -> достигнуто {gotAng:F1}°, ищем пересечения...");

        // собрать коллайдеры этой ноги и найти пересечения
        var own = CollectColliders(hip, knee, foot, toe);
        var ownSet = new HashSet<Collider>(own);
        var hits = new List<Hit>();
        var seen = new HashSet<Collider>();

        foreach (var c in own)
        {
            if (c == null || !c.enabled) continue;
            var b = c.bounds;
            // OverlapBox по границам коллайдера
            var found = Physics.OverlapBox(b.center, b.extents * 1.02f,
                                            Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            foreach (var o in found)
            {
                if (o == null || ownSet.Contains(o)) continue;
                if (!seen.Add(o)) continue;

                var rb = o.attachedRigidbody;
                bool isRoxy = rb != null && rb.GetComponentInParent<RagdollRig>() != null;

                hits.Add(new Hit
                {
                    name = PathOf(o.transform),
                    type = o.GetType().Name.Replace("Collider", ""),
                    layer = o.gameObject.layer,
                    isRoxy = isRoxy ? "да" : "декор",
                    pos = o.bounds.center,
                });
            }
        }

        Line($"  [{hip}] найдено пересечений: {hits.Count}");
        return hits;
    }

    static float Measure(string hip, string foot, float target)
    {
        var ht = Find(hip); var ft = Find(foot);
        if (ht == null || ft == null) return 0f;
        var j = ht.GetComponent<ConfigurableJoint>();

        Neutral(ht, j);
        Quaternion rest = ht.localRotation;   // опорная поза ПОСЛЕ Neutral

        j.targetRotation = Quaternion.AngleAxis(target, j.axis.normalized);
        Physics.SyncTransforms();
        for (int s = 0; s < DRIVE; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

        Quaternion delta = ht.localRotation * Quaternion.Inverse(rest);
        float a = 2f * Mathf.Atan2(
            Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), j.axis.normalized),
            delta.w) * Mathf.Rad2Deg;
        if (a > 180f) a -= 360f;
        if (a < -180f) a += 360f;
        return a;
    }

    static void Neutral(Transform bone, ConfigurableJoint j)
    {
        mus.RelaxAll();
        j.targetRotation = Quaternion.identity;
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int s = 0; s < SETTLE; s++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic)
            { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        string group = RoxyMuscles.GroupOf(bone.name) ?? "hip";
        var d = j.slerpDrive;
        if (d.positionSpring < 1f)
        {
            d.positionSpring = RoxyMuscles.SpringFor(group);
            d.positionDamper = RoxyMuscles.DamperFor(group);
            d.maximumForce = RoxyMuscles.ForceFor(group);
            j.slerpDrive = d;
        }
        j.rotationDriveMode = RotationDriveMode.Slerp;
        Physics.SyncTransforms();
    }

    static List<Collider> CollectColliders(params string[] names)
    {
        var res = new List<Collider>();
        foreach (var n in names)
        {
            var t = Find(n);
            if (t == null) continue;
            res.AddRange(t.GetComponents<Collider>());
        }
        return res;
    }

    static List<bool> SaveAndDisable(List<Collider> cols)
    {
        var s = new List<bool>();
        foreach (var c in cols) { s.Add(c != null && c.enabled); if (c != null) c.enabled = false; }
        return s;
    }

    static void Restore(List<Collider> cols, List<bool> saved)
    {
        for (int i = 0; i < cols.Count && i < saved.Count; i++)
            if (cols[i] != null) cols[i].enabled = saved[i];
    }

    static string PathOf(Transform t)
    {
        var sb = new StringBuilder(t.name);
        var p = t.parent;
        int guard = 0;
        while (p != null && guard++ < 3)
        {
            sb.Insert(0, p.name + "/");
            p = p.parent;
        }
        return sb.ToString();
    }

    static Transform Find(string name)
    {
        foreach (var b in rig.bones) if (b != null && b.name == name) return b;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}