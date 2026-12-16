using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Собирает .anim из данных рантайм-пекаря.
/// Читает текстовый файл, который записал RuntimeBaker в собранном плеере.
/// </summary>
public static class JsonToAnim
{
    const string InFile = @"C:\SAIRON\Roxy\Docs\baked.txt";
    const string OutDir = "Assets/Roxy/Animations/RuntimeBaked";
    const int FPS = 30;

    [MenuItem("Roxy/Собрать anim из рантайм-данных")]
    public static void Run()
    {
        if (!File.Exists(InFile)) { Debug.LogError("[J2A] нет файла " + InFile); return; }
        Directory.CreateDirectory(OutDir);

        var lines = File.ReadAllLines(InFile);
        int i = 0, made = 0;

        while (i < lines.Length)
        {
            if (!lines[i].StartsWith("CLIP ")) { i++; continue; }
            string clipName = lines[i].Substring(5).Trim();
            i++;

            float len = 0f; int frames = 0, bones = 0;
            if (i < lines.Length && lines[i].StartsWith("LEN ")) { float.TryParse(lines[i].Substring(4), NumberStyles.Float, CultureInfo.InvariantCulture, out len); i++; }
            if (i < lines.Length && lines[i].StartsWith("FRAMES ")) { int.TryParse(lines[i].Substring(7), out frames); i++; }
            if (i < lines.Length && lines[i].StartsWith("BONES ")) { int.TryParse(lines[i].Substring(6), out bones); i++; }

            var clip = new AnimationClip { name = "R_" + Sanitize(clipName), frameRate = FPS };
            int curveCount = 0;

            while (i < lines.Length && !lines[i].StartsWith("END"))
            {
                if (!lines[i].StartsWith("BONE ")) { i++; continue; }
                string path = lines[i].Substring(5).Trim();
                i++;

                var cx = new AnimationCurve(); var cy = new AnimationCurve();
                var cz = new AnimationCurve(); var cw = new AnimationCurve();
                int f = 0;

                while (i < lines.Length && lines[i].StartsWith("Q "))
                {
                    var p = lines[i].Substring(2).Split(' ');
                    if (p.Length >= 4)
                    {
                        float x = F(p[0]), y = F(p[1]), z = F(p[2]), w = F(p[3]);
                        float t = f / (float)FPS;
                        cx.AddKey(t, x); cy.AddKey(t, y);
                        cz.AddKey(t, z); cw.AddKey(t, w);
                    }
                    f++; i++;
                }

                if (cx.keys.Length > 1)
                {
                    clip.SetCurve(path, typeof(Transform), "localRotation.x", cx);
                    clip.SetCurve(path, typeof(Transform), "localRotation.y", cy);
                    clip.SetCurve(path, typeof(Transform), "localRotation.z", cz);
                    clip.SetCurve(path, typeof(Transform), "localRotation.w", cw);
                    curveCount += 4;
                }
            }
            i++;  // END

            clip.EnsureQuaternionContinuity();

            string n = clipName.ToLowerInvariant();
            bool loop = n.Contains("idle") || n.Contains("walk") || n.Contains("run") || n.Contains("turn");
            if (n.Contains("jump")) loop = false;
            clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;



            string outPath = Path.Combine(OutDir, clip.name + ".anim").Replace('\\', '/');
            AssetDatabase.DeleteAsset(outPath);
            AssetDatabase.CreateAsset(clip, outPath);

            // loopTime через сериализованные свойства: AnimationUtility
            // на .anim-ассетах не сохраняет настройку
            var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
            if (saved != null)
            {
                var so = new SerializedObject(saved);
                var st = so.FindProperty("m_AnimationClipSettings");
                if (st != null)
                {
                    var lt = st.FindPropertyRelative("m_LoopTime");
                    if (lt != null) lt.boolValue = loop;
                    var ls = st.FindPropertyRelative("m_LoopBlend");
                    if (ls != null) ls.boolValue = loop;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(saved);
                AssetDatabase.SaveAssets();
            }
            made++;
            Debug.Log($"[J2A] {clip.name}: кадров={frames}, кривых={curveCount}");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[J2A] собрано клипов: {made}");
    }

    static float F(string s)
    {
        float v;
        float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        return v;
    }

    static string Sanitize(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_').Replace('|', '_');
    }
}
