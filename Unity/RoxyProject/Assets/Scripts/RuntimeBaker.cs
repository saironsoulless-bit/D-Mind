using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// РАНТАЙМ-ПЕКАРЬ Mixamo -> данные для .anim.
///
/// Почему в билде: в batchmode редактора Unity не продвигает Humanoid-клип
/// по времени (замерено: поза не меняется). В собранном плеере игровой цикл
/// есть, поэтому там сэмплирование работает.
///
/// Пишет текстовый файл с локальными поворотами всех костей по кадрам.
/// Редакторный скрипт JsonToAnim потом собирает из него .anim.
/// </summary>
public class RuntimeBaker : MonoBehaviour
{
    public Animator animator;
    public string outFile = @"C:\SAIRON\Roxy\Docs\baked.txt";
    public int frameRate = 30;
    public bool bakeOnStart = true;

    readonly List<string> _clipNames = new List<string>();
    bool _done;

    void Start()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null) { Debug.LogError("[RBake] нет Animator"); return; }
        if (bakeOnStart) BakeAll();
    }

    public void BakeAll()
    {
        if (_done) return;
        _done = true;

        var ctrl = animator.runtimeAnimatorController;
        if (ctrl == null) { Debug.LogError("[RBake] нет контроллера"); return; }

        var clips = ctrl.animationClips;
        Debug.Log($"[RBake] клипов: {clips.Length}");

        var sb = new StringBuilder();
        var bones = animator.GetComponentsInChildren<Transform>();
        var root = animator.transform;

        foreach (var clip in clips)
        {
            if (clip == null || clip.length < 0.02f) continue;
            _clipNames.Add(clip.name);

            int frames = Mathf.Clamp(Mathf.CeilToInt(clip.length * frameRate), 2, 1200);
            sb.AppendLine("CLIP " + clip.name);
            sb.AppendLine("LEN " + clip.length.ToString("F4", CultureInfo.InvariantCulture));
            sb.AppendLine("FRAMES " + frames);
            sb.AppendLine("BONES " + bones.Length);

            // снимаем покадрово
            var acc = new Dictionary<Transform, Quaternion[]>();
            foreach (var b in bones) acc[b] = new Quaternion[frames];

            for (int f = 0; f < frames; f++)
            {
                float t = clip.length * f / (frames - 1f);
                animator.Play(clip.name, 0, Mathf.Clamp01(f / (float)(frames - 1)));
                animator.Update(1f / frameRate);
                Physics.SyncTransforms();
                foreach (var b in bones) acc[b][f] = b.localRotation;
            }

            foreach (var b in bones)
            {
                if (b == root) continue;
                string path = BuildPath(b, root);
                sb.AppendLine("BONE " + path);
                var rots = acc[b];
                for (int f = 0; f < rots.Length; f++)
                {
                    var q = rots[f];
                    sb.AppendLine("Q " + q.x.ToString("F6", CultureInfo.InvariantCulture)
                                    + " " + q.y.ToString("F6", CultureInfo.InvariantCulture)
                                    + " " + q.z.ToString("F6", CultureInfo.InvariantCulture)
                                    + " " + q.w.ToString("F6", CultureInfo.InvariantCulture));
                }
            }
            sb.AppendLine("END");
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outFile));
            File.WriteAllText(outFile, sb.ToString());
            Debug.Log($"[RBake] записано: {outFile} ({sb.Length} символов), клипов {_clipNames.Count}");
        }
        catch (System.Exception e) { Debug.LogError("[RBake] " + e.Message); }
    }

    static string BuildPath(Transform t, Transform root)
    {
        var parts = new List<string>();
        while (t != null && t != root)
        {
            parts.Insert(0, t.name);
            t = t.parent;
        }
        return string.Join("/", parts);
    }
}
