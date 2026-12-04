using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
public static class LooseVerify {
    public static void Run() {
        var sb = new StringBuilder();
        sb.AppendLine("=== ДЕЙСТВУЕТ ЛИ LOOSE-КЛИП ===");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Model/Roxy_Game_Textured.fbx");
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Roxy/Animations/LOOSE_Pose.anim");
        if (clip == null) { Debug.LogError("нет клипа"); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        foreach (var a in go.GetComponentsInChildren<Animator>(true)) { a.enabled=false; a.runtimeAnimatorController=null; }
        var rest = go.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name, t=>t.localRotation);
        float[] times = { 0f, clip.length * 0.5f };
        foreach (var t0 in times) {
            clip.SampleAnimation(go, t0);
            int changed = 0; float maxA = 0; string worst = "";
            foreach (var t in go.GetComponentsInChildren<Transform>()) {
                string n = t.name.ToLowerInvariant();
                if (!(n.Contains("tail")||n.Contains("hair")||n.Contains("jaw")||n.Contains("eye"))) continue;
                if (!rest.ContainsKey(t.name)) continue;
                float a = Quaternion.Angle(rest[t.name], t.localRotation);
                if (a > 1f) changed++;
                if (a > maxA) { maxA = a; worst = t.name; }
            }
            sb.AppendLine($"  t={t0:F2}s изменено={changed} макс={maxA:F1}° ({worst})");
        }
        Object.DestroyImmediate(go);
        Debug.Log(sb.ToString());
    }
}
