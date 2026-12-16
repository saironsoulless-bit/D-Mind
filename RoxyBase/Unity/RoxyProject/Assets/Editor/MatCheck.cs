using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class MatCheck {
    public static void Run() {
        EditorSceneManager.OpenScene("Assets/Scenes/Stage13_Rebind.unity", OpenSceneMode.Single);
        var smrs = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None);
        Debug.Log($"[MC] SMR: {smrs.Length}");
        foreach (var s in smrs) {
            Debug.Log($"[MC] {s.name}: mats={s.sharedMaterials.Length} bones={s.bones.Length}");
            foreach (var m in s.sharedMaterials)
                Debug.Log($"      mat={(m!=null?m.name:"NULL")} tex={(m!=null&&m.mainTexture!=null?m.mainTexture.name:"нет")}");
        }
    }
}
