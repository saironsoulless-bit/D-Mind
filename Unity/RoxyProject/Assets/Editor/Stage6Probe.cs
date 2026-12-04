using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class Stage6Probe {
    public static void Run() {
        EditorSceneManager.OpenScene("Assets/Scenes/Stage06_Controller.unity", OpenSceneMode.Single);
        Debug.Log("[S6] === объекты сцены ===");
        foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None)) {
            if (go.transform.parent != null) continue;
            var comps = go.GetComponents<Component>().Select(c => c.GetType().Name).ToArray();
            Debug.Log($"[S6] {go.name}: {string.Join(", ", comps)}");
        }
        var players = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
        foreach (var m in players) {
            if (m == null) continue;
            var t = m.GetType();
            if (!t.Name.Contains("Player") && !t.Name.Contains("Controller")) continue;
            Debug.Log($"[S6] --- {t.Name} на {m.gameObject.name} ---");
            foreach (var f in t.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)) {
                object v = null;
                try { v = f.GetValue(m); } catch {}
                if (v is string s) Debug.Log($"[S6]   {f.Name} = \"{s}\"");
                else if (v is float fl) Debug.Log($"[S6]   {f.Name} = {fl}");
                else if (v is bool b) Debug.Log($"[S6]   {f.Name} = {b}");
            }
        }
    }
}
