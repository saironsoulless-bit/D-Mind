using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Открывает Stage 2 как есть и снимает то, что в ней реально стоит.
/// Ничего не меняем — только читаем позы и рендерим.
/// </summary>
public static class Stage02Read
{
    const string ScenePath = "Assets/Scenes/Stage02_TposeCompare.unity";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";

    [MenuItem("Roxy/Прочитать Stage 2")]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var sb = new StringBuilder();
        sb.AppendLine("=== STAGE 2: что реально в сцене ===");

        var roots = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
            .Where(t => t.parent == null).ToList();

        sb.AppendLine($"корневых объектов: {roots.Count}");

        // ищем модели
        foreach (var t in roots)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;

            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

            sb.AppendLine();
            sb.AppendLine($"--- {t.name} ---");
            sb.AppendLine($"  позиция={t.position} масштаб={t.lossyScale.x:F3}");
            sb.AppendLine($"  bounds: size=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2})");

            var anims = t.GetComponentsInChildren<Animator>();
            foreach (var a in anims)
                sb.AppendLine($"  Animator: ctrl={(a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name : "нет")} " +
                              $"avatar={(a.avatar != null ? a.avatar.name : "нет")}");

            // ключевые кости
            var all = t.GetComponentsInChildren<Transform>();
            Transform F(params string[] names)
            {
                foreach (var n in names)
                {
                    var x = all.FirstOrDefault(c => c.name.Equals(n, System.StringComparison.OrdinalIgnoreCase));
                    if (x != null) return x;
                }
                return null;
            }

            void Ang(string label, Transform a, Transform c, bool horiz)
            {
                if (a == null || c == null) { sb.AppendLine($"  {label}: нет костей"); return; }
                Vector3 d = c.position - a.position;
                float deg = horiz
                    ? Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg
                    : Mathf.Atan2(new Vector2(d.x, d.z).magnitude, -d.y) * Mathf.Rad2Deg;
                sb.AppendLine($"  {label,-22} {deg,7:F1}°");
            }

            Ang("плечо L -> кисть L", F("Left Arm", "L_Shoulder_jnt_035_54"), F("Left Hand", "L_Wrist_jnt_037_56"), true);
            Ang("плечо R -> кисть R", F("Right Arm", "R_Shoulder_jnt_051_79"), F("Right Hand", "R_Wrist_jnt_037_56"), true);
            Ang("бедро L -> ступня L", F("Left leg", "L_UpperLeg_jnt_066_102"), F("Left Foot", "L_Ankle_jnt_068_104"), false);
            Ang("бедро R -> ступня R", F("Right leg", "R_UpperLeg_jnt_072_111"), F("Right Foot", "R_Ankle_jnt_074_113"), false);
        }

        Debug.Log(sb.ToString());

        // рендер как есть
        var cams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
        Camera cam = cams.FirstOrDefault();
        bool temp = false;
        if (cam == null)
        {
            var go = new GameObject("TempCam");
            cam = go.AddComponent<Camera>();
            temp = true;
        }
        cam.fieldOfView = 45f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.11f, 0.12f, 0.15f);

        var rt = new RenderTexture(1500, 1000, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1500, 1000, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1500, 1000), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        File.WriteAllBytes(OutDir + "/STAGE2_as_is.png", tex.EncodeToPNG());
        Debug.Log("[Stage2] C:/SAIRON/Roxy/Docs/screens/STAGE2_as_is.png");

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        if (temp) Object.DestroyImmediate(cam.gameObject);
    }
}
