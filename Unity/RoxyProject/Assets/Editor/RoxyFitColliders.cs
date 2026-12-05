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
/// Корень «проваливается»: коллайдеры задавались вручную по типу кости и
/// для волос, хвоста, головы, пальцев и стоп оказались в 3-10 раз МЕНЬШЕ
/// своего меша. Физика держит коллайдер, а глазами видно меш — он и уходит
/// под пол.
///
/// Здесь для КАЖДОЙ кости считаем габарит её части меша в локальных
/// координатах кости и ставим капсулу, которая этот габарит покрывает:
///   • направление — вдоль самой длинной локальной оси
///   • радиус     — половина наименьшей толщины (меш не вылезет вбок)
///   • высота     — длина вдоль оси
///   • центр      — центр части меша
/// Капсула следует за костью при любом повороте, поэтому провалов нет
/// ни в стойке, ни лёжа.
/// </summary>
public static class RoxyFitColliders
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/fit_colliders.log";

    [MenuItem("Roxy/Подогнать коллайдеры по мешу")]
    public static void Run() => Apply(true);

    public static void Apply(bool exit)
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        Line($"# ПОДГОНКА КОЛЛАЙДЕРОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();
        rig.SetFrozen(true);
        Physics.SyncTransforms();

        var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var bones = smr.bones;
        var mesh = smr.sharedMesh;
        var weights = mesh.boneWeights;
        var verts = mesh.vertices;
        var mtx = smr.transform.localToWorldMatrix;

        // габарит меша по каждой кости в ЛОКАЛЬНЫХ координатах этой кости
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
            // Приводим к МЕТРАМ, иначе радиус 0.012 «локальных» = 35 см в мире.
            Vector3 bs = bones[best].lossyScale;
            local = new Vector3(local.x * Mathf.Abs(bs.x),
                                local.y * Mathf.Abs(bs.y),
                                local.z * Mathf.Abs(bs.z));

            if (!mn.ContainsKey(best)) { mn[best] = local; mx[best] = local; }
            else { mn[best] = Vector3.Min(mn[best], local); mx[best] = Vector3.Max(mx[best], local); }
        }

        var pm = RagdollMaterial();
        int changed = 0;

        Line("");
        Line($"{"кость",-28} | {"габарит меша (лок.)",24} | {"было r",8} | {"стало r",8} | {"длина",7}");

        for (int b = 0; b < bones.Length; b++)
        {
            if (bones[b] == null || !mn.ContainsKey(b)) continue;
            var bone = bones[b];
            string bn = bone.name;
            Vector3 size = mx[b] - mn[b];
            if (size.magnitude < 1e-5f) continue;

            // не трогаем глаза — у них особая сфера по центру глазного яблока
            if (bn.Contains("EyeBall")) continue;
            // не трогаем челюсть и язык — они мелкие и внутри головы
            if (bn.Contains("Jaw") || bn.Contains("Tongue")) continue;

            // самая длинная ось — направление капсулы
            int dir = 1;                       // Y по умолчанию
            if (size.x > size.y && size.x > size.z) dir = 0;
            else if (size.z > size.y && size.z > size.x) dir = 2;

            float length = dir == 0 ? size.x : dir == 1 ? size.y : size.z;
            float t1 = dir == 0 ? size.y : size.x;
            float t2 = dir == 2 ? size.y : size.z;

            // радиус = половина наименьшей толщины, чтобы меш не вылез вбок
            float needR = Mathf.Min(t1, t2) * 0.5f;
            needR = Mathf.Max(needR, 0.012f);
            needR = Mathf.Min(needR, 0.25f);

            // высота капсулы: полная длина, но не меньше двух радиусов
            float height = Mathf.Max(length, needR * 2f);

            Vector3 center = (mn[b] + mx[b]) * 0.5f;

            // запомним старый радиус (в МЕТРАХ)
            float oldR = 0f;
            float osc = Mathf.Max(1e-4f, Mathf.Abs(bone.lossyScale.y));
            foreach (var c in bone.GetComponents<Collider>())
            {
                if (c is SphereCollider sc2) oldR = Mathf.Max(oldR, sc2.radius * osc);
                else if (c is CapsuleCollider cc) oldR = Mathf.Max(oldR, cc.radius * osc);
                else if (c is BoxCollider bc)
                    oldR = Mathf.Max(oldR, Mathf.Min(bc.size.x, Mathf.Min(bc.size.y, bc.size.z)) * 0.5f * osc);
            }

            // если уже покрывает — не трогаем
            if (oldR >= needR * 0.95f && oldR <= needR * 1.6f) continue;

            foreach (var c in bone.GetComponents<Collider>())
                UnityEngine.Object.DestroyImmediate(c);

            var cap = bone.gameObject.AddComponent<CapsuleCollider>();
            cap.direction = dir;
            // размеры капсулы задаются в ЛОКАЛЬНЫХ единицах кости,
            // а мы считали в метрах — переводим обратно
            float sc = Mathf.Max(1e-4f, Mathf.Abs(bone.lossyScale.y));
            cap.radius = needR / sc;
            cap.height = height / sc;
            cap.center = center / sc;
            cap.material = pm;
            changed++;

            Line($"{bn,-28} | ({size.x:F2},{size.y:F2},{size.z:F2})".PadRight(46) +
                 $" | {oldR,8:F3} | {needR,8:F3} | {length,7:F2}");
        }

        Line("");
        Line($"подогнано коллайдеров: {changed}");

        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());

        if (exit) EditorApplication.Exit(0);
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