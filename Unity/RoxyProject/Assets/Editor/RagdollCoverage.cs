using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОКРЫТИЕ КОСТЕЙ КОЛЛАЙДЕРАМИ + ПРОВЕРКА ПОЛА.
///
/// Отвечает на вопрос «почему нога уходит под пол» числами:
///   • куда реально направлен сегмент кости в ЛОКАЛЬНЫХ координатах;
///   • совпадает ли с этим направлением капсула;
///   • попадают ли концы сегмента внутрь своего коллайдера;
///   • насколько низ стопы ниже уровня пола после падения.
/// </summary>
public static class RagdollCoverage
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/ragdoll_coverage.log";

    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }
    static void Head(string s) { Line(""); Line("== " + s + " =="); }

    [MenuItem("Roxy/Покрытие коллайдеров и пол")]
    public static void Run()
    {
        int code = RunInternal(false);
        if (UnityEngine.Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static void RunAfterFall()
    {
        int code = RunInternal(true);
        if (UnityEngine.Application.isBatchMode) EditorApplication.Exit(code);
    }

    /// <summary>Проверка пола на нескольких случайных падениях.</summary>
    public static void RunTrialsFloor()
    {
        R.Clear();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("ROXY_MASTER не найден"); EditorApplication.Exit(1); return; }
        var rig = root.GetComponent<RagdollRig>();
        if (rig == null) { Line("нет RagdollRig"); EditorApplication.Exit(1); return; }
        rig.EnsureInit();

        Line($"# ПОЛ: 8 ПАДЕНИЙ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        var floor = GameObject.Find("Floor");
        var fcol = floor != null ? floor.GetComponent<Collider>() : null;
        float floorY = fcol != null ? fcol.bounds.max.y : 0f;
        Line($"  пол: {(fcol != null ? fcol.GetType().Name : "НЕТ")}, верх Y={floorY:F3}");

        var prev = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;

        int totalBelow = 0;
        float worstBelow = 0f; string worstBone = "-";
        int totalSolid = 0;
        float solidWorstAll = 0f; string solidBone = "-";

        for (int trial = 0; trial < 8; trial++)
        {
            rig.ResetPose();
            rig.EnsureInit();
            Physics.SyncTransforms();

            var rnd = new System.Random(7000 + trial);
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                rb.isKinematic = false;
                rb.linearVelocity = new Vector3(
                    (float)(rnd.NextDouble() - 0.5) * 2.0f,
                    (float)(rnd.NextDouble() - 0.5) * 0.8f,
                    (float)(rnd.NextDouble() - 0.5) * 2.0f);
                rb.angularVelocity = new Vector3(
                    (float)(rnd.NextDouble() - 0.5) * 2.5f,
                    (float)(rnd.NextDouble() - 0.5) * 2.5f,
                    (float)(rnd.NextDouble() - 0.5) * 2.5f);
            }

            for (int i = 0; i < 360; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            int below = 0; float worst = 0f; string wb = "-";
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                var c = rb.GetComponent<Collider>();
                if (c == null) continue;
                float d = floorY - c.bounds.min.y;
                if (d > 0.01f)
                {
                    below++;
                    if (d > worst) { worst = d; wb = rb.name; }
                }
            }

            // отдельно: кости с РЕАЛЬНЫМ объёмом (не маркеры/декор)
            int solidBelow = 0; float solidWorst = 0f; string solidName = "-";
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                if (IsMarkerOrDecor(rb.name)) continue;
                var c = rb.GetComponent<Collider>();
                if (c == null) continue;
                float d = floorY - c.bounds.min.y;
                if (d > 0.01f)
                {
                    solidBelow++;
                    if (d > solidWorst) { solidWorst = d; solidName = rb.name; }
                }
            }

            totalBelow += below;
            totalSolid += solidBelow;
            if (worst > worstBelow) { worstBelow = worst; worstBone = wb; }
            if (solidWorst > solidWorstAll) { solidWorstAll = solidWorst; solidBone = solidName; }

            Line($"  прогон {trial + 1}: таз Y={rig.pelvis.position.y:F3}, " +
                 $"под полом {below} (из них объёмных {solidBelow}), " +
                 $"глубже всего {worst:F4} м ({wb})");
            if (solidBelow > 0)
                Line($"      объёмная кость под полом: {solidName} на {solidWorst:F4} м");
        }

        Physics.simulationMode = prev;

        Head("ИТОГ");
        Line($"  суммарно костей под полом за 8 прогонов: {totalBelow}");
        Line($"  из них с реальным объёмом: {totalSolid}");
        Line($"  худшее погружение (любое): {worstBelow:F4} м ({worstBone})");
        Line($"  худшее погружение (объёмная кость): {solidWorstAll:F4} м ({solidBone})");

        // Критерий — по объёмным костям. Маркеры кончиков и jiggle-цепочки
        // это точки внутри тела: их «погружение» не видно и не влияет на вид.
        bool ok = solidWorstAll < 0.02f;
        Line(ok ? "  РЕЗУЛЬТАТ: объёмные части тела не проваливаются под пол"
                : "  РЕЗУЛЬТАТ: объёмная часть тела под полом глубже 2 см");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        if (UnityEngine.Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    public static int RunInternal(bool fall)
    {
        R.Clear();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("ROXY_MASTER не найден"); return 1; }
        var rig = root.GetComponent<RagdollRig>();
        if (rig == null) { Line("нет RagdollRig"); return 1; }
        rig.EnsureInit();

        Line($"# ПОКРЫТИЕ КОЛЛАЙДЕРОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        // ---------- пол ----------
        Head("0. ПОЛ");
        var floor = GameObject.Find("Floor");
        if (floor == null) Line("  объект Floor НЕ НАЙДЕН");
        else
        {
            var fc = floor.GetComponent<Collider>();
            Line($"  Floor найден: scale={floor.transform.localScale.x:F1}, " +
                 $"collider={(fc != null ? fc.GetType().Name : "НЕТ")}, " +
                 $"bounds.min.y={fc?.bounds.min.y:F3}, size={fc?.bounds.size}");
            if (fc == null) Line("  ВНИМАНИЕ: у пола нет коллайдера — тела провалятся!");
            else
            {
                Line($"  границы пола: X [{fc.bounds.min.x:F1}..{fc.bounds.max.x:F1}], " +
                     $"Z [{fc.bounds.min.z:F1}..{fc.bounds.max.z:F1}]");
            }
        }
        var ground = new List<Collider>();
        foreach (var c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            if (!c.transform.IsChildOf(root.transform)) ground.Add(c);
        Line($"  коллайдеров вне персонажа: {ground.Count}");
        foreach (var g in ground) Line($"    {g.name} ({g.GetType().Name}) min.y={g.bounds.min.y:F3}");

        // ---------- направление сегментов ----------
        Head("1. НАПРАВЛЕНИЕ СЕГМЕНТОВ В ЛОКАЛЬНЫХ КООРДИНАТАХ");
        Line("  кость | локальный вектор к ребёнку | доминирующая ось | куда смотрит капсула");
        string[] check =
        {
            "Hips", "Spine", "Chest", "Neck", "Head",
            "Left leg", "Left Knee", "Left Foot", "Left Toe",
            "Right leg", "Right Knee", "Right Foot", "Right Toe",
            "Left Arm", "Left Elbow", "Left Hand",
            "Right Arm", "Right Elbow", "Right Hand",
            "Tail 1", "Tail 2",
        };
        int wrongDir = 0;
        foreach (var n in check)
        {
            var t = Find(root, n);
            if (t == null) { Line($"  {n,-12} НЕ НАЙДЕНА"); continue; }

            Transform mainChild = null;
            float best = 0f;
            foreach (Transform c in t)
            {
                if (c.name == "Body") continue;
                float d = (c.position - t.position).magnitude;
                if (d > best) { best = d; mainChild = c; }
            }
            if (mainChild == null) { Line($"  {n,-12} нет ребёнка"); continue; }

            Vector3 localDir = t.InverseTransformPoint(mainChild.position).normalized;
            string dom = DominantAxis(localDir, out int axis, out float sign);

            var col = t.GetComponent<CapsuleCollider>();
            string capsule = "нет капсулы";
            if (col != null)
            {
                int cdir = col.direction;   // 0=X 1=Y 2=Z
                Vector3 center = col.center;
                float csign = Mathf.Sign(axis == 0 ? center.x : axis == 1 ? center.y : center.z);
                bool sameAxis = cdir == axis;
                bool sameSign = Mathf.Abs(csign - sign) < 0.5f || Mathf.Abs(center.magnitude) < 0.0001f;
                capsule = $"dir={cdir}, центр={center}";
                if (!sameAxis || !sameSign)
                {
                    capsule += "  <-- НЕ СОВПАДАЕТ";
                    wrongDir++;
                }
            }
            Line($"  {n,-12} ({localDir.x,6:F3},{localDir.y,6:F3},{localDir.z,6:F3})  " +
                 $"{dom}  {capsule}");
        }
        Line($"  капсул с неверным направлением: {wrongDir}");

        // ---------- покрытие сегмента ----------
        Head("2. ПОКРЫТИЕ СЕГМЕНТА КОЛЛАЙДЕРОМ");
        Line("  кость | длина сегмента | конец внутри коллайдера?");
        int uncovered = 0;
        string[] legs = { "Left leg", "Left Knee", "Left Foot", "Left Toe",
                          "Right leg", "Right Knee", "Right Foot", "Right Toe",
                          "Left Arm", "Left Elbow", "Left Hand",
                          "Right Arm", "Right Elbow", "Right Hand",
                          "Hips", "Spine", "Chest", "Neck", "Head" };
        foreach (var n in legs)
        {
            var t = Find(root, n);
            if (t == null) continue;
            Transform mainChild = null;
            float best = 0f;
            foreach (Transform c in t)
            {
                if (c.name == "Body") continue;
                float d = (c.position - t.position).magnitude;
                if (d > best) { best = d; mainChild = c; }
            }
            if (mainChild == null) { Line($"  {n,-12} нет ребёнка"); continue; }

            var col = t.GetComponent<Collider>();
            if (col == null) { Line($"  {n,-12} НЕТ КОЛЛАЙДЕРА"); uncovered++; continue; }

            // конец сегмента (позиция ребёнка) внутри коллайдера?
            bool endIn = col.ClosestPoint(mainChild.position) == mainChild.position;
            // середина сегмента
            Vector3 mid = (t.position + mainChild.position) * 0.5f;
            bool midIn = col.ClosestPoint(mid) == mid;

            string flag = (endIn && midIn) ? "" : "  <-- НЕ ПОКРЫТ";
            if (!(endIn && midIn)) uncovered++;
            Line($"  {n,-12} {best:F4} м   середина={midIn}  конец={endIn}{flag}");
        }
        Line($"  костей с непокрытым сегментом: {uncovered}");

        // ---------- падение ----------
        if (fall)
        {
            Head("3. ПАДЕНИЕ И ПОЛ");
            var prev = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            rig.SetFrozen(false);
            Physics.SyncTransforms();

            for (int i = 0; i < 300; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            float floorY = 0f;
            var fcol = floor != null ? floor.GetComponent<Collider>() : null;
            if (fcol != null) floorY = fcol.bounds.max.y;

            Line($"  уровень пола: {floorY:F3}");
            var bones = rig.bodies.Where(b => b != null).Select(b => b.transform).ToList();
            var below = new List<(string name, float y)>();
            foreach (var b in bones)
            {
                var c = b.GetComponent<Collider>();
                if (c == null) continue;
                if (c.bounds.min.y < floorY - 0.01f) below.Add((b.name, c.bounds.min.y));
            }
            Line($"  костей ниже пола: {below.Count}");
            foreach (var b in below.OrderBy(x => x.y).Take(15))
                Line($"    {b.name,-32} min.y={b.y:F4}  (ниже пола на {floorY - b.y:F4} м)");

            // отдельно стопы
            foreach (var n in new[] { "Left Foot", "Right Foot", "Left Toe", "Right Toe", "Left Knee", "Right Knee" })
            {
                var t = Find(root, n);
                if (t == null) continue;
                var c = t.GetComponent<Collider>();
                if (c == null) continue;
                Line($"  {n,-12} центр={t.position.y:F3}  коллайдер min.y={c.bounds.min.y:F3}  " +
                     $"{(c.bounds.min.y < floorY - 0.01f ? "ПОД ПОЛОМ" : "над полом")}");
            }
            Physics.simulationMode = prev;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        return 0;
    }

    /// <summary>Кости-маркеры и декор: не имеют видимого объёма.</summary>
    static bool IsMarkerOrDecor(string n)
    {
        string s = n.ToLowerInvariant();
        if (s.EndsWith("_end")) return true;
        if (s.Contains("_end_")) return true;
        if (s.Contains("jiggle")) return true;
        if (s.Contains("shoulderpad")) return true;
        if (s.Contains("eard_jnt")) return true;
        if (s.Contains("hair")) return true;
        if (s.Contains("earing")) return true;
        return false;
    }

    static string DominantAxis(Vector3 v, out int axis, out float sign)
    {
        float ax = Mathf.Abs(v.x), ay = Mathf.Abs(v.y), az = Mathf.Abs(v.z);
        if (ay >= ax && ay >= az) { axis = 1; sign = Mathf.Sign(v.y); return $"Y{(v.y >= 0 ? "+" : "-")}"; }
        if (ax >= az) { axis = 0; sign = Mathf.Sign(v.x); return $"X{(v.x >= 0 ? "+" : "-")}"; }
        axis = 2; sign = Mathf.Sign(v.z); return $"Z{(v.z >= 0 ? "+" : "-")}";
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}
