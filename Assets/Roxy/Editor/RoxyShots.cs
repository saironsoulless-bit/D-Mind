// RoxyShots.cs (Editor) — рендер тела с 4 сторон, чтобы глазами проверить сборку.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

public class RoxyShots
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");

        // габариты тела
        Bounds b = new Bounds(); bool first = true;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var m = mf.transform.localToWorldMatrix;
            foreach (var v in mf.sharedMesh.vertices)
            {
                Vector3 w = m.MultiplyPoint3x4(v);
                if (first) { b = new Bounds(w, Vector3.zero); first = false; } else b.Encapsulate(w);
            }
        }
        Vector3 c = b.center;
        float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
        float dist = size * 1.35f;

        Directory.CreateDirectory(@"D:\Mind\_shots");

        // свет
        var light = new GameObject("ShotLight").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;
        light.transform.rotation = Quaternion.Euler(40f, 30f, 0f);

        var camGo = new GameObject("ShotCam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 35f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.12f, 0.15f);

        var views = new (string name, Vector3 dir)[] {
            ("front", new Vector3(0, 0.05f, 1)),
            ("side",  new Vector3(1, 0.05f, 0)),
            ("back",  new Vector3(0, 0.05f, -1)),
            ("iso",   new Vector3(0.8f, 0.35f, 0.8f)),
        };

        foreach (var (name, dir) in views)
        {
            camGo.transform.position = c + dir.normalized * dist;
            camGo.transform.LookAt(c);
            var rt = new RenderTexture(700, 900, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(700, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 700, 900), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes($@"D:\Mind\_shots\roxy_{name}.png", tex.EncodeToPNG());
            Debug.Log($"Shots: roxy_{name}.png");
        }

        Debug.Log($"Shots: габарит центр={c} размер=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2})");
        EditorApplication.Exit(0);
    }
}