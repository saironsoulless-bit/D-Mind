using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ИЗВЛЕЧЕНИЕ УГЛОВ В ОСЯХ ШАРНИРА — окончательная версия.
///
/// ПРЕДЫДУЩАЯ ОШИБКА (замер: эталон упирался в 0.53 и не рос):
/// я раскладывал поворот кости на мировые оси right/forward:
///     fwd  = ang * dot(axis, Vector3.right)
///     side = ang * dot(axis, Vector3.forward)
/// Но привод ConfigurableJoint работает в СВОИХ осях:
///     Left Foot: j.axis = (0, 1, 0) — вертикаль в локальной системе кости
///     Left leg:  j.axis = (-0.03, -1.00, 0.00)
///     Left Knee: j.axis = (1.00, 0.01, 0.00)
/// Поэтому эталон требовал от стопы -48° вокруг ОДНОЙ оси, а предел
/// этой оси ±15°. Совпадение было физически невозможно в 67% кадров.
///
/// ТЕПЕРЬ: поворот проецируется на ОСЬ ШАРНИРА (j.axis), то есть ровно
/// на ту величину, которую ограничивает ConfigurableJoint и которой
/// управляет RoxySpinalCord.
///
/// Формула: signedAngle = 2*atan2(dot(delta.xyz, jointAxis), delta.w)
/// где delta — поворот кости от позы покоя в её ЛОКАЛЬНОЙ системе.
/// </summary>
public static class RoxyAnimCurves
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutDir = "C:/SAIRON/Roxy/Motion";
    const string OutLog = "C:/SAIRON/Roxy/Docs/anim_curves.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    // кость скелета анимации -> моторный сустав сцены
    static readonly (string bone, string motor)[] Map = {
        ("L_UpperLeg_jnt", "Left leg"),
        ("R_UpperLeg_jnt", "Right leg"),
        ("L_Knee_jnt",     "Left Knee"),
        ("R_Knee_jnt",     "Right Knee"),
        ("L_Ankle_jnt",    "Left Foot"),
        ("R_Ankle_jnt",    "Right Foot"),
        ("Spine_jnt",      "Spine"),
        ("Spine1_jnt",     "Chest"),
    };

    [MenuItem("Roxy/Извлечь углы в осях шарнира")]
    public static void Run()
    {
        R.Clear();
        Line($"# ИЗВЛЕЧЕНИЕ В ОСЯХ ШАРНИРА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // 1) ОСИ ШАРНИРОВ из сцены — единственный источник правды
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Line("ROXY_MASTER не найден"); Finish(); return; }

        var axes = new Dictionary<string, Vector3>();
        var limits = new Dictionary<string, Vector2>();
        foreach (var (_, motor) in Map)
        {
            var t = FindBone(root, motor);
            if (t == null) { Line($"  кость сцены не найдена: {motor}"); continue; }
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) { Line($"  шарнир не найден: {motor}"); continue; }
            // ДЛЯ БЕДРА БЕРЁМ SECONDARY, А НЕ PRIMARY.
            //
            // ЗАМЕР (clip_reach): подали бедро -7°, стопа ушла на -5.6 см
            // НАЗАД, а не вперёд. Причина: primary бедра (-0.03,-1,0)
            // ВЕРТИКАЛЬНА — вращение вокруг неё крутит ногу носком,
            // а не выносит вперёд.
            //
            // Вынос вперёд живёт на SECONDARY (-1, 0.03, 0), предел ±120°.
            // Значит для бедра надо извлекать угол по secondary.
            bool isHip = motor == "Left leg" || motor == "Right leg";
            axes[motor] = isHip ? j.secondaryAxis.normalized : j.axis.normalized;
            limits[motor] = new Vector2(j.lowAngularXLimit.limit, j.highAngularXLimit.limit);
        }

        Line("=== ОСИ И ПРЕДЕЛЫ ШАРНИРОВ ===");
        foreach (var kv in axes)
            Line($"  {kv.Key,-11} ось ({kv.Value.x,5:F2},{kv.Value.y,5:F2},{kv.Value.z,5:F2})  " +
                 $"предел {limits[kv.Key].x:F0}..{limits[kv.Key].y:F0}");
        Line("");

        // 2) клипы
        var guids = AssetDatabase.FindAssets("t:AnimationClip");
        var clips = new List<AnimationClip>();
        foreach (var g in guids)
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(g));
            if (c == null) continue;
            // ЧЕЛОВЕЧЕСКИЕ КЛИПЫ, а не волчьи.
            //
            // ЗАМЕР: O_* лежат в папке OldOnNew — это СТАРЫЕ (волчьи)
            // анимации, перенесённые на новый скелет. Заказчик указал:
            // «ты используешь волчьи, не конвертированные под наш скелет».
            // Волчья походка на двуногом скелете даёт анатомически
            // невозможные углы (спина 19° при пределе 10°, стопа 48° при 15°).
            //
            // Человеческие — H_* в папке Baked: H_Walking, H_Fast_Run,
            // H_Dwarf_Idle, H_Jumping. Они на том же скелете (L_UpperLeg_jnt
            // и т.д.), но это ДВУНОГАЯ походка.
            if (c.name.StartsWith("H_") &&
                (c.name.Contains("Walking") || c.name.Contains("Fast_Run")))
                clips.Add(c);
        }
        Line($"клипов: {clips.Count}");
        Line("");

        Directory.CreateDirectory(OutDir);

        foreach (var clip in clips)
        {
            var binds = AnimationUtility.GetCurveBindings(clip);

            // пути костей в клипе
            var paths = new Dictionary<string, string>();
            foreach (var b in binds)
            {
                foreach (var (bone, motor) in Map)
                {
                    if (paths.ContainsKey(motor)) continue;
                    var segs = b.path.Split('/');
                    if (segs[segs.Length - 1].StartsWith(bone)) paths[motor] = b.path;
                }
            }

            // кривые поворота
            var sets = new Dictionary<string, CurveSet>();
            foreach (var kv in paths)
            {
                var cs = new CurveSet();
                foreach (var b in binds)
                {
                    if (b.path != kv.Value) continue;
                    var c = AnimationUtility.GetEditorCurve(clip, b);
                    if (c == null) continue;
                    if (b.propertyName == "m_LocalRotation.x") cs.x = c;
                    else if (b.propertyName == "m_LocalRotation.y") cs.y = c;
                    else if (b.propertyName == "m_LocalRotation.z") cs.z = c;
                    else if (b.propertyName == "m_LocalRotation.w") cs.w = c;
                }
                if (cs.Complete && axes.ContainsKey(kv.Key)) sets[kv.Key] = cs;
            }

            if (sets.Count == 0) { Line($"=== {clip.name}: кривых нет"); Line(""); continue; }

            float tMax = sets.Values.Max(cs => cs.w.keys[cs.w.keys.Length - 1].time);
            int frames = Mathf.Max(2, Mathf.RoundToInt(tMax * clip.frameRate));

            Line($"=== {clip.name} ===");
            Line($"  кадров {frames}, длина {tMax:F2} с, суставов {sets.Count}");

            // поза покоя — кадр 0
            var rest = new Dictionary<string, Quaternion>();
            foreach (var kv in sets) rest[kv.Key] = kv.Value.At(0f);

            var sb = new StringBuilder();
            var keys = sets.Keys.ToList();
            sb.AppendLine("frame;time;" + string.Join(";", keys.Select(k => k + "_ang")));

            var perMax = new Dictionary<string, float>();
            int movedFrames = 0, overLimit = 0;

            for (int f = 0; f <= frames; f++)
            {
                float t = tMax * f / frames;
                var row = new List<string>
                {
                    f.ToString(),
                    t.ToString("F3", CultureInfo.InvariantCulture)
                };
                bool moved = false;

                foreach (var k in keys)
                {
                    Quaternion delta = sets[k].At(t) * Quaternion.Inverse(rest[k]);

                    // ПРОЕКЦИЯ НА ОСЬ ШАРНИРА — та самая величина, что ограничена
                    Vector3 ax = axes[k];
                    float ang = 2f * Mathf.Atan2(
                        Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), ax), delta.w);
                    float deg = ang * Mathf.Rad2Deg;

                    if (!perMax.ContainsKey(k) || Mathf.Abs(deg) > perMax[k]) perMax[k] = Mathf.Abs(deg);
                    if (Mathf.Abs(deg) > 3f) moved = true;

                    // проверяем, влезает ли в предел
                    var lim = limits[k];
                    if (deg < lim.x - 1f || deg > lim.y + 1f) overLimit++;

                    row.Add(deg.ToString("F2", CultureInfo.InvariantCulture));
                }
                if (moved) movedFrames++;
                sb.AppendLine(string.Join(";", row));
            }

            string safe = clip.name.Replace(" ", "_").Replace("/", "_");
            File.WriteAllText($"{OutDir}/{safe}.csv", sb.ToString());

            Line($"  кадров с движением >3°: {movedFrames} из {frames}");
            Line($"  значений ВНЕ предела: {overLimit} из {(frames + 1) * keys.Count} " +
                 $"({100f * overLimit / Mathf.Max(1, (frames + 1) * keys.Count):F1}%)");
            Line("  размах по суставам:");
            foreach (var kv in perMax.OrderByDescending(x => x.Value))
                Line($"    {kv.Key,-11} {kv.Value,6:F1}°  (предел ±{Mathf.Max(Mathf.Abs(limits[kv.Key].x), Mathf.Abs(limits[kv.Key].y)):F0})");
            Line($"  сохранено: {OutDir}/{safe}.csv");
            Line("");
        }

        Finish();
    }

    class CurveSet
    {
        public AnimationCurve x, y, z, w;
        public bool Complete => x != null && y != null && z != null && w != null;

        public Quaternion At(float t)
        {
            var q = new Quaternion(x.Evaluate(t), y.Evaluate(t), z.Evaluate(t), w.Evaluate(t));
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (m < 1e-6f) return Quaternion.identity;
            return new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
        }
    }

    static Transform FindBone(GameObject root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}