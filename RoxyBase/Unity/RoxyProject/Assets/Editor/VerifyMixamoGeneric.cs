using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ПРОВЕРКА ЗАПЕЧЁННЫХ MIXAMO-КЛИПОВ.
/// Рендер + замер: хвост и лицо должны совпадать с опорной позой TalkIdle,
/// а не стоять в bind.
/// </summary>
public static class VerifyMixamoGeneric
{
    const string ModelFbx = "Assets/Roxy/Model/talking_roxy.fbx";
    const string Dir = "Assets/Roxy/Animations/MixamoGeneric";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Проверить Mixamo-Generic")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        var walk = AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir + "/MG_Walking.anim");
        var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir + "/MG_Dwarf_Idle.anim");

        if (prefab == null || walk == null) { Debug.LogError("[VMG] нет ассетов"); return; }

        var sb = new StringBuilder();
        sb.AppendLine("=== ПРОВЕРКА ЗАПЕЧЁННЫХ КЛИПОВ ===");

        foreach (var (clip, label, t) in new[]
        {
            (walk, "walk", walk.length * 0.35f),
            (idle, "idle", idle.length * 0.5f),
        })
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var a in go.GetComponentsInChildren<Animator>(true))
            { a.runtimeAnimatorController = null; a.enabled = false; }

            clip.SampleAnimation(go, t);
            Physics.SyncTransforms();

            // замер направлений
            var all = go.GetComponentsInChildren<Transform>();
            Transform F(string n) => all.FirstOrDefault(c => c.name == n);
            void Seg(string lbl, string a, string b)
            {
                var ta = F(a); var tb = F(b);
                if (ta == null || tb == null) { sb.AppendLine($"  {lbl}: нет костей"); return; }
                Vector3 d = (tb.position - ta.position).normalized;
                sb.AppendLine($"  {lbl,-16} ({d.x:F2}, {d.y:F2}, {d.z:F2})");
            }

            sb.AppendLine();
            sb.AppendLine($"--- {clip.name} t={t:F2} ---");
            Seg("хвост база", "TailBase_jnt_079_127", "TailB_jnt_080_128");
            Seg("хвост конец", "TailE_jnt_083_131", "TailEND_jnt_085_133");
            Seg("волосы", "HairB_jnt_028_50", "HairC_jnt_029_51");
            Seg("ухо L", "L_Ear_jnt_018_38", "L_EarEND_jnt_020_40");

            // рендер
            // Fit отключён: габариты после ретаргета врут, модель схлопывалась
            Render(go, $"{OutDir}/MG_{label}.png");
            Object.DestroyImmediate(go);
        }

        Debug.Log(sb.ToString());
    }

    static void Fit(GameObject go, float h)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        if (b.size.y < 1e-4f) return;
        go.transform.localScale *= h / b.size.y;
        Physics.SyncTransforms();
        rs = go.GetComponentsInChildren<Renderer>();
        b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0f, -b.min.y, 0f);
        Physics.SyncTransforms();
    }

    static void Render(GameObject go, string path)
    {
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.3f;
        sunGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 40f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
        camGo.transform.position = new Vector3(1.6f, 1.1f, 2.8f);
        camGo.transform.LookAt(new Vector3(0f, 0.95f, 0f));

        const int W = 1000, H = 1100;
        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Debug.Log($"[VMG] {path}");

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(sunGo);
    }
}
