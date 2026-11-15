// RoxyCheck.cs (Editor) — проверка сцены: камера, меши, и рендер скриншота.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

public class RoxyCheck
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);

        // камера
        var cam = Camera.main;
        Debug.Log($"Check: Camera.main={(cam != null)} " +
                  $"{(cam != null ? cam.transform.position.ToString() : "")}");

        // сколько костей и мешей
        var root = GameObject.Find("Root_jnt_02");
        int bodies = 0, meshes = 0, withRot = 0;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            var ab = t.GetComponent<ArticulationBody>();
            if (ab != null) bodies++;
            var mf = t.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) meshes++;
            var q = t.localRotation;
            if (Mathf.Abs(q.x) + Mathf.Abs(q.y) + Mathf.Abs(q.z) > 0.001f) withRot++;
        }
        Debug.Log($"Check: тел={bodies} мешей={meshes} с поворотом={withRot}");

        // проверка ключевых костей
        foreach (var nm in new[] { "Root_jnt_02", "Head_jnt_06", "L_UpperLeg_jnt_054", "L_Shoulder_jnt_028" })
        {
            var t = GameObject.Find(nm);
            if (t == null) { Debug.Log($"Check: {nm} НЕТ"); continue; }
            Debug.Log($"Check: {nm} q={t.transform.localRotation.eulerAngles} "
                      + $"mesh={(t.GetComponent<MeshFilter>() != null ? t.GetComponent<MeshFilter>().sharedMesh?.name : "нет")}");
        }

        // рендер
        if (cam == null)
        {
            var cg = new GameObject("ShotCam");
            cam = cg.AddComponent<Camera>();
        }
        var rt = new RenderTexture(900, 1200, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(900, 1200, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 900, 1200), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        Directory.CreateDirectory(@"D:\Mind\_shots");
        File.WriteAllBytes(@"D:\Mind\_shots\roxy_fixed.png", tex.EncodeToPNG());
        Debug.Log("Check: скриншот D:\\Mind\\_shots\\roxy_fixed.png");

        EditorApplication.Exit(0);
    }
}