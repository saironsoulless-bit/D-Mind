using UnityEditor;
using UnityEngine;
public static class LoopCheck {
    public static void Run() {
        foreach (var n in new[]{"R_Walking","R_Fast_Run","R_Dwarf_Idle"}) {
            var c = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Roxy/Animations/RuntimeBaked/" + n + ".anim");
            if (c == null) { Debug.Log("[LC] нет " + n); continue; }
            var s = AnimationUtility.GetAnimationClipSettings(c);
            Debug.Log($"[LC] {n}: loopTime={s.loopTime} len={c.length:F2}");
        }
    }
}
