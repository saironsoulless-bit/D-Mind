using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАМЕР ГЛАЗ.
///
/// Человеческий глаз вращается ВНУТРИ орбиты вокруг своего центра:
///   горизонталь (отведение/приведение)  ±45–50°
///   вертикаль  (вверх/вниз)            +40 / −50°
///   торсия     (наклон)                ±15–20°
///
/// Проверяем:
///   1. где центр глазного яблока и каков его радиус по мешу;
///   2. совпадает ли точка вращения шарнира с центром сферы —
///      иначе глаз при повороте вылезает из орбиты;
///   3. какие лимиты стоят сейчас;
///   4. остаётся ли глаз в орбите при полном повороте.
/// </summary>
public static class RagdollEyeCheck
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/ragdoll_eyes.log";

    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }
    static void Head(string s) { Line(""); Line("== " + s + " =="); }

    [MenuItem("Roxy/Проверка глаз")]
    public static void Run()
    {
        int code = RunInternal();
        if (UnityEngine.Application.isBatchMode) EditorApplication.Exit(code);
    }

    public static int RunInternal()
    {
        R.Clear();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("ROXY_MASTER не найден"); return 1; }
        var rig = root.GetComponent<RagdollRig>();
        if (rig != null) rig.EnsureInit();

        Line($"# ПРОВЕРКА ГЛАЗ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var head = Find(root, "Head");

        // ---------- 1. геометрия глаза ----------
        Head("1. ГЕОМЕТРИЯ ГЛАЗНОГО ЯБЛОКА");
        foreach (var side in new[] { "Left", "Right" })
        {
            var eye = Find(root, $"{side} EyeBall");
            if (eye == null) { Line($"  {side}: кость не найдена"); continue; }

            var verts = VertsBySkin(root, new HashSet<string> { eye.name });
            Line($"  {side} EyeBall:");
            Line($"    позиция (центр вращения шарнира) = " +
                 $"({eye.position.x:F4}, {eye.position.y:F4}, {eye.position.z:F4})");
            Line($"    вершин на глазу: {verts.Count}");

            if (verts.Count > 3)
            {
                Vector3 c = Vector3.zero;
                foreach (var v in verts) c += v;
                c /= verts.Count;
                float maxR = 0f, minR = float.MaxValue;
                foreach (var v in verts)
                {
                    float d = Vector3.Distance(v, c);
                    if (d > maxR) maxR = d;
                    if (d < minR) minR = d;
                }
                Line($"    центр меша = ({c.x:F4}, {c.y:F4}, {c.z:F4})");
                Line($"    радиус: средний {maxR:F4} м, разброс {minR:F4}..{maxR:F4}");
                float offset = Vector3.Distance(c, eye.position);
                Line($"    СМЕЩЕНИЕ центра меша от точки вращения: {offset:F4} м");
                if (offset > 0.005f)
                    Line($"      <-- глаз при повороте будет ВЫЛЕЗАТЬ из орбиты на {offset:F3} м");
                else
                    Line($"      OK: вращение идёт вокруг центра сферы");
            }

            var col = eye.GetComponent<Collider>();
            if (col == null) Line("    коллайдера нет");
            else
            {
                Line($"    коллайдер: {col.GetType().Name}, size={col.bounds.size}, " +
                     $"center={col.bounds.center}");
                bool isSphere = col is SphereCollider;
                Line($"    форма: {(isSphere ? "сфера (правильно)" : "НЕ сфера — глаз не круглый")}");
            }
        }

        // ---------- 2. лимиты ----------
        Head("2. ЛИМИТЫ СУСТАВОВ");
        Line("  требуемое (человеческий глаз): горизонталь ±45°, вертикаль +40/−50°, торсия ±15°");
        foreach (var side in new[] { "Left", "Right" })
        {
            foreach (var nm in new[] { $"{side} EyeBall", $"L_EyeALL_jnt_010_16", $"R_EyeALL_jnt_014_23" })
            {
                if (!nm.StartsWith(side == "Left" ? "L" : "R")) continue;
                var t = Find(root, nm);
                if (t == null) continue;
                var j = t.GetComponent<ConfigurableJoint>();
                if (j == null) { Line($"  {nm}: шарнира нет"); continue; }

                var lo = j.lowAngularXLimit.limit;
                var hi = j.highAngularXLimit.limit;
                var ay = j.angularYLimit.limit;
                var az = j.angularZLimit.limit;
                Line($"  {nm}: X[{lo:F1}..{hi:F1}] Y±{ay:F1} Z±{az:F1}");
            }
        }

        // ---------- 3. вращение вокруг центра ----------
        Head("3. ПРОВЕРКА: ГЛАЗ В ОРБИТЕ ПРИ ПОВОРОТЕ");
        var prev = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;

        foreach (var side in new[] { "Left", "Right" })
        {
            var eye = Find(root, $"{side} EyeBall");
            if (eye == null) continue;
            var j = eye.GetComponent<ConfigurableJoint>();
            var col = eye.GetComponent<Collider>();
            if (j == null || col == null) { Line($"  {side}: нет шарнира/коллайдера"); continue; }

            Quaternion rest = eye.rotation;
            Vector3 restPos = eye.position;
            Vector3 colCenterRest = col.bounds.center;
            Vector3 pivotWorld = eye.TransformPoint(j.anchor);
            Vector3 axisWorld = rest * j.axis.normalized;

            float pivotToSphere = Vector3.Distance(pivotWorld, colCenterRest);
            Line($"  {side}: якорь шарнира = ({pivotWorld.x:F4}, {pivotWorld.y:F4}, {pivotWorld.z:F4})");
            Line($"  {side}: центр сферы    = ({colCenterRest.x:F4}, {colCenterRest.y:F4}, {colCenterRest.z:F4})");
            Line($"  {side}: расстояние якорь↔центр сферы = {pivotToSphere:F5} м");

            foreach (float ang in new[] { 0f, 30f, 45f, -45f })
            {
                // Вращаем ВОКРУГ ЯКОРЯ от ИСХОДНОЙ позы — именно так работает шарнир.
                // Ошибка прошлой версии: позиция накапливалась от шага к шагу.
                Quaternion q = Quaternion.AngleAxis(ang, axisWorld);
                eye.rotation = q * rest;
                eye.position = pivotWorld + q * (restPos - pivotWorld);
                Physics.SyncTransforms();
                float shift = Vector3.Distance(col.bounds.center, colCenterRest);
                Line($"  {side} поворот {ang,5:F0}°: смещение центра сферы {shift:F5} м " +
                     $"{(shift > 0.002f ? "<-- вылезает" : "OK")}");
            }
            eye.rotation = rest;
            eye.position = restPos;
            Physics.SyncTransforms();
        }

        Physics.simulationMode = prev;

        Head("ВЫВОД");
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        return 0;
    }

    static List<Vector3> VertsBySkin(GameObject root, HashSet<string> boneNames)
    {
        var result = new List<Vector3>();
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
                if (bones[i] != null && boneNames.Contains(bones[i].name)) wanted.Add(i);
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

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}
