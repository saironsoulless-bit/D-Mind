using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Переносит текстуры с GLB-материалов на материалы FBX-тела.
///
/// Проблема: у FBX-материалов (MAT_RoxyBody, MI_Roxy_Hair,
/// MAT_EmissiveEye_Roxy) текстуры не назначены, поэтому тело белое.
/// У GLB те же материалы с текстурами image_0 (тело), image_3 (волосы),
/// image_5 (глаза).
///
/// Сопоставление — по ключевым словам в имени материала.
/// </summary>
public class TexturePorter : MonoBehaviour
{
    [Header("Мастер (FBX) — куда накладывать")]
    public GameObject masterRig;

    [Header("Источник текстур (GLB)")]
    public GameObject sourceRig;

    [Header("Результат")]
    public int applied;
    public readonly List<string> log = new List<string>();

    static readonly string[] BodyKeys = { "body", "skin", "fur" };
    static readonly string[] HairKeys = { "hair" };
    static readonly string[] EyeKeys = { "eye", "emissive" };

    public void Apply()
    {
        applied = 0;
        log.Clear();

        if (masterRig == null || sourceRig == null)
        {
            Debug.LogError("[TexturePorter] нужны masterRig и sourceRig");
            return;
        }

        // все текстуры источника
        var srcByKind = new Dictionary<string, List<Texture>>();
        srcByKind["body"] = new List<Texture>();
        srcByKind["hair"] = new List<Texture>();
        srcByKind["eye"] = new List<Texture>();

        foreach (var r in sourceRig.GetComponentsInChildren<Renderer>(true))
        {
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                var tex = GetMainTexture(m);
                if (tex == null) continue;

                string kind = Classify(m.name);
                if (!srcByKind[kind].Contains(tex)) srcByKind[kind].Add(tex);
            }
        }

        foreach (var k in new[] { "body", "hair", "eye" })
            log.Add($"источник {k}: {srcByKind[k].Count} текстур");

        // наложение на мастер
        var renderers = masterRig.GetComponentsInChildren<Renderer>(true);
        foreach (var r in renderers)
        {
            var mats = r.sharedMaterials;
            var newMats = new Material[mats.Length];

            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                if (src == null) { newMats[i] = null; continue; }

                string kind = Classify(src.name);
                var pool = srcByKind[kind];

                if (pool.Count == 0)
                {
                    newMats[i] = src;
                    log.Add($"НЕТ текстуры для слота '{src.name}' ({kind})");
                    continue;
                }

                // берём первую подходящую (или по индексу слота, если их несколько)
                var tex = pool[Mathf.Min(i, pool.Count - 1)];

                var nm = new Material(Shader.Find("Standard"));
                nm.name = src.name + "_Textured";
                nm.mainTexture = tex;
                nm.SetFloat("_Glossiness", 0.15f);
                nm.SetFloat("_Metallic", 0.0f);

                newMats[i] = nm;
                applied++;
                log.Add($"'{src.name}' <- '{tex.name}' ({kind})");
            }
            r.sharedMaterials = newMats;
        }

        Debug.Log($"[TexturePorter] назначено текстур: {applied}");
        foreach (var l in log) Debug.Log("    " + l);
    }

    static Texture GetMainTexture(Material m)
    {
        if (m.HasProperty("_BaseMap")) { var t = m.GetTexture("_BaseMap"); if (t != null) return t; }
        if (m.HasProperty("_MainTex")) { var t = m.GetTexture("_MainTex"); if (t != null) return t; }
        return m.mainTexture;
    }

    static string Classify(string materialName)
    {
        string n = materialName.ToLowerInvariant();
        foreach (var k in HairKeys) if (n.Contains(k)) return "hair";
        foreach (var k in EyeKeys) if (n.Contains(k)) return "eye";
        foreach (var k in BodyKeys) if (n.Contains(k)) return "body";
        return "body";
    }

    // ------------------------------------------------------------------
    // Режим «палитра»: чистые цвета по слотам вместо битых текстур.
    // У FBX-меша нет своих текстур, а игровые UV не совпадают —
    // поэтому тело красится в цвета Roxy по назначению материала.
    // ------------------------------------------------------------------
    public void ApplyPalette(GameObject master)
    {
        applied = 0;
        log.Clear();
        if (master == null) { Debug.LogError("[TexturePorter] нет master"); return; }

        var palette = new Dictionary<string, Color>
        {
            // светлая серебристо-серая шерсть/кожа
            ["body"] = new Color(0.72f, 0.74f, 0.78f),
            // почти белые волосы с холодным оттенком
            ["hair"] = new Color(0.88f, 0.87f, 0.92f),
            // светящиеся жёлто-зелёные глаза
            ["eye"]  = new Color(0.85f, 0.92f, 0.45f),
        };

        foreach (var r in master.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            var newMats = new Material[mats.Length];

            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                string kind = src != null ? Classify(src.name) : "body";
                var col = palette[kind];

                var nm = new Material(Shader.Find("Standard"));
                nm.name = (src != null ? src.name : "mat" + i) + "_Solid";
                nm.color = col;
                nm.SetFloat("_Glossiness", kind == "eye" ? 0.75f : 0.25f);
                nm.SetFloat("_Metallic", 0f);

                if (kind == "eye")
                {
                    nm.EnableKeyword("_EMISSION");
                    nm.SetColor("_EmissionColor", col * 0.55f);
                }

                newMats[i] = nm;
                applied++;
                log.Add($"'{src?.name}' -> цвет {kind}");
            }
            r.sharedMaterials = newMats;
        }

        Debug.Log($"[TexturePorter] палитра применена к слотам: {applied}");
    }
}
