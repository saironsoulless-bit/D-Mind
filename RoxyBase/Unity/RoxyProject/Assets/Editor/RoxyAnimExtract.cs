using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ИЗВЛЕЧЕНИЕ УГЛОВ ИЗ АНИМАЦИЙ ROXY — через ANIMATOR.
///
/// ИСТОРИЯ ОШИБОК ЭТОГО ИЗВЛЕЧЕНИЯ (все найдены замером):
///   1. Создавал пустые объекты с именами физических тел — 0.0° на всех кадрах.
///   2. Брал Roxy_Game_Textured.fbx — 0 из 840 путей привязок совпали.
///      Правильный источник: talking_roxy.fbx (840 из 840).
///   3. Брал позу покоя из модели, а не из клипа — значения не менялись.
///   4. И главное: у talking_roxy.fbx animationType = 3 (HUMANOID).
///      Humanoid-клипы НЕЛЬЗЯ применять через Animation.SampleAnimation:
///      они ретаргетируются через Animator и аватара. Отсюда постоянные
///      значения и нули.
///
/// Теперь: Animator + Play + Update(0) — принудительная оценка позы,
/// затем читаем localRotation костей скелета.
/// </summary>
public static class RoxyAnimExtract
{
    const string OutDir = "C:/SAIRON/Roxy/Motion";
    const string OutLog = "C:/SAIRON/Roxy/Docs/anim_extract.log";
    const string ModelPath = "Assets/Roxy/Model/talking_roxy.fbx";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    // скелет -> моторный сустав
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

    [MenuItem("Roxy/Извлечь углы из анимаций (Animator)")]
    public static void Run()
    {
        R.Clear();
        Line($"# ИЗВЛЕЧЕНИЕ УГЛОВ ЧЕРЕЗ ANIMATOR  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (modelAsset == null) { Line($"модель не найдена: {ModelPath}"); Finish(); return; }

        var inst = (GameObject)UnityEngine.Object.Instantiate(modelAsset);
        inst.name = "AnimProbe";

        try
        {
            var all = inst.GetComponentsInChildren<Transform>(true);
            Line($"костей в модели: {all.Length}");

            // Animator обязателен для Humanoid
            var animator = inst.GetComponent<Animator>();
            if (animator == null) animator = inst.AddComponent<Animator>();
            if (animator.avatar == null)
            {
                // аватар лежит в .meta модели — берём через Animator из ассета
                var avatars = AssetDatabase.FindAssets("t:Avatar");
                foreach (var a in avatars)
                {
                    var av = AssetDatabase.LoadAssetAtPath<Avatar>(AssetDatabase.GUIDToAssetPath(a));
                    if (av != null && av.isHuman) { animator.avatar = av; break; }
                }
            }
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Line($"animator: avatar={(animator.avatar != null ? animator.avatar.name : "НЕТ")} " +
                 $"isHuman={(animator.avatar != null && animator.avatar.isHuman)}");
            Line("");

            // ищем кости
            var bones = new Dictionary<string, Transform>();
            foreach (var (bone, motor) in Map)
            {
                var t = all.FirstOrDefault(x => x.name.StartsWith(bone));
                if (t != null) bones[motor] = t;
                else Line($"  НЕ найдена кость {bone}");
            }
            Line($"костей сопоставлено: {bones.Count} из {Map.Length}");
            Line("");

            // контроллер для проигрывания клипов
            var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(
                "Assets/TempAnimProbe.controller");
            animator.runtimeAnimatorController = ctrl;

            // клипы
            var guids = AssetDatabase.FindAssets("t:AnimationClip");
            var clips = new List<AnimationClip>();
            foreach (var g in guids)
            {
                var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(g));
                if (c == null) continue;
                if (c.name.Contains("Roxy_Walk_LOOP") || c.name.Contains("Roxy_Run_LOOP"))
                    clips.Add(c);
            }
            Line($"клипов: {clips.Count}");
            Line("");

            Directory.CreateDirectory(OutDir);

            foreach (var clip in clips)
            {
                var state = ctrl.AddMotion(clip) as UnityEditor.Animations.AnimatorState;
                int frames = Mathf.Max(2, Mathf.RoundToInt(clip.length * clip.frameRate));

                Line($"=== {clip.name} ===");
                Line($"  кадров: {frames}, длина {clip.length:F2} с");

                // поза покоя — кадр 0
                animator.Play(state.name, 0, 0f);
                animator.Update(0f);
                var rest = new Dictionary<string, Quaternion>();
                foreach (var kv in bones) rest[kv.Key] = kv.Value.localRotation;

                var sb = new StringBuilder();
                var keys = bones.Keys.ToList();
                sb.AppendLine("frame,time," + string.Join(",",
                    keys.SelectMany(k => new[] { k + "_fwd", k + "_side" })));

                var perBoneMax = new Dictionary<string, float>();
                int movedFrames = 0;

                for (int f = 0; f <= frames; f++)
                {
                    float t = clip.length * f / frames;
                    animator.Play(state.name, 0, t / Mathf.Max(0.01f, clip.length));
                    animator.Update(0f);

                    var row = new List<string> { f.ToString(), t.ToString("F3") };
                    bool moved = false;

                    foreach (var k in keys)
                    {
                        var tr = bones[k];
                        Quaternion delta = tr.localRotation * Quaternion.Inverse(rest[k]);
                        delta.ToAngleAxis(out float ang, out Vector3 ax);
                        if (ang > 180f) ang -= 360f;

                        float fwd = ang * Vector3.Dot(ax, Vector3.right);
                        float side = ang * Vector3.Dot(ax, Vector3.forward);

                        if (!perBoneMax.ContainsKey(k) || Mathf.Abs(ang) > perBoneMax[k])
                            perBoneMax[k] = Mathf.Abs(ang);
                        if (Mathf.Abs(ang) > 3f) moved = true;

                        row.Add(fwd.ToString("F2"));
                        row.Add(side.ToString("F2"));
                    }
                    if (moved) movedFrames++;
                    sb.AppendLine(string.Join(",", row));
                }

                string safe = clip.name.Replace(" ", "_").Replace("/", "_");
                File.WriteAllText($"{OutDir}/{safe}.csv", sb.ToString());

                Line($"  кадров с движением >3°: {movedFrames} из {frames}");
                Line("  по костям:");
                foreach (var kv in perBoneMax.OrderByDescending(x => x.Value).Take(8))
                    Line($"    {kv.Key,-12} {kv.Value,6:F1}°");
                Line($"  сохранено: {OutDir}/{safe}.csv");
                Line("");
            }

            AssetDatabase.DeleteAsset("Assets/TempAnimProbe.controller");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(inst);
        }

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}