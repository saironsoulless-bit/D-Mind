using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Пробует перевести наши модели в Humanoid и проверить валидность аватара.
/// Если Unity сама сопоставит кости — ручной ретаргет больше не нужен.
/// </summary>
public static class HumanoidTry
{
    const string GLB = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string FBX = "Assets/Roxy/Model/T-Pose.fbx";

    [MenuItem("Roxy/Попробовать Humanoid")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ПОПЫТКА HUMANOID ===");

        Check(GLB, sb);
        Check(FBX, sb);

        Debug.Log(sb.ToString());
    }

    static void Check(string path, StringBuilder sb)
    {
        sb.AppendLine();
        sb.AppendLine($"--- {Path.GetFileName(path)} ---");

        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp == null) { sb.AppendLine("  импортер не ModelImporter"); return; }

        sb.AppendLine($"  было animationType={imp.animationType}");

        imp.animationType = ModelImporterAnimationType.Human;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        EditorUtility.SetDirty(imp);
        imp.SaveAndReimport();

        var rep = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<Avatar>()
            .FirstOrDefault();

        if (rep == null)
        {
            sb.AppendLine("  АВАТАР НЕ СОЗДАН");
            return;
        }

        sb.AppendLine($"  аватар: {rep.name}");
        sb.AppendLine($"  isValid={rep.isValid}");
        sb.AppendLine($"  isHuman={rep.isHuman}");
        sb.AppendLine($"  humanDescription.skeleton={rep.humanDescription.skeleton.Length}");

        if (rep.isHuman)
        {
            int mapped = rep.humanDescription.human.Count(h => h.boneName.Length > 0);
            sb.AppendLine($"  замаплено human-костей: {mapped}");
            foreach (var h in rep.humanDescription.human.Take(15))
                sb.AppendLine($"      {h.humanName,-24} → {h.boneName}");
        }

        // проверяем, что клипы стали Humanoid
        var clips = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview"))
            .ToList();
        sb.AppendLine($"  клипов: {clips.Count}");
    }
}
