using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ИЗВЛЕЧЕНИЕ ПОЗИЦИЙ СТОП ИЗ КЛИПА — для end-effector reward.
///
/// ЗАКАЗЧИК: «она не переставляет ноги, не выносит ни вперёд ни назад,
/// всегда держит их на одной линии под тазом».
///
/// Pose reward сравнивает УГЛЫ, но обманывается: можно держать похожие углы,
/// не поднимая стопу. End-effector reward сравнивает ПОЛОЖЕНИЯ стоп
/// относительно таза — он и убивает «притоптывание на месте».
///
/// В CSV H_Walking.csv только углы. Здесь извлекаем ПОЗИЦИИ:
/// прогоняем клип покадрово через AnimationMode.SampleAnimationClip,
/// на каждом кадре читаем положение Left Foot / Right Foot / Hips
/// и сохраняем ОТНОСИТЕЛЬНО таза.
///
/// Формат вывода (точка с запятой, InvariantCulture):
///   frame;time;footL_x;footL_y;footL_z;footR_x;footR_y;footR_z
/// где координаты — в метрах, относительно таза, в мировых осях.
/// </summary>
public static class RoxyFootExtract
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutCsv = "C:/SAIRON/Roxy/Motion/H_Walking_feet.csv";
    const string OutLog = "C:/SAIRON/Roxy/Docs/foot_extract.log";
    const int Frames = 60;

    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Извлечь позиции стоп")]
    public static void Run()
    {
        R.Clear();
        Line($"# ИЗВЛЕЧЕНИЕ ПОЗИЦИЙ СТОП  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // найти клип
        string[] guids = AssetDatabase.FindAssets("H_Walking t:AnimationClip");
        if (guids.Length == 0) { Line("КЛИП H_Walking НЕ НАЙДЕН"); Finish(); return; }
        string path = AssetDatabase.GUIDToAssetPath(guids[0]);
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        Line($"клип: {path}, длина {clip.length:F2} с");

        // найти модель-скелет для сэмплирования
        var root = FindSkeletonRoot();
        if (root == null) { Line("СКЕЛЕТ НЕ НАЙДЕН"); Finish(); return; }
        Line($"скелет: {root.name}");

        var hips = FindDeep(root.transform, "Hips");
        var footL = FindDeep(root.transform, "Left Foot");
        var footR = FindDeep(root.transform, "Right Foot");
        if (hips == null || footL == null || footR == null)
        {
            Line($"не найдены кости: Hips={hips != null} LeftFoot={footL != null} RightFoot={footR != null}");
            Finish(); return;
        }
        Line($"кости: Hips, Left Foot, Right Foot — на месте");
        Line("");

        var sb = new StringBuilder();
        sb.AppendLine("frame;time;footL_x;footL_y;footL_z;footR_x;footR_y;footR_z");

        var inv = CultureInfo.InvariantCulture;
        AnimationMode.StartAnimationMode();
        try
        {
            for (int i = 0; i <= Frames; i++)
            {
                float t = clip.length * i / Frames;
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(root, clip, t);
                AnimationMode.EndSampling();
                Physics.SyncTransforms();

                Vector3 h = hips.position;
                Vector3 fl = footL.position - h;
                Vector3 fr = footR.position - h;

                sb.AppendLine(string.Format(inv,
                    "{0};{1:F4};{2:F4};{3:F4};{4:F4};{5:F4};{6:F4};{7:F4}",
                    i, t, fl.x, fl.y, fl.z, fr.x, fr.y, fr.z));

                if (i % 10 == 0)
                    Line($"  t={t:F2}: Л стопа отн. таза ({fl.x:F3},{fl.y:F3},{fl.z:F3})  " +
                         $"П ({fr.x:F3},{fr.y:F3},{fr.z:F3})");
            }
        }
        finally { AnimationMode.StopAnimationMode(); }

        Directory.CreateDirectory(Path.GetDirectoryName(OutCsv));
        File.WriteAllText(OutCsv, sb.ToString());

        Line("");
        Line($"сохранено: {OutCsv} ({Frames + 1} кадров)");

        // размах стоп — то, что должно быть в шаге
        Line("");
        Line("=== РАЗМАХ СТОП В КЛИПЕ ===");
        var fl2 = new List<Vector3>();
        var fr2 = new List<Vector3>();
        foreach (var ln in sb.ToString().Split('\n'))
        {
            var p = ln.Trim().Split(';');
            if (p.Length < 8 || p[0] == "frame") continue;
            fl2.Add(new Vector3(
                float.Parse(p[2], inv), float.Parse(p[3], inv), float.Parse(p[4], inv)));
            fr2.Add(new Vector3(
                float.Parse(p[5], inv), float.Parse(p[6], inv), float.Parse(p[7], inv)));
        }

        float fwdL = 0f, upL = 0f, fwdR = 0f, upR = 0f;
        if (fl2.Count > 1)
        {
            float minZ = 999f, maxZ = -999f, minY = 999f, maxY = -999f;
            foreach (var v in fl2) { minZ = Mathf.Min(minZ, v.z); maxZ = Mathf.Max(maxZ, v.z); minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y); }
            fwdL = (maxZ - minZ) * 100f; upL = (maxY - minY) * 100f;

            minZ = 999f; maxZ = -999f; minY = 999f; maxY = -999f;
            foreach (var v in fr2) { minZ = Mathf.Min(minZ, v.z); maxZ = Mathf.Max(maxZ, v.z); minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y); }
            fwdR = (maxZ - minZ) * 100f; upR = (maxY - minY) * 100f;
        }

        Line($"  левая стопа:  вперёд-назад {fwdL:F1} см, вверх-вниз {upL:F1} см");
        Line($"  правая стопа: вперёд-назад {fwdR:F1} см, вверх-вниз {upR:F1} см");
        Line("");
        Line("ЭТО ЭТАЛОН: в шаге стопа должна проходить столько см.");

        Finish();
    }

    static GameObject FindSkeletonRoot()
    {
        // ищем модель с костями Hips среди ассетов
        foreach (var g in AssetDatabase.FindAssets("t:GameObject"))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (!p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) continue;
            if (FindDeep(go.transform, "Hips") != null && FindDeep(go.transform, "Left Foot") != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(go);
                if (inst != null) return inst;
            }
        }
        return null;
    }

    static Transform FindDeep(Transform t, string n)
    {
        if (t == null) return null;
        if (t.name == n) return t;
        foreach (Transform c in t)
        {
            var r = FindDeep(c, n);
            if (r != null) return r;
        }
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}