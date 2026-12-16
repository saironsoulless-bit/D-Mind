using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОДГОНКА ВСЕХ КОЛЛАЙДЕРОВ ПО МЕШУ.
///
/// Корень «части тела проваливаются под пол»: коллайдеры задавались вручную
/// по типу кости и для волос, хвоста, пальцев ног и головы оказались в 3-10
/// раз МЕНЬШЕ своего меша. Физика держит коллайдер, а глазами видно МЕШ —
/// он и уходит под пол на 20-43 см.
///
/// Здесь для КАЖДОЙ кости считаем габарит её части меша В МЕТРАХ и ставим
/// капсулу, покрывающую этот габарит. Капсула следует за костью при любом
/// повороте, поэтому провалов нет ни в стойке, ни лёжа.
/// </summary>
public static class RoxyFitColliders
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/fit_colliders.log";

    [MenuItem("Roxy/Подогнать коллайдеры по мешу")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();
        rig.SetFrozen(true);
        Physics.SyncTransforms();

        string info = Apply(root, true);
        Debug.Log("[FIT] " + info);
        EditorApplication.Exit(0);
    }

    /// <summary>
    /// Подогнать коллайдеры всех костей под их часть меша.
    /// Возвращает короткий отчёт для лога сборки.
    /// </summary>
    public static string Apply(GameObject root, bool verbose)
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); if (verbose) Debug.Log(s); }

        Line($"# ПОДГОНКА КОЛЛАЙДЕРОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr == null) return "нет SkinnedMeshRenderer";

        var bones = smr.bones;
        var mesh = smr.sharedMesh;
        if (mesh == null) return "нет меша";
        var weights = mesh.boneWeights;
        var verts = mesh.vertices;
        var mtx = smr.transform.localToWorldMatrix;

        // габарит меша по каждой кости — В МЕТРАХ, в осях этой кости
        var mn = new Dictionary<int, Vector3>();
        var mx = new Dictionary<int, Vector3>();
        int n = Mathf.Min(verts.Length, weights.Length);
        for (int i = 0; i < n; i++)
        {
            var bw = weights[i];
            int best = bw.boneIndex0; float bv = bw.weight0;
            if (bw.weight1 > bv) { bv = bw.weight1; best = bw.boneIndex1; }
            if (bw.weight2 > bv) { bv = bw.weight2; best = bw.boneIndex2; }
            if (bw.weight3 > bv) { bv = bw.weight3; best = bw.boneIndex3; }
            if (best < 0 || best >= bones.Length || bones[best] == null) continue;

            Vector3 world = mtx.MultiplyPoint3x4(verts[i]);
            Vector3 local = bones[best].InverseTransformPoint(world);

            // ВАЖНО: локальные координаты кости имеют масштаб 29.27.
            // Переводим в МЕТРЫ, иначе 0.012 «локальных» = 35 см в мире.
            Vector3 bs = bones[best].lossyScale;
            local = new Vector3(local.x * Mathf.Abs(bs.x),
                                local.y * Mathf.Abs(bs.y),
                                local.z * Mathf.Abs(bs.z));

            if (!mn.ContainsKey(best)) { mn[best] = local; mx[best] = local; }
            else { mn[best] = Vector3.Min(mn[best], local); mx[best] = Vector3.Max(mx[best], local); }
        }

        var pm = RagdollMaterial();
        int changed = 0, skipped = 0;

        Line("");
        Line($"{"кость",-26} | {"габарит меша (м)",24} | {"было r",8} | {"стало r",8}");

        for (int b = 0; b < bones.Length; b++)
        {
            if (bones[b] == null || !mn.ContainsKey(b)) continue;
            var bone = bones[b];
            string bn = bone.name;
            Vector3 size = mx[b] - mn[b];
            if (size.magnitude < 1e-5f) continue;

            // глаза — особая сфера по центру глазного яблока, не трогаем
            if (bn.Contains("EyeBall")) { skipped++; continue; }
            // челюсть и язык внутри головы
            if (bn.Contains("Jaw") || bn.Contains("Tongue")) { skipped++; continue; }

            // СТОПЫ И ПАЛЬЦЫ НОГ — НЕ ТРОГАТЬ.
            // У них уже стоят сферы подошвы, поставленные по реальным нижним
            // вершинам меша (BuildFootCollider). Если заменить их на капсулу
            // по габариту меша, она получается r=0.089 и уходит под пол на
            // 3-6 см — именно это видно как «пятки вдавливает в пол».
            if (bn == "Left Foot" || bn == "Right Foot" ||
                bn == "Left Toe" || bn == "Right Toe") { skipped++; continue; }

            // самая длинная ось — направление капсулы
            int dir = 1;
            if (size.x > size.y && size.x > size.z) dir = 0;
            else if (size.z > size.y && size.z > size.x) dir = 2;

            float length = dir == 0 ? size.x : dir == 1 ? size.y : size.z;
            float t1 = dir == 0 ? size.y : size.x;
            float t2 = dir == 2 ? size.y : size.z;

            // радиус = половина наименьшей толщины, чтобы меш не вылез вбок
            float needR = Mathf.Min(t1, t2) * 0.5f;
            needR = Mathf.Max(needR, 0.012f);
            needR = Mathf.Min(needR, 0.25f);

            float height = Mathf.Max(length, needR * 2f);
            Vector3 center = (mn[b] + mx[b]) * 0.5f;

            // старый радиус в МЕТРАХ
            float sc = Mathf.Max(1e-4f, Mathf.Abs(bone.lossyScale.y));
            float oldR = 0f;
            foreach (var c in bone.GetComponents<Collider>())
            {
                if (c is SphereCollider s1) oldR = Mathf.Max(oldR, s1.radius * sc);
                else if (c is CapsuleCollider c1) oldR = Mathf.Max(oldR, c1.radius * sc);
                else if (c is BoxCollider b1)
                    oldR = Mathf.Max(oldR, Mathf.Min(b1.size.x, Mathf.Min(b1.size.y, b1.size.z)) * 0.5f * sc);
            }

            // уже покрывает — не трогаем
            if (oldR >= needR * 0.95f) { skipped++; continue; }

            foreach (var c in bone.GetComponents<Collider>())
                UnityEngine.Object.DestroyImmediate(c);

            var cap = bone.gameObject.AddComponent<CapsuleCollider>();
            cap.direction = dir;
            cap.radius = needR / sc;
            cap.height = height / sc;
            cap.center = center / sc;
            cap.material = pm;
            changed++;

            Line($"{bn,-26} | ({size.x:F2},{size.y:F2},{size.z:F2})".PadRight(48) +
                 $" | {oldR,8:F3} | {needR,8:F3}");
        }

        Line("");
        Line($"подогнано: {changed}, оставлено как есть: {skipped}");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());

        return $"подогнано {changed}, пропущено {skipped}";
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