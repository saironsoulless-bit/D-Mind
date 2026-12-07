using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ИЗВЛЕЧЕНИЕ УГЛОВ ИЗ КРИВЫХ — окончательный способ.
///
/// ПРОВЕРЕНО ЗАМЕРОМ (anim_curves): клипы Roxy имеют
///   humanMotion = False, legacy = False, 831 прямая привязка UnityEngine.Transform
/// то есть это ОБЫЧНЫЕ кривые поворота костей, а не Humanoid-мышцы.
/// Значит их можно читать напрямую через AnimationUtility.GetEditorCurve —
/// без сэмплирования, без Animator, без аватара. Все прошлые способы
/// падали именно потому, что пытались ОЦЕНИТЬ позу, а надо просто прочитать
/// числа из кривых.
///
/// Для каждой кости берём 4 кривые m_LocalRotation.{x,y,z,w}, собираем
/// кватернион покадрово, и считаем поворот от кадра 0 — ровно ту величину,
/// которую ждёт ConfigurableJoint.targetRotation.
/// </summary>
public static class RoxyAnimCurves
{
    const string OutDir = "C:/SAIRON/Roxy/Motion";
    const string OutLog = "C:/SAIRON/Roxy/Docs/anim_curves.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    // кость скелета (по имени внутри пути) -> моторный сустав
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

    [MenuItem("Roxy/Извлечь углы из кривых")]
    public static void Run()
    {
        R.Clear();
        Line($"# ИЗВЛЕЧЕНИЕ УГЛОВ ИЗ КРИВЫХ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        Directory.CreateDirectory(OutDir);

        var guids = AssetDatabase.FindAssets("t:AnimationClip");
        var clips = new List<AnimationClip>();
        foreach (var g in guids)
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(g));
            if (c == null) continue;
            string n = c.name;
            if (n.Contains("Roxy_Walk_LOOP") || n.Contains("Roxy_Run_LOOP"))
                clips.Add(c);
        }

        Line($"клипов: {clips.Count}");
        Line("");

        foreach (var clip in clips)
        {
            Line($"=== {clip.name} ===");
            var binds = AnimationUtility.GetCurveBindings(clip);

            // находим пути для нужных костей
            var found = new Dictionary<string, string>();   // motor -> path
            foreach (var b in binds)
            {
                foreach (var (bone, motor) in Map)
                {
                    if (found.ContainsKey(motor)) continue;
                    // имя кости в пути: последний сегмент содержит bone
                    var segs = b.path.Split('/');
                    var last = segs[segs.Length - 1];
                    if (last.StartsWith(bone)) found[motor] = b.path;
                }
            }
            Line($"  путей найдено: {found.Count} из {Map.Length}");
            if (found.Count == 0) { Line("  кости не найдены в путях"); Line(""); continue; }

            // для каждого пути берём 4 кривые поворота
            var curves = new Dictionary<string, CurveSet>();
            foreach (var kv in found)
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
                if (cs.Complete) curves[kv.Key] = cs;
            }
            Line($"  полных наборов кривых: {curves.Count}");

            if (curves.Count == 0) { Line(""); continue; }

            // диапазон времени
            float tMax = curves.Values.Max(cs => cs.w.keys[cs.w.keys.Length - 1].time);
            int frames = Mathf.Max(2, Mathf.RoundToInt(tMax * clip.frameRate));
            Line($"  кадров: {frames}, время 0..{tMax:F2} с");

            // поза покоя — кадр 0
            var rest = new Dictionary<string, Quaternion>();
            foreach (var kv in curves)
                rest[kv.Key] = kv.Value.At(0f);

            var sb = new StringBuilder();
            var keys = curves.Keys.ToList();
            sb.AppendLine("frame;time;" + string.Join(";",
                keys.SelectMany(k => new[] { k + "_fwd", k + "_side" })));

            var perBoneMax = new Dictionary<string, float>();
            int movedFrames = 0;

            for (int f = 0; f <= frames; f++)
            {
                float t = tMax * f / frames;
                var row = new List<string> { f.ToString(), t.ToString("F3", CultureInfo.InvariantCulture) };
                bool moved = false;

                foreach (var k in keys)
                {
                    Quaternion q = curves[k].At(t);
                    Quaternion delta = q * Quaternion.Inverse(rest[k]);
                    delta.ToAngleAxis(out float ang, out Vector3 ax);
                    if (ang > 180f) ang -= 360f;

                    float fwd = ang * Vector3.Dot(ax, Vector3.right);
                    float side = ang * Vector3.Dot(ax, Vector3.forward);

                    if (!perBoneMax.ContainsKey(k) || Mathf.Abs(ang) > perBoneMax[k])
                        perBoneMax[k] = Mathf.Abs(ang);
                    if (Mathf.Abs(ang) > 3f) moved = true;

                    row.Add(fwd.ToString("F2", CultureInfo.InvariantCulture));
                    row.Add(side.ToString("F2", CultureInfo.InvariantCulture));
                }
                if (moved) movedFrames++;
                sb.AppendLine(string.Join(";", row));
            }

            string safe = clip.name.Replace(" ", "_").Replace("/", "_");
            File.WriteAllText($"{OutDir}/{safe}.csv", sb.ToString());

            Line($"  кадров с движением >3°: {movedFrames} из {frames}");
            Line("  по суставам:");
            foreach (var kv in perBoneMax.OrderByDescending(x => x.Value))
                Line($"    {kv.Key,-12} {kv.Value,6:F1}°");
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

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}