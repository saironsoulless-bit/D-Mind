using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СНИМОК ХВОСТА ИЗ РЕАЛЬНОЙ СЦЕНЫ СБОРКИ.
///
/// Прошлая версия строила скелет своей копией кода порта и показывала
/// не то, что реально собирается. Теперь открываем Stage12_Master.unity
/// и снимаем ровно тот объект, который уходит в плеер.
/// </summary>
public static class TailShot2
{
    const string ScenePath = "Assets/Scenes/Stage12_Master.unity";
    const string Out = "C:/SAIRON/Roxy/Docs/screens/TAIL_scene.png";

    [MenuItem("Roxy/Снимок хвоста из сцены")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var model = GameObject.Find("ROXY_MASTER");
        if (model == null)
        {
            Debug.LogError("[TS2] в сцене нет ROXY_MASTER");
            return;
        }

        // ставим Idle и даём аниматору посчитать
        var anim = model.GetComponentInChildren<Animator>();
        if (anim != null)
        {
            anim.enabled = true;
            anim.Play("W_Roxy_Idle_LOOP", 0, 0f);
            anim.Update(0f);
            anim.Update(1f / 30f);
        }
        Physics.SyncTransforms();

        // дамп костей хвоста из сцены
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== ХВОСТ В СЦЕНЕ ===");
        foreach (var t in model.GetComponentsInChildren<Transform>()
                     .Where(x => x.name.ToLowerInvariant().Contains("tail"))
                     .OrderBy(x => Depth(x)))
            sb.AppendLine($"  {t.name,-32} <- {(t.parent != null ? t.parent.name : "нет"),-22} " +
                          $"({t.position.x:F2},{t.position.y:F2},{t.position.z:F2})");
        Debug.Log(sb.ToString());

        // камера на хвост
        var sunGo = new GameObject("TSun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.4f;
        sunGo.transform.rotation = Quaternion.Euler(35f, 160f, 0f);

        var camGo = new GameObject("TCam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 45f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.11f, 0.14f);
        camGo.transform.position = new Vector3(0.6f, 0.85f, -2.4f);
        camGo.transform.LookAt(new Vector3(0f, 0.75f, -0.35f));

        const int W = 900, H = 900;
        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Out, tex.EncodeToPNG());
        Debug.Log($"[TS2] {Out}");

        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(sunGo);
    }

    static int Depth(Transform t)
    {
        int d = 0;
        while (t.parent != null) { t = t.parent; d++; }
        return d;
    }
}
