using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// СВЕРКА ХВОСТА И ВОЛОС В МИРОВОМ ПРОСТРАНСТВЕ.
///
/// GLB: rest = ZeroPos (на GLB это T-поза) — эталон.
/// Наша модель: что реально запеклось.
///
/// Сравниваем мировые направления сегментов и позиции голов костей.
/// </summary>
public static class LooseWorldCompare
{
    const string GlbPath = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string ModelFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Сверить хвост и волосы в мире")]
    public static void Run()
    {
        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
        var mdlPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        if (glbPrefab == null || mdlPrefab == null) { Debug.LogError("нет префабов"); return; }

        var glb = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
        var mdl = (GameObject)PrefabUtility.InstantiatePrefab(mdlPrefab);

        try
        {
            glb.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mdl.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // ВАЖНО: отключить Animator мало — кости остаются в позе последнего
            // клипа. Rebind() возвращает скелет в ИСТИННУЮ bind-позу.
            foreach (var a in glb.GetComponentsInChildren<Animator>(true))
            { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }
            foreach (var a in mdl.GetComponentsInChildren<Animator>(true))
            { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }

            // GLB: НИКАКОГО сэмплирования — берём чистую bind/rest позу.
            // На GLB rest-поза и есть T (ZEROPOS_Rig). Сэмплирование клипа
            // подменяло её случайной анимацией.
            Debug.Log("[Compare] GLB: используется REST/bind поза, клипы не применяются");

            Physics.SyncTransforms();

            var sb = new StringBuilder();
            sb.AppendLine("=== ХВОСТ И ВОЛОСЫ: GLB(ZeroPos) vs НАША МОДЕЛЬ ===");

            var glbMap = Index(glb);
            var mdlMap = Index(mdl);

            var names = mdlMap.Keys
                .Where(IsLoose)
                .Where(n => glbMap.ContainsKey(n))
                .OrderBy(n => n)
                .ToList();

            sb.AppendLine($"костей для сверки: {names.Count}");
            sb.AppendLine();
            sb.AppendLine($"{"кость",-32} {"угол°",8} {"смещение",10}   вывод");

            int bad = 0, ok = 0;
            foreach (var n in names)
            {
                Vector3 dG = Dir(glbMap[n]);
                Vector3 dM = Dir(mdlMap[n]);
                float ang = Vector3.Angle(dG, dM);
                float dist = Vector3.Distance(glbMap[n].position, mdlMap[n].position);

                string verdict;
                if (ang < 25f) { verdict = "OK"; ok++; }
                else if (ang < 60f) { verdict = "терпимо"; ok++; }
                else { verdict = "*** ВЫВЕРНУТО ***"; bad++; }

                sb.AppendLine($"{n,-32} {ang,7:F1} {dist,10:F3}   {verdict}");
            }

            sb.AppendLine();
            sb.AppendLine($"ИТОГО: OK={ok}, СЛОМАНО={bad} из {names.Count}");

            // самые проблемные
            var worst = names
                .Select(n => (n, ang: Vector3.Angle(Dir(glbMap[n]), Dir(mdlMap[n]))))
                .OrderByDescending(x => x.ang)
                .Take(6).ToList();

            sb.AppendLine();
            sb.AppendLine("--- ХУЖЕ ВСЕГО ---");
            foreach (var (n, ang) in worst)
                sb.AppendLine($"  {n,-32} {ang:F1}°");

            Debug.Log(sb.ToString());

            // ---- рендер обоих для сравнения ----
            Directory.CreateDirectory(OutDir);
            RenderBoth(glb, mdl, OutDir + "/CMP_loose.png");
        }
        finally
        {
            Object.DestroyImmediate(glb);
            Object.DestroyImmediate(mdl);
        }
    }

    static void RenderBoth(GameObject glb, GameObject mdl, string path)
    {
        // ставим рядом
        glb.transform.position = new Vector3(-1.1f, 0f, 0f);
        mdl.transform.position = new Vector3(1.1f, 0f, 0f);
        Physics.SyncTransforms();

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 42f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.11f, 0.13f);
        camGo.transform.position = new Vector3(0f, 1.0f, 4.6f);
        camGo.transform.LookAt(new Vector3(0f, 0.9f, 0f));

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.4f;
        sunGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

        const int W = 1400, H = 1000;
        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Debug.Log($"[Compare] {path}");

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(sunGo);
    }

    static Vector3 Dir(Transform t)
    {
        foreach (Transform c in t)
        {
            Vector3 d = c.position - t.position;
            if (d.sqrMagnitude > 1e-8f) return d.normalized;
        }
        return Vector3.up;
    }

    static bool IsLoose(string n)
    {
        string s = n.ToLowerInvariant();
        return s.Contains("tail") || s.Contains("hair");
    }

    static Dictionary<string, Transform> Index(GameObject g)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in g.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }
}
