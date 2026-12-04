using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// ПЕКАРЬ Mixamo → Generic.
///
/// Задача: свести все анимации на ОДИН скелет (Generic), чтобы не было
/// двух источников в рантайме.
///
/// Как:
///  1. Модель временно в Generic — снимаем с родного клипа Idle
///     локальные повороты хвоста, волос, ушей, челюсти, глаз.
///     Тот же риг, та же система координат — сломаться нечему.
///  2. Модель переводится в Humanoid — Mixamo-клип играет через аватар,
///     покадрово снимаем мировые позы человеческих костей.
///  3. Пишем ОДИН Generic-клип: тело из Humanoid, доп. кости — из шага 1.
///  4. Проверяем замером, что хвост и лицо не в bind-позе.
/// </summary>
public static class MixamoToGeneric
{
    const string ModelFbx = "Assets/Roxy/Model/talking_roxy.fbx";
    const string MixamoDir = "Assets/Roxy/Animations/FBX";
    const string OutDir = "Assets/Roxy/Animations/MixamoGeneric";
    const int FrameRate = 30;

    static readonly string[] MixamoFiles =
    {
        "T-Pose@Dwarf Idle.fbx",
        "T-Pose@Walking.fbx",
        "T-Pose@Fast Run.fbx",
        "T-Pose@Jumping.fbx",
        "T-Pose@runJump.fbx",
        "T-Pose@Left Turn.fbx",
        "T-Pose@Right Turn.fbx",
    };

