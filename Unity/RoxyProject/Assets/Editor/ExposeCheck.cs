using UnityEditor;
using UnityEngine;
public static class ExposeCheck {
    public static void Run() {
        var p = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
        var imp = AssetImporter.GetAtPath(p) as ModelImporter;
        if (imp == null) { Debug.Log("не ModelImporter"); return; }
        Debug.Log($"[EC] animationType={imp.animationType}");
        Debug.Log($"[EC] importAnimation={imp.importAnimation}");
        Debug.Log($"[EC] extraExposedTransformPaths.Length={imp.extraExposedTransformPaths.Length}");
        for (int i = 0; i < Mathf.Min(5, imp.extraExposedTransformPaths.Length); i++)
            Debug.Log($"    {imp.extraExposedTransformPaths[i]}");
        Debug.Log($"[EC] importAnimatedCustomProperties={imp.importAnimatedCustomProperties}");
    }
}
