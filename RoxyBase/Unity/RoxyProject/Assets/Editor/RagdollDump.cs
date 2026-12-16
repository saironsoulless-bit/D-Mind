using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАМЕР: выгружает реальный мастер-скелет из Stage12_Master.unity.
/// Ничего не меняет. Пишет C:/SAIRON/Roxy/Docs/ragdoll_bones.csv и .log
/// </summary>
public static class RagdollDump
{
    const string ScenePath = "Assets/Scenes/Stage12_Master.unity";
    const string OutCsv = "C:/SAIRON/Roxy/Docs/ragdoll_bones.csv";
    const string OutLog = "C:/SAIRON/Roxy/Docs/ragdoll_bones.log";

    [MenuItem("Roxy/Ragdoll — дамп скелета")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { Debug.LogError("[RD] ROXY_MASTER не найден"); return; }

        var sb = new StringBuilder();
        sb.AppendLine("depth,name,parent,localPosX,localPosY,localPosZ,worldPosX,worldPosY,worldPosZ,worldRotW,worldRotX,worldRotY,worldRotZ,lossyScaleX,hasRenderer,hasSkinned");
        var ci = CultureInfo.InvariantCulture;

        var all = root.GetComponentsInChildren<Transform>(true);
        sb.AppendLine($"# TOTAL TRANSFORMS: {all.Length}");
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        sb.AppendLine($"# RENDERERS: {renderers.Length}");

        foreach (var t in all)
        {
            int depth = 0;
            var p = t.parent;
            while (p != null && p != root.transform) { depth++; p = p.parent; }
            if (t == root.transform) depth = -1;

            var lp = t.localPosition;
            var wp = t.position;
            var wr = t.rotation;
            var ls = t.lossyScale;
            bool hr = t.GetComponent<Renderer>() != null;
            bool hs = t.GetComponent<SkinnedMeshRenderer>() != null;
            string parentName = t.parent != null ? t.parent.name : "";

            sb.AppendLine(string.Join(",", new[]
            {
                depth.ToString(ci),
                Esc(t.name),
                Esc(parentName),
                lp.x.ToString("F5", ci), lp.y.ToString("F5", ci), lp.z.ToString("F5", ci),
                wp.x.ToString("F5", ci), wp.y.ToString("F5", ci), wp.z.ToString("F5", ci),
                wr.w.ToString("F5", ci), wr.x.ToString("F5", ci), wr.y.ToString("F5", ci), wr.z.ToString("F5", ci),
                ls.x.ToString("F5", ci),
                hr ? "1" : "0", hs ? "1" : "0",
            }));
        }

        // отдельно: расстояние от каждой кости до её родителя (длина сегмента)
        sb.AppendLine();
        sb.AppendLine("# SEGMENT LENGTHS (world distance bone -> parent)");
        sb.AppendLine("name,parent,dist");
        foreach (var t in all)
        {
            if (t.parent == null || t == root.transform) continue;
            sb.AppendLine($"{Esc(t.name)},{Esc(t.parent.name)},{(t.position - t.parent.position).magnitude.ToString("F5", ci)}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutCsv));
        File.WriteAllText(OutCsv, sb.ToString());

        // краткая сводка в лог
        var lines = new List<string>();
        lines.Add($"[RD] сцена={ScenePath}");
        lines.Add($"[RD] трансформов={all.Length}");
        lines.Add($"[RD] рендереров={renderers.Length}");
        lines.Add($"[RD] Animator={root.GetComponentInChildren<Animator>() != null}");

        // ключевые кости
        string[] key = {
            "Hips","Spine","Chest","Neck","Head","Jaw",
            "Left Shoulder","Left Arm","Left Elbow","Left Hand",
            "Right Shoulder","Right Arm","Right Elbow","Right Hand",
            "Left leg","Left Knee","Left Foot","Left Toe",
            "Right leg","Right Knee","Right Foot","Right Toe",
            "Tail 1","Tail 2","Tail 3","Tail 4","Tail 5",
            "TipA","TipB","TailEND_jnt_085_128","TailF_jnt_084_127",
            "Left Ear","Right Ear",
        };
        var map = new Dictionary<string, Transform>();
        foreach (var t in all) if (!map.ContainsKey(t.name)) map[t.name] = t;

        lines.Add("");
        lines.Add("[RD] === КЛЮЧЕВЫЕ КОСТИ ===");
        foreach (var k in key)
        {
            if (!map.TryGetValue(k, out var t)) { lines.Add($"  {k,-28} НЕТ"); continue; }
            float d = t.parent != null ? (t.position - t.parent.position).magnitude : 0f;
            lines.Add($"  {k,-28} pos=({t.position.x:F3},{t.position.y:F3},{t.position.z:F3}) " +
                      $"parent={t.parent?.name ?? "-"} len={d:F4}");
        }

        File.WriteAllText(OutLog, string.Join("\n", lines));
        Debug.Log(string.Join("\n", lines));
        Debug.Log($"[RD] записано: {OutCsv}");
    }

    static string Esc(string s) => s.Contains(',') ? "\"" + s + "\"" : s;
}
