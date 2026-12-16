using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАМЕР ПОКРЫТИЯ СТОПЫ ГЕОМЕТРИЕЙ.
///
/// Главный вопрос: покрывает ли коллайдер ВИДИМУЮ геометрию стопы,
/// особенно ПЯТКУ. Кость стопы идёт от лодыжки к носку, а пятка лежит
/// ПОЗАДИ лодыжки — если строить коллайдер только по кости, пятка остаётся
/// без объёма и проваливается в пол.
///
/// Метод: берём вершины меша, у которых доминирующая кость — стопа/палец,
/// и проверяем, попадают ли они внутрь коллайдеров. Считаем «голые» вершины
/// и насколько низко они уходят.
/// </summary>
public static class RagdollFootCheck
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/ragdoll_foot.log";

    static readonly StringBuilder R = new StringBuilder();
    static int _fail, _pass;
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }
    static void Pass(string s) { _pass++; Line($"  [OK]   {s}"); }
    static void Fail(string s) { _fail++; Line($"  [FAIL] {s}"); }
    static void Head(string s) { Line(""); Line("== " + s + " =="); }

    [MenuItem("Roxy/Проверка стоп и пяток")]
    public static void Run()
    {
        int code = RunInternal();
        if (UnityEngine.Application.isBatchMode) EditorApplication.Exit(code);
    }

    /// <summary>
    /// СТОЯЧАЯ ПОЗА: проверка опоры. Это то, на чём будет строиться обучение
    /// стоянию — стопа должна стоять подошвой на полу и не продавливаться.
    /// </summary>
    public static void RunStanding()
    {
        R.Clear();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root != null ? root.GetComponent<RagdollRig>() : null;
        if (root == null || rig == null) { Line("нет сцены/рэгдолла"); EditorApplication.Exit(1); return; }
        rig.EnsureInit();

        Line($"# СТОЯЧАЯ ПОЗА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        var floor = GameObject.Find("Floor");
        var fcol = floor != null ? floor.GetComponent<Collider>() : null;
        float floorY = fcol != null ? fcol.bounds.max.y : 0f;
        Line($"  пол: {(fcol != null ? fcol.GetType().Name : "НЕТ")}, верх Y={floorY:F4}");

        var prev = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;

        Head("1. СТОПЫ В СТОЯЧЕЙ ПОЗЕ (фиксатор включён)");
        foreach (var side in new[] { "Left", "Right" })
        {
            var foot = Find(root, $"{side} Foot");
            var toe = Find(root, $"{side} Toe");
            if (foot == null || toe == null) continue;
            var verts = FootVertsBySkin(root, foot, toe);
            if (verts.Count == 0) continue;
            float minY = verts.Min(v => v.y);
            var fc = foot.GetComponent<Collider>();
            float cMin = fc != null ? fc.bounds.min.y : float.NaN;
            Line($"  {side}: низ меша Y={minY:F4}, низ коллайдера Y={cMin:F4}, " +
                 $"расхождение {cMin - minY:F4} м (вершин {verts.Count})");
            if (Mathf.Abs(cMin - minY) > 0.02f)
                Line($"    ВНИМАНИЕ: коллайдер не совпадает с подошвой");
        }

        Head("2. УСТОЙЧИВОСТЬ: снять фиксатор и подержать 3 с");
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        var hips = Find(root, "Hips");
        Vector3 hipsStart = hips.position;
        var feetStart = new Dictionary<string, Vector3>();
        foreach (var side in new[] { "Left", "Right" })
        {
            var f = Find(root, $"{side} Foot");
            if (f != null) feetStart[side] = f.position;
        }

        // ГЛАВНОЕ ДЛЯ ОБУЧЕНИЯ СТОЯНИЮ: пока кукла в пределах стойки
        // (таз не опустился ниже 15 см от старта), стопа не должна уходить
        // под пол. После полного падения стопа лежит боком — это другой режим.
        float worstWhileStanding = 0f;
        float maxDrift = 0f;
        for (int i = 0; i < 180; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();

            float dropNow = hipsStart.y - hips.position.y;
            if (dropNow < 0.15f)
            {
                foreach (var side in new[] { "Left", "Right" })
                {
                    var foot = Find(root, $"{side} Foot");
                    var toe = Find(root, $"{side} Toe");
                    if (foot == null || toe == null) continue;
                    var vs = FootVertsBySkin(root, foot, toe);
                    if (vs.Count == 0) continue;
                    float minY = vs.Min(v => v.y);
                    float below = floorY - minY;
                    if (below > worstWhileStanding) worstWhileStanding = below;
                }
            }

            foreach (var kv in feetStart)
            {
                var f = Find(root, kv.Key + " Foot");
                if (f == null) continue;
                float d = Vector3.Distance(f.position, kv.Value);
                if (d > maxDrift) maxDrift = d;
            }
        }

        float hipsDrop = hipsStart.y - hips.position.y;
        Line($"  падение таза за 3 с: {hipsDrop:F3} м");
        Line($"  максимальный сдвиг стоп: {maxDrift:F3} м");
        Line($"  худшее погружение подошвы, ПОКА КУКЛА В СТОЙКЕ: {worstWhileStanding:F4} м");
        if (worstWhileStanding < 0.02f)
            Pass($"пока кукла стоит, подошва не проваливается (макс {worstWhileStanding:F4} м)");
        else
            Fail($"в стойке подошва проваливается на {worstWhileStanding:F4} м");

        foreach (var side in new[] { "Left", "Right" })
        {
            var foot = Find(root, $"{side} Foot");
            var toe = Find(root, $"{side} Toe");
            if (foot == null || toe == null) continue;
            var verts = FootVertsBySkin(root, foot, toe);
            if (verts.Count == 0) continue;
            float minY = verts.Min(v => v.y);
            Line($"  {side}: низ стопы после 3 с Y={minY:F4} " +
                 $"{(minY < floorY - 0.01f ? "под полом (кукла уже лежит)" : "на полу")}");
        }
        Physics.simulationMode = prev;

        Head("ВЫВОД");
        Line("  Для обучения стоянию нужна опора на подошву: низ стопы ≈ 0 и не уходит вниз.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog.Replace("foot", "standing"), R.ToString());
        if (UnityEngine.Application.isBatchMode) EditorApplication.Exit(0);
    }

    public static int RunInternal()
    {
        R.Clear();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("ROXY_MASTER не найден"); return 1; }
        var rig = root.GetComponent<RagdollRig>();
        if (rig != null) rig.EnsureInit();

        Line($"# ПРОВЕРКА СТОП  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        // ---------- 1. где пятка относительно костей ----------
        Head("1. ГЕОМЕТРИЯ СТОПЫ ОТНОСИТЕЛЬНО КОСТЕЙ");
        foreach (var side in new[] { "Left", "Right" })
        {
            var foot = Find(root, $"{side} Foot");
            var toe = Find(root, $"{side} Toe");
            var knee = Find(root, $"{side} Knee");
            if (foot == null || toe == null) { Line($"  {side}: кости не найдены"); continue; }

            Line($"  {side}:");
            Line($"    лодыжка (Foot) = ({foot.position.x:F3}, {foot.position.y:F3}, {foot.position.z:F3})");
            Line($"    носок   (Toe)  = ({toe.position.x:F3}, {toe.position.y:F3}, {toe.position.z:F3})");
            if (knee != null)
                Line($"    колено         = ({knee.position.x:F3}, {knee.position.y:F3}, {knee.position.z:F3})");

            Vector3 fwd = (toe.position - foot.position).normalized;
            Line($"    направление стопа→носок: ({fwd.x:F2}, {fwd.y:F2}, {fwd.z:F2})");

            var col = foot.GetComponent<Collider>();
            if (col == null) { Line("    КОЛЛАЙДЕРА НЕТ"); continue; }
            Line($"    коллайдер: {col.GetType().Name}, " +
                 $"center={col.bounds.center}, size={col.bounds.size}");
            Line($"    bounds: X[{col.bounds.min.x:F3}..{col.bounds.max.x:F3}] " +
                 $"Y[{col.bounds.min.y:F3}..{col.bounds.max.y:F3}] " +
                 $"Z[{col.bounds.min.z:F3}..{col.bounds.max.z:F3}]");
        }

        // ---------- 2. вершины меша, принадлежащие стопе ----------
        Head("2. ВЕРШИНЫ СТОПЫ И ИХ ПОКРЫТИЕ КОЛЛАЙДЕРАМИ");
        var allColliders = root.GetComponentsInChildren<Collider>(true)
            .Where(c => c != null && c.enabled).ToList();

        foreach (var side in new[] { "Left", "Right" })
        {
            var foot = Find(root, $"{side} Foot");
            var toe = Find(root, $"{side} Toe");
            if (foot == null || toe == null) continue;

            var footBones = new[] { foot, toe };
            // ближайшие к стопе кости (для отбора вершин)
            var near = new List<Transform>();
            foreach (var b in footBones)
            {
                near.Add(b);
                foreach (Transform c in b) near.Add(c);
            }

            var verts = CollectBoneVertices(root, near, 0.16f);
            Line($"  {side}: вершин рядом со стопой: {verts.Count}");
            if (verts.Count == 0) continue;

            // какие вершины НЕ покрыты ни одним коллайдером
            int bare = 0;
            float lowestBare = float.MaxValue;
            Vector3 lowestBarePos = Vector3.zero;
            var bareSample = new List<Vector3>();

            foreach (var v in verts)
            {
                bool covered = false;
                foreach (var c in allColliders)
                {
                    if (c.ClosestPoint(v) == v) { covered = true; break; }
                }
                if (!covered)
                {
                    bare++;
                    if (v.y < lowestBare) { lowestBare = v.y; lowestBarePos = v; }
                    if (bareSample.Count < 5) bareSample.Add(v);
                }
            }

            float meshMinY = verts.Min(v => v.y);
            Line($"    низ геометрии стопы: Y={meshMinY:F4}");
            Line($"    непокрытых вершин: {bare} из {verts.Count} ({100f * bare / verts.Count:F1}%)");
            if (bare > 0)
            {
                Line($"    самая низкая непокрытая вершина: Y={lowestBare:F4} " +
                     $"({lowestBarePos.x:F3}, {lowestBarePos.y:F3}, {lowestBarePos.z:F3})");
                foreach (var s in bareSample)
                    Line($"      непокрытая: ({s.x:F3}, {s.y:F3}, {s.z:F3})");
            }

            // где пятка: вершины позади лодыжки (против направления стопа→носок)
            var toeT = toe.position;
            var footT = foot.position;
            Vector3 fwd = (toeT - footT).normalized;
            var heel = verts.Where(v => Vector3.Dot(v - footT, fwd) < 0f).ToList();
            Line($"    вершин ПОЗАДИ лодыжки (пятка): {heel.Count}");
            if (heel.Count > 0)
            {
                int heelBare = 0;
                float heelLowest = float.MaxValue;
                foreach (var v in heel)
                {
                    bool covered = allColliders.Any(c => c.ClosestPoint(v) == v);
                    if (!covered) { heelBare++; heelLowest = Mathf.Min(heelLowest, v.y); }
                }
                float heelMinY = heel.Min(v => v.y);
                Line($"    пятка: низ Y={heelMinY:F4}, непокрыто {heelBare} из {heel.Count}");
                if (heelBare > 0)
                    Line($"    САМАЯ НИЗКАЯ НЕПОКРЫТАЯ ТОЧКА ПЯТКИ: Y={heelLowest:F4}");
            }
        }

        // ---------- 3. после падения: пятка ниже пола? ----------
        Head("3. ПАДЕНИЕ: ПОГРУЖЕНИЕ СТОПЫ");
        var prev = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        if (rig != null)
        {
            rig.SetFrozen(false);
            Physics.SyncTransforms();
            for (int i = 0; i < 300; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        }

        var floor = GameObject.Find("Floor");
        var fcol = floor != null ? floor.GetComponent<Collider>() : null;
        float floorY = fcol != null ? fcol.bounds.max.y : 0f;

        foreach (var side in new[] { "Left", "Right" })
        {
            var foot = Find(root, $"{side} Foot");
            var toe = Find(root, $"{side} Toe");
            if (foot == null || toe == null) continue;
            var near = new List<Transform> { foot, toe };
            foreach (Transform c in foot) near.Add(c);

            var verts = CollectBoneVertices(root, near, 0.16f);
            if (verts.Count == 0) continue;
            float minY = verts.Min(v => v.y);
            Line($"  {side}: низ геометрии после падения Y={minY:F4} " +
                 $"{(minY < floorY - 0.01f ? $"ПОД ПОЛОМ на {floorY - minY:F4} м" : "на полу")}");
        }
        Physics.simulationMode = prev;

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        return 0;
    }

    /// <summary>Вершины стопы по ВЕСАМ СКИННИНГА (не по радиусу).</summary>
    static List<Vector3> FootVertsBySkin(GameObject root, Transform foot, Transform toe)
    {
        var result = new List<Vector3>();
        var names = new HashSet<string> { foot.name };
        if (toe != null) names.Add(toe.name);

        foreach (var sm in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (sm == null || !sm.enabled || sm.sharedMesh == null) continue;
            sm.forceMatrixRecalculationPerRender = true;
            var mesh = sm.sharedMesh;
            var bones = sm.bones;
            var weights = mesh.boneWeights;
            if (bones == null || weights == null) continue;

            var wanted = new HashSet<int>();
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && names.Contains(bones[i].name)) wanted.Add(i);
            if (wanted.Count == 0) continue;

            var baked = new Mesh();
            sm.BakeMesh(baked, true);
            var vs = baked.vertices;
            var m = sm.transform.localToWorldMatrix;
            int n = Mathf.Min(vs.Length, weights.Length);
            for (int i = 0; i < n; i++)
            {
                var bw = weights[i];
                int best = -1; float bestW = 0f;
                if (bw.weight0 > bestW) { bestW = bw.weight0; best = bw.boneIndex0; }
                if (bw.weight1 > bestW) { bestW = bw.weight1; best = bw.boneIndex1; }
                if (bw.weight2 > bestW) { bestW = bw.weight2; best = bw.boneIndex2; }
                if (bw.weight3 > bestW) { bestW = bw.weight3; best = bw.boneIndex3; }
                if (best >= 0 && wanted.Contains(best)) result.Add(m.MultiplyPoint3x4(vs[i]));
            }
            UnityEngine.Object.DestroyImmediate(baked);
        }
        return result;
    }

    /// <summary>Вершины меша в мире, ближайшие к указанным костям.</summary>
    static List<Vector3> CollectBoneVertices(GameObject root, List<Transform> bones, float radius)
    {
        var result = new List<Vector3>();
        var set = new HashSet<Transform>(bones);
        var positions = bones.Select(b => b.position).ToArray();

        foreach (var sm in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (sm == null || !sm.enabled) continue;
            sm.forceMatrixRecalculationPerRender = true;
            var baked = new Mesh();
            sm.BakeMesh(baked, true);
            var vs = baked.vertices;
            var m = sm.transform.localToWorldMatrix;

            for (int i = 0; i < vs.Length; i++)
            {
                Vector3 w = m.MultiplyPoint3x4(vs[i]);
                foreach (var p in positions)
                {
                    if ((w - p).sqrMagnitude <= radius * radius) { result.Add(w); break; }
                }
            }
            UnityEngine.Object.DestroyImmediate(baked);
        }
        return result;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}
