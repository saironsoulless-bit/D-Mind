using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РЕНДЕР: руки после снятия фиксатора. Смотрим глазами.
/// </summary>
public static class RoxyArmRender
{
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Рендер рук")]
    public static void Run()
    {
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        // камера
        var camGo = GameObject.Find("Main Camera");
        if (camGo == null)
        {
            camGo = new GameObject("Main Camera");
            camGo.AddComponent<Camera>();
            camGo.tag = "MainCamera";
        }
        var cam = camGo.GetComponent<Camera>();
        if (cam == null) cam = camGo.AddComponent<Camera>();
        cam.transform.position = new Vector3(0f, 1.1f, -2.4f);
        cam.transform.LookAt(new Vector3(0f, 0.95f, 0f));
        cam.fieldOfView = 50f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.18f, 0.20f, 0.24f);

        // свет
        if (GameObject.Find("KeyLight") == null)
        {
            var l = new GameObject("KeyLight");
            var lc = l.AddComponent<Light>();
            lc.type = LightType.Directional;
            lc.intensity = 1.4f;
            lc.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
        }

        Directory.CreateDirectory(OutDir);

        // 1. на фиксаторе
        rig.SetFrozen(true);
        mus.PrepareForStance();
        Physics.SyncTransforms();
        Render(cam, $"{OutDir}/arm_01_frozen.png");

        // 2. снят, 0.5 с
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        for (int i = 0; i < 30; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Render(cam, $"{OutDir}/arm_02_half_sec.png");

        // 3. снят, 1.5 с
        for (int i = 0; i < 60; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        Render(cam, $"{OutDir}/arm_03_1p5_sec.png");

        // 4. вид сбоку
        cam.transform.position = new Vector3(2.2f, 1.1f, 0f);
        cam.transform.LookAt(new Vector3(0f, 0.95f, 0f));
        Render(cam, $"{OutDir}/arm_04_side.png");

        // 5. вид сверху
        cam.transform.position = new Vector3(0f, 2.4f, -1.2f);
        cam.transform.LookAt(new Vector3(0f, 0.9f, 0f));
        Render(cam, $"{OutDir}/arm_05_top.png");

        Debug.Log("[ARM] рендеры готовы");
        EditorApplication.Exit(0);
    }

    static void Render(Camera cam, string path)
    {
        int w = 900, h = 900;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
        Debug.Log($"[ARM] {path}");
    }
}