using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// Diagnostic helper written for THIS report (not from the original project).
// Consumes JSON written by: stage12_glb_retarget.py --glb X.glb --clip N --unity-format --out result.json
// JSON: { "clip": "...", "fps": 30, "frames": N, "bones": ["Armature/Hips", ...], "samples": [x,y,z,w, ...] }
public static class RetargetJsonToAnim
{
    [Serializable] class Dump { public string clip; public int fps; public int frames; public string[] bones; public float[] samples; }

    // Edit these two paths, then run: Unity -batchmode -projectPath ... -executeMethod RetargetJsonToAnim.Build -quit
    static string InFile = @"C:\SAIRON\RoxyDiag_Retarget\validated_out\W_Glamrock_Roxy_PounceAntic.unity.json";
    static string OutDir = "Assets/Roxy/Animations/Retargeted";
    

    [MenuItem("RoxyDiag/Собрать Generic clips из JSON")]
    public static void Build()
    {
        Directory.CreateDirectory(OutDir);
        var d = JsonUtility.FromJson<Dump>(File.ReadAllText(InFile));
        if (d == null || d.bones == null || d.bones.Length == 0) { Debug.LogError("[RetargetJson] bad JSON"); return; }
        if (d.samples.Length != d.bones.Length * d.frames * 4) { Debug.LogError("[RetargetJson] samples length mismatch"); return; }
        string clipName = d.clip.Replace('|', '_').Replace(' ', '_');
        int fps = d.fps > 0 ? d.fps : 30;
        var clip = new AnimationClip { name = clipName, frameRate = fps };
        
        for (int b = 0; b < d.bones.Length; b++)
        {
            var cx = new AnimationCurve(); var cy = new AnimationCurve(); var cz = new AnimationCurve(); var cw = new AnimationCurve();
            for (int f = 0; f < d.frames; f++)
            {
                int k = (f * d.bones.Length + b) * 4; // samples are FRAME-major (see check_unity_layout.py)
                float t = f / (float)fps;
                cx.AddKey(t, d.samples[k]); cy.AddKey(t, d.samples[k + 1]); cz.AddKey(t, d.samples[k + 2]); cw.AddKey(t, d.samples[k + 3]);
            }
            clip.SetCurve(d.bones[b], typeof(Transform), "localRotation.x", cx);
            clip.SetCurve(d.bones[b], typeof(Transform), "localRotation.y", cy);
            clip.SetCurve(d.bones[b], typeof(Transform), "localRotation.z", cz);
            clip.SetCurve(d.bones[b], typeof(Transform), "localRotation.w", cw);
        }
        clip.EnsureQuaternionContinuity();
        string path = OutDir + "/" + clipName + ".anim";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(clip, path);
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("[RetargetJson] wrote " + path + " curves=" + d.bones.Length + " frames=" + d.frames + " len=" + clip.length + " range=" + clip.frameRate);
    }
}


