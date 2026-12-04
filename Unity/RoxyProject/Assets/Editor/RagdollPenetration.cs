using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАМЕР ПРОНИКНОВЕНИЯ КОЛЛАЙДЕРОВ.
///
/// Проверяет, входят ли части тела друг в друга, и меряет ГЛУБИНУ в метрах.
///
/// Пары делятся на два класса:
///   СОСЕДИ (родитель-ребёнок, братья, расстояние 1-2 по цепочке) — коллайдеры
///   перекрываются всегда, это норма рэгдолла, иначе суставы не собрать.
///   ДАЛЬНИЕ (всё остальное) — пересекаться не должны: это и есть «рука в торсе».
///
/// Основной критерий — по СКЕЛЕТУ: минимальное расстояние между костями
/// в метрах и число пар, которые физически пересекаются.
/// </summary>
public static class RagdollPenetration
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/ragdoll_penetration.log";

    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }
    static void Head(string s) { Line(""); Line("== " + s + " =="); }

    [MenuItem("Roxy/Замер проникновения коллайдеров")]
    public static void Run()
    {
        int code = RunInternal(false);
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    /// <summary>С замерами после падения.</summary>
    public static void RunAfterFall()
    {
        int code = RunInternal(true);
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static int RunInternal(bool simulateFall)
    {
        R.Clear();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("ROXY_MASTER не найден"); return 1; }

        var rig = root.GetComponent<RagdollRig>();
        if (rig == null) { Line("нет RagdollRig"); return 1; }
        rig.EnsureInit();

        Line($"# ПРОНИКНОВЕНИЕ КОЛЛАЙДЕРОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"сцена: {ScenePath}");
        Line($"тел: {rig.bodies.Length}   шарниров: {rig.joints.Length}");
        bool selfCol = !Physics.GetIgnoreLayerCollision(RoxyStage15.RagdollLayer, RoxyStage15.RagdollLayer);
        Line($"самоколлизии слоя {RoxyStage15.RagdollLayer}: {(selfCol ? "ВКЛЮЧЕНЫ" : "ВЫКЛЮЧЕНЫ")}");

        if (simulateFall)
        {
            Head("0. ПАДЕНИЕ");
            rig.EnsureInit();
            var prev = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            rig.SetFrozen(false);
            Physics.SyncTransforms();
            for (int i = 0; i < 240; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            Physics.simulationMode = prev;
            var hips = rig.pelvis;
            Line($"  таз после падения: Y={hips.position.y:F3}");
        }

        // ---------- 1. пересечения коллайдеров ----------
        Head("1. ПЕРЕСЕЧЕНИЯ КОЛЛАЙДЕРОВ (дальние пары)");
        var bones = rig.bodies.Where(b => b != null).Select(b => b.transform).ToList();
        var depth = new Dictionary<Transform, int>();
        foreach (var t in bones) depth[t] = Depth(t, root.transform);

        int checkedPairs = 0, overlapping = 0, ignoredPairs = 0;
        float worstOverlap = 0f;
        string worstPair = "-";
        var worstList = new List<(string pair, float pen)>();

        for (int i = 0; i < bones.Count; i++)
        {
            for (int j = i + 1; j < bones.Count; j++)
            {
                var a = bones[i]; var b = bones[j];
                int chain = ChainDistance(a, b);
                if (chain <= 2) continue;      // соседи по цепочке — норм

                var ca = a.GetComponent<Collider>();
                var cb = b.GetComponent<Collider>();
                if (ca == null || cb == null) continue;

                // пары, которым физика намеренно не даёт сталкиваться (соседи
                // по цепочке и вложенные изначально), не считаем нарушением
                if (rig.IsPairIgnored(ca, cb)) { ignoredPairs++; continue; }

                checkedPairs++;

                float pen = Penetration(ca, cb);
                if (pen > 0.001f)
                {
                    overlapping++;
                    if (pen > worstOverlap) { worstOverlap = pen; worstPair = $"{a.name} ↔ {b.name}"; }
                    worstList.Add(($"{a.name} ↔ {b.name}", pen));
                }
            }
        }

        Line($"  проверено дальних пар: {checkedPairs}  (исключено намеренно: {ignoredPairs})");
        Line($"  пересекаются: {overlapping} ({100f * overlapping / Mathf.Max(1, checkedPairs):F2}%)");
        Line($"  самая глубокая пара: {worstPair} — {worstOverlap:F4} м");

        var top = worstList.OrderByDescending(x => x.pen).Take(12).ToList();
        if (top.Count > 0)
        {
            Line("  худшие пары:");
            foreach (var t in top) Line($"    {t.pen:F4} м  {t.pair}");
        }

        // ---------- 2. проникновение в торс ----------
        Head("2. КОНЕЧНОСТИ В ТОРСЕ");
        string[] torso = { "Hips", "Spine", "Chest" };
        string[] limbs = { "Left Hand", "Right Hand", "Left Elbow", "Right Elbow",
                           "Left Foot", "Right Foot", "Left Knee", "Right Knee",
                           "Head", "Left Ear", "Right Ear" };
        foreach (var limb in limbs)
        {
            var lb = Find(root, limb);
            if (lb == null) continue;
            var lc = lb.GetComponent<Collider>();
            if (lc == null) continue;

            float best = 0f; string inWhat = "-";
            foreach (var tn in torso)
            {
                var tb = Find(root, tn);
                if (tb == null) continue;
                var tc = tb.GetComponent<Collider>();
                if (tc == null) continue;
                float p = Penetration(lc, tc);
                if (p > best) { best = p; inWhat = tn; }
            }
            if (best > 0.005f)
                Line($"  {limb,-12} входит в {inWhat,-6} на {best:F4} м");
        }

        // ---------- 3. минимальные расстояния между костями ----------
        Head("3. МИНИМАЛЬНЫЕ РАССТОЯНИЯ МЕЖДУ КОСТЯМИ");
        float minDist = float.MaxValue; string minPair = "-";
        int closePairs = 0;
        for (int i = 0; i < bones.Count; i++)
        {
            for (int j = i + 1; j < bones.Count; j++)
            {
                var a = bones[i]; var b = bones[j];
                if (ChainDistance(a, b) <= 1) continue;
                float d = Vector3.Distance(a.position, b.position);
                if (d < minDist) { minDist = d; minPair = $"{a.name} ↔ {b.name}"; }
                if (d < 0.01f) closePairs++;
            }
        }
        Line($"  минимальное расстояние между несмежными костями: {minDist:F5} м ({minPair})");
        Line($"  пар ближе 1 см: {closePairs}");

        // ---------- 4. вердикт ----------
        Head("ВЕРДИКТ");
        bool ok = true;
        if (!selfCol)
        {
            Line("  ВНИМАНИЕ: самоколлизии ВЫКЛЮЧЕНЫ — тела проходят друг сквозь друга.");
            Line("  Это осознанное состояние текущей сборки.");
            ok = false;
        }
        if (overlapping > 0)
        {
            Line($"  ПРОНИКНОВЕНИЕ: {overlapping} дальних пар пересекаются, худшее {worstOverlap:F4} м.");
            ok = false;
        }
        if (ok) Line("  ПРОНИКНОВЕНИЙ НЕ ОБНАРУЖЕНО.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        return ok ? 0 : 1;
    }

    /// <summary>Замер на нескольких падениях со случайным начальным толчком.</summary>
    public static void RunTrials()
    {
        int code = RunTrialsInternal(5);
        if (UnityEngine.Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static int RunTrialsInternal(int trials)
    {
        R.Clear();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("ROXY_MASTER не найден"); return 1; }
        var rig = root.GetComponent<RagdollRig>();
        if (rig == null) { Line("нет RagdollRig"); return 1; }
        rig.EnsureInit();

        Line($"# ПРОНИКНОВЕНИЕ: {trials} ПАДЕНИЙ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        bool selfCol = !Physics.GetIgnoreLayerCollision(RoxyStage15.RagdollLayer, RoxyStage15.RagdollLayer);
        Line($"самоколлизии: {(selfCol ? "ВКЛЮЧЕНЫ" : "ВЫКЛЮЧЕНЫ")}");

        var prev = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;

        var allWorst = new List<float>();
        int grandOverlap = 0, grandChecked = 0;

        for (int trial = 0; trial < trials; trial++)
        {
            rig.ResetPose();
            rig.EnsureInit();
            Physics.SyncTransforms();

            // случайный толчок, чтобы падения не были одинаковыми
            var rnd = new System.Random(1000 + trial);
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                rb.isKinematic = false;
                rb.linearVelocity = new Vector3(
                    (float)(rnd.NextDouble() - 0.5) * 1.2f,
                    (float)(rnd.NextDouble() - 0.5) * 0.6f,
                    (float)(rnd.NextDouble() - 0.5) * 1.2f);
                rb.angularVelocity = new Vector3(
                    (float)(rnd.NextDouble() - 0.5) * 1.5f,
                    (float)(rnd.NextDouble() - 0.5) * 1.5f,
                    (float)(rnd.NextDouble() - 0.5) * 1.5f);
            }

            for (int i = 0; i < 300; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }

            var (overlap, checkedP, worst, worstPair) = MeasureOnce(rig, root);
            grandOverlap += overlap; grandChecked += checkedP;
            allWorst.Add(worst);
            Line($"  прогон {trial + 1}: таз Y={rig.pelvis.position.y:F3}, " +
                 $"пересечений {overlap}, худшее {worst:F4} м ({worstPair})");
        }

        Physics.simulationMode = prev;

        Head("ИТОГ");
        Line($"  проверено пар всего: {grandChecked}");
        Line($"  пересечений всего: {grandOverlap} ({100f * grandOverlap / Mathf.Max(1, grandChecked):F3}%)");
        Line($"  худшее проникновение: {allWorst.Max():F4} м");
        Line($"  среднее по прогонам: {allWorst.Average():F4} м");

        bool ok = allWorst.Max() < 0.02f;
        Line(ok ? "  РЕЗУЛЬТАТ: проникновение в пределах 2 см" : "  РЕЗУЛЬТАТ: есть проникновение глубже 2 см");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        return ok ? 0 : 1;
    }

    static (int overlap, int checkedPairs, float worst, string worstPair) MeasureOnce(RagdollRig rig, GameObject root)
    {
        var bones = rig.bodies.Where(b => b != null).Select(b => b.transform).ToList();
        int checkedPairs = 0, overlapping = 0;
        float worst = 0f; string worstPair = "-";

        for (int i = 0; i < bones.Count; i++)
        {
            for (int j = i + 1; j < bones.Count; j++)
            {
                var a = bones[i]; var b = bones[j];
                if (ChainDistance(a, b) <= 2) continue;
                var ca = a.GetComponent<Collider>();
                var cb = b.GetComponent<Collider>();
                if (ca == null || cb == null) continue;
                if (rig.IsPairIgnored(ca, cb)) continue;
                checkedPairs++;

                float pen = Penetration(ca, cb);
                if (pen > 0.001f)
                {
                    overlapping++;
                    if (pen > worst) { worst = pen; worstPair = $"{a.name} ↔ {b.name}"; }
                }
            }
        }
        return (overlapping, checkedPairs, worst, worstPair);
    }

    // ==================================================================

    static int Depth(Transform t, Transform root)
    {
        int d = 0;
        var p = t;
        while (p != null && p != root) { d++; p = p.parent; }
        return d;
    }

    /// <summary>Расстояние по цепочке костей (вверх до общего предка).</summary>
    static int ChainDistance(Transform a, Transform b)
    {
        var set = new Dictionary<Transform, int>();
        int d = 0;
        for (var t = a; t != null; t = t.parent) set[t] = d++;

        int up = 0;
        for (var t = b; t != null; t = t.parent)
        {
            if (set.TryGetValue(t, out int da)) return da + up;
            up++;
        }
        return 999;
    }

    /// <summary>Глубина взаимного проникновения двух коллайдеров в метрах (0 = нет).</summary>
    static float Penetration(Collider a, Collider b)
    {
        if (a == null || b == null) return 0f;
        if (!a.enabled || !b.enabled) return 0f;
        if (a.bounds.Intersects(b.bounds) == false) return 0f;

        if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation,
                                       b, b.transform.position, b.transform.rotation,
                                       out Vector3 dir, out float dist))
            return dist;
        return 0f;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}
