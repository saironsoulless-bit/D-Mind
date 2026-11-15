// RoxyShot.cs (Editor) — рендер кадра сцены в PNG, чтобы посмотреть глазами.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

public class RoxyShot
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);

        var root = GameObject.Find("Root_jnt_02");
        var head = GameObject.Find("Head_jnt_06");
        var footL = GameObject.Find("L_Toe_jnt_057");
        var footR = GameObject.Find("R_Toe_jnt_061");

        // камера сбоку-спереди, чтобы видно тело целиком
        var camGo = new GameObject("ShotCam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 40f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.15f, 0.15f, 0.18f, 1f);

        Vector3 body = (head.transform.position + new Vector3(0, footL.transform.position.y, 0)) * 0.5f;
        camGo.transform.position = body + new Vector3(2.6f, 0.35f, 3.2f);
        camGo.transform.LookAt(body);

        // свет
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.4f;
        sun.transform.rotation = Quaternion.Euler(45f, 35f, 0f);

        var rt = new RenderTexture(900, 1200, 24);
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(900, 1200, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 900, 1200), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        Directory.CreateDirectory(@"D:\Mind\_shots");
        File.WriteAllBytes(@"D:\Mind\_shots\roxy_scene.png", tex.EncodeToPNG());

        Debug.Log($"Shot: сохранён D:\\Mind\\_shots\\roxy_scene.png "
                  + $"тазY={root.transform.position.y:F3} головаY={head.transform.position.y:F3} "
                  + $"стопаL_Y={footL.transform.position.y:F3} стопаR_Y={footR.transform.position.y:F3}");
        EditorApplication.Exit(0);
    }
}