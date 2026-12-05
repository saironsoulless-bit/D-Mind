using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ВЫПУКЛЫЕ КОЛЛАЙДЕРЫ ПО ФОРМЕ МЕША.
///
/// Почему сферы и капсулы не решают задачу:
///   • сферы подошвы покрывают только низ стопы — когда стопа переворачивается,
///     её верх оказывается внизу и уходит под пол (замер: Left Toe -6.7 см);
///   • капсула по габариту круглая — она либо меньше меша, либо раздута
///     и поднимает куклу над полом.
///
/// Выпуклая оболочка повторяет ФОРМУ части тела: она вращается вместе с
/// костью и в любом положении не даёт мешу пройти сквозь пол.
///
/// Для каждой кости собираем вершины, у которых она доминирующая, строим
/// из них меш и вешаем MeshCollider(convex). Меши сохраняем как ассеты,
/// чтобы они попали в сцену и в сборку плеера.
/// </summary>
public static class RoxyMeshColliders
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string MeshDir = "Assets/RagdollColliders";
    const string OutLog = "C:/SAIRON/Roxy/Docs/mesh_colliders.log";

    [MenuItem("Roxy/Выпуклые коллайдеры по мешу")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();
        rig.SetFrozen(true);
        Physics.SyncTransforms();

        string info = Apply(root, true);
        Debug.Log("[MESHCOL] " + info);
        EditorApplication.Exit(0);
    }

    /// <summary>Построить выпуклые коллайдеры. Возвращает краткий отчёт.</summary>
    public static string Apply(GameObject root, bool verbose)
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); if (verbose) Debug.Log(s); }

        Line($"# ВЫПУКЛЫЕ КОЛЛАЙДЕРЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr == null) return "нет SkinnedMeshRenderer";
        var bones = smr.bones;
        var mesh = smr.sharedMesh;
        if (mesh == null) return "нет меша";

        var verts = mesh.vertices;
        var weights = mesh.boneWeights;
        var tris = mesh.triangles;
        var mtx = smr.transform.localToWorldMatrix;

        // ВАЖНО: mesh.vertices — это БАЗОВЫЕ координаты (bind pose), а не
        // реальные позиции в позе стоя. Для этого скелета они почти все в
        // одной точке, и выпуклые оболочки получались вырожденными:
        // замер показал габарит 0.00 м у кисти, 0.01 м у груди.
        // Из-за этого коллайдеры не задевали ничего — руки проходили сквозь
        // тело и пол.
        //
        // BakeMesh даёт РЕАЛЬНЫЕ деформированные позиции в позе стоя.
        smr.forceMatrixRecalculationPerRender = true;
        var baked = new Mesh();
        smr.BakeMesh(baked, true);
        var bakedVerts = baked.vertices;
        var bakedMtx = smr.transform.localToWorldMatrix;
        Debug.Log($"[MESHCOL] запечено вершин: {bakedVerts.Length}, базовых: {verts.Length}");

        // 1. распределить вершины по доминирующей кости
        var byBone = new Dictionary<int, List<int>>();
        int n = Mathf.Min(verts.Length, weights.Length);
        for (int i = 0; i < n; i++)
        {
            var bw = weights[i];
            int best = bw.boneIndex0; float bv = bw.weight0;
            if (bw.weight1 > bv) { bv = bw.weight1; best = bw.boneIndex1; }
            if (bw.weight2 > bv) { bv = bw.weight2; best = bw.boneIndex2; }
            if (bw.weight3 > bv) { bv = bw.weight3; best = bw.boneIndex3; }
            if (best < 0 || best >= bones.Length || bones[best] == null) continue;
            if (!byBone.TryGetValue(best, out var list)) { list = new List<int>(); byBone[best] = list; }
            list.Add(i);
        }

        Directory.CreateDirectory(MeshDir);
        var pm = RagdollMaterial();
        int made = 0, skipped = 0;

        Line("");
        Line($"{"кость",-26} | {"верт",6} | {"треуг",6} | результат");

        foreach (var kv in byBone)
        {
            int bi = kv.Key;
            var bone = bones[bi];
            string bn = bone.name;
            var idx = kv.Value;

            // глаза — отдельная сфера по центру яблока, не трогаем
            if (bn.Contains("EyeBall")) { skipped++; continue; }

            // СТОПЫ И ПАЛЬЦЫ НОГ — НЕ ТРОГАТЬ.
            // У них уже стоят сферы подошвы по реальным нижним вершинам меша.
            // Выпуклая оболочка лапы включает верх стопы, и когда стопа
            // переворачивается, эта оболочка поднимает куклу над полом
            // или наоборот проваливает — сферы подошвы точнее.
            if (bn == "Left Foot" || bn == "Right Foot" ||
                bn == "Left Toe" || bn == "Right Toe") { skipped++; continue; }
            // слишком мало вершин — оболочка не построится
            if (idx.Count < 8) { skipped++; continue; }

            var set = new HashSet<int>(idx);
            var remap = new Dictionary<int, int>();
            var vlist = new List<Vector3>();
            foreach (int vi in idx)
            {
                remap[vi] = vlist.Count;
                // В ЛОКАЛЬНЫХ осях кости, из ЗАПЕЧЁННЫХ вершин (реальная поза).
                // Unity сам применит lossyScale (29.27) к размерам коллайдера.
                Vector3 world = vi < bakedVerts.Length
                    ? bakedMtx.MultiplyPoint3x4(bakedVerts[vi])
                    : mtx.MultiplyPoint3x4(verts[vi]);
                vlist.Add(bone.InverseTransformPoint(world));
            }

            // треугольники, у которых все три вершины принадлежат этой кости
            var tlist = new List<int>();
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                if (set.Contains(a) && set.Contains(b) && set.Contains(c))
                {
                    tlist.Add(remap[a]); tlist.Add(remap[b]); tlist.Add(remap[c]);
                }
            }
            if (tlist.Count < 12) { skipped++; continue; }

            var m = new Mesh { name = "COL_" + Sanitize(bn) };
            m.SetVertices(vlist);
            m.SetTriangles(tlist, 0);
            m.RecalculateBounds();

            string path = $"{MeshDir}/{Sanitize(bn)}.asset";
            // перезаписываем ассет, чтобы не копились старые
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);

            // убрать старые коллайдеры
            foreach (var c in bone.GetComponents<Collider>())
                UnityEngine.Object.DestroyImmediate(c);

            var mc = bone.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = m;
            mc.convex = true;
            mc.material = pm;
            made++;

            Line($"{bn,-26} | {idx.Count,6} | {tlist.Count / 3,6} | выпуклый меш");
        }

        if (baked != null) UnityEngine.Object.DestroyImmediate(baked);

        AssetDatabase.SaveAssets();
        Line("");
        Line($"сделано: {made}, пропущено: {skipped}");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());

        return $"выпуклых мешей {made}, пропущено {skipped}";
    }

    static string Sanitize(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s)
            sb.Append(char.IsLetterOrDigit(c) ? c : '_');
        return sb.ToString();
    }

    static UnityEngine.PhysicsMaterial RagdollMaterial()
    {
        var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.PhysicsMaterial>(
            "Assets/RagdollPhysic.physicMaterial");
        if (existing != null) return existing;
        var pm = new UnityEngine.PhysicsMaterial("RagdollPhysic")
        {
            dynamicFriction = 0.9f,
            staticFriction = 1.0f,
            bounciness = 0f,
            frictionCombine = UnityEngine.PhysicsMaterialCombine.Maximum,
            bounceCombine = UnityEngine.PhysicsMaterialCombine.Minimum
        };
        AssetDatabase.CreateAsset(pm, "Assets/RagdollPhysic.physicMaterial");
        return pm;
    }
}