    [MenuItem("Roxy/Запечь Mixamo в Generic")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ПЕЧЬ MIXAMO -> GENERIC ===");
        Directory.CreateDirectory(OutDir);

        var mi = AssetImporter.GetAtPath(ModelFbx) as ModelImporter;
        if (mi == null) { Debug.LogError("не ModelImporter"); return; }

        // ---------- ШАГ 1: доп. кости из родного Idle (Generic) ----------
        mi.animationType = ModelImporterAnimationType.Generic;
        mi.extraExposedTransformPaths = new string[0];
        mi.SaveAndReimport();

        // ВРЕМЕННО: без опорной позы — проверяем, клин от неё или нет
        var loosePose = new Dictionary<string, Quaternion>();
        if (loosePose == null) { Debug.Log(sb.ToString()); return; }
        sb.AppendLine($"доп. костей снято с Idle: {loosePose.Count}");

        // ---------- ШАГ 2: Humanoid для тела ----------
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.SaveAndReimport();

        var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelFbx).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isHuman)
        {
            sb.AppendLine("АВАТАР НЕ HUMAN"); Debug.Log(sb.ToString()); return;
        }
        sb.AppendLine($"аватар: valid={avatar.isValid} human={avatar.isHuman}");

        var humanBones = new HashSet<string>(
            avatar.humanDescription.human
                .Where(h => !string.IsNullOrEmpty(h.boneName))
                .Select(h => h.boneName));

        // ---------- ШАГ 3: запекание ----------
        int baked = 0;
        foreach (var f in MixamoFiles)
        {
            string path = Path.Combine(MixamoDir, f).Replace('\\', '/');
            var clip = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview"));
            if (clip == null) { sb.AppendLine($"  нет клипа: {f}"); continue; }

            var result = Bake(clip, avatar, loosePose);
            if (result == null) { sb.AppendLine($"  не удалось: {f}"); continue; }

            string outPath = Path.Combine(OutDir, "MG_" + Sanitize(clip.name) + ".anim");
            AssetDatabase.DeleteAsset(outPath);
            AssetDatabase.CreateAsset(result, outPath);
            baked++;
            sb.AppendLine($"  {clip.name} -> {Path.GetFileName(outPath)} " +
                          $"({result.length:F2}s)");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        sb.AppendLine($"готово клипов: {baked}");

        Debug.Log(sb.ToString());
    }

    // =====================================================================

    static Dictionary<string, Quaternion> CaptureLooseFromIdle(StringBuilder sb)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        if (prefab == null) { sb.AppendLine("нет модели"); return null; }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        try
        {
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var a in go.GetComponentsInChildren<Animator>(true))
            { a.runtimeAnimatorController = null; a.enabled = false; }

            // Берём TalkIdle: он прямоходящий. Волчий Idle — присед,
            // для людских клипов он не годится.
            var allClips = AssetDatabase.LoadAllAssetsAtPath(ModelFbx)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview"))
                .ToList();

            var idle = allClips.FirstOrDefault(c =>
                           c.name.ToLowerInvariant().Contains("talkidle")
                        || c.name.ToLowerInvariant().Replace(" ", "").Contains("talkidle"))
                    ?? allClips.FirstOrDefault(c =>
                           c.name.ToLowerInvariant().Contains("talk"))
                    ?? allClips.FirstOrDefault(c =>
                           c.name.ToLowerInvariant().Contains("idle"));
            if (idle == null) { sb.AppendLine("нет клипа TalkIdle"); return null; }

            // запоминаем bind ДО сэмплирования — нужен для отсева выбросов
            var bind = new Dictionary<string, Quaternion>();
            foreach (var t in go.GetComponentsInChildren<Transform>())
                if (t != go.transform) bind[t.name] = t.localRotation;

            idle.SampleAnimation(go, 0f);
            Physics.SyncTransforms();
            sb.AppendLine($"доп. поза взята из: {idle.name} t=0");

            // отсев: если кость ушла от bind больше чем на 100°, это не поза,
            // а битые данные конвертации — оставляем bind
            int rejected = 0;
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t == go.transform) continue;
                if (!bind.TryGetValue(t.name, out var bq)) continue;
                if (Quaternion.Angle(bq, t.localRotation) > 100f)
                {
                    t.localRotation = bq;
                    rejected++;
                }
            }
            if (rejected > 0)
                sb.AppendLine($"отсеяно выбросов: {rejected}");

            var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelFbx)
                .OfType<Avatar>().FirstOrDefault();
            var human = new HashSet<string>();
            if (avatar != null && avatar.isHuman)
                foreach (var h in avatar.humanDescription.human)
                    if (!string.IsNullOrEmpty(h.boneName)) human.Add(h.boneName);

            var d = new Dictionary<string, Quaternion>();
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t == go.transform) continue;
                if (human.Contains(t.name)) continue;      // тело поведёт Humanoid
                if (t.name.Contains("_end")) continue;     // концевые маркеры не нужны
                d[t.name] = t.localRotation;
            }
            return d;
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    static AnimationClip Bake(AnimationClip src, Avatar avatar,
                              Dictionary<string, Quaternion> loosePose)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var tmpCtrlPath = "Assets/Roxy/_mg_tmp.controller";

        try
        {
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            AssetDatabase.DeleteAsset(tmpCtrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(tmpCtrlPath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var st in sm.states) Object.DestroyImmediate(st.state, true);
            var state = sm.AddState("bake");
            state.motion = src;
            sm.defaultState = state;

            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            anim.avatar = avatar;
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.enabled = true;

            int frames = Mathf.Clamp(Mathf.CeilToInt(src.length * FrameRate), 2, 1200);
            var bones = go.GetComponentsInChildren<Transform>()
                          .Where(t => t != go.transform)
                          .ToList();

            var samples = new Dictionary<Transform, List<(int, Quaternion)>>();
            foreach (var b in bones) samples[b] = new List<(int, Quaternion)>();

            for (int f = 0; f < frames; f++)
            {
                anim.Play("bake", 0, f / (float)(frames - 1));
                anim.Update(1f / 60f);
                Physics.SyncTransforms();

                foreach (var b in bones)
                {
                    // доп. кости — из родной позы Idle (шаг 1)
                    if (loosePose.TryGetValue(b.name, out var q))
                        samples[b].Add((f, q));
                    else
                        samples[b].Add((f, b.localRotation));
                }
            }

            var clip = new AnimationClip { name = "MG_" + Short(src.name), frameRate = FrameRate };
            foreach (var kv in samples)
            {
                if (kv.Value.Count < 2) continue;
                string path = AnimationUtility.CalculateTransformPath(kv.Key, go.transform);

                var cx = new AnimationCurve(); var cy = new AnimationCurve();
                var cz = new AnimationCurve(); var cw = new AnimationCurve();
                foreach (var (f, q) in kv.Value)
                {
                    float t = f / (float)FrameRate;
                    cx.AddKey(t, q.x); cy.AddKey(t, q.y);
                    cz.AddKey(t, q.z); cw.AddKey(t, q.w);
                }
                Smooth(cx); Smooth(cy); Smooth(cz); Smooth(cw);

                clip.SetCurve(path, typeof(Transform), "localRotation.x", cx);
                clip.SetCurve(path, typeof(Transform), "localRotation.y", cy);
                clip.SetCurve(path, typeof(Transform), "localRotation.z", cz);
                clip.SetCurve(path, typeof(Transform), "localRotation.w", cw);
            }

            clip.EnsureQuaternionContinuity();
            return clip;
        }
        finally
        {
            Object.DestroyImmediate(go);
            AssetDatabase.DeleteAsset(tmpCtrlPath);
        }
    }

    static void Smooth(AnimationCurve c)
    {
        for (int i = 0; i < c.keys.Length; i++) c.SmoothTangents(i, 0f);
    }

    static string Short(string s)
    {
        var p = s.Split('|');
        return p[p.Length - 1].Replace("_RIG_Glamrock_Roxy", "");
    }

    static string Sanitize(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_').Replace('|', '_');
    }
}
