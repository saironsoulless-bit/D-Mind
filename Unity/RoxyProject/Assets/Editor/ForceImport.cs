using UnityEditor;
public static class ForceImport {
    public static void Run() {
        AssetDatabase.ImportAsset("Assets/Roxy/Model/Roxy_Master2.fbx", ImportAssetOptions.ForceUpdate);
        AssetDatabase.Refresh();
        var p = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/Roxy/Model/Roxy_Master2.fbx");
        UnityEngine.Debug.Log("[ForceImport] " + (p != null ? "OK " + p.name : "ВСЁ ЕЩЁ NULL"));
    }
}
