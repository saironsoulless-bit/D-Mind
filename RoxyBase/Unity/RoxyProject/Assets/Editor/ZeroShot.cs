using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
public static class ZeroShot {
    public static void Run() {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Model/Roxy_Game_Textured.fbx");
        var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Roxy/Model/Roxy_Game_Textured.fbx")
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview") && c.name.ToLowerInvariant().Contains("zeropos"));
        if (clip == null) { Debug.LogError("[ZeroShot] клипа нет"); return; }
        Debug.Log($"[ZeroShot] клип: {clip.name} len={clip.length:F3} curves={AnimationUtility.GetCurveBindings(clip).Length}");

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var a in go.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController=null; a.enabled=false; }
        clip.SampleAnimation(go, 0f);
        Physics.SyncTransforms();

        var all = go.GetComponentsInChildren<Transform>();
        Transform F(string n) => all.FirstOrDefault(t => t.name == n);
        void Ang(string label, string a, string b, bool horiz) {
            var ta = F(a); var tb = F(b);
            if (ta==null||tb==null) { Debug.Log($"  {label}: нет костей"); return; }
            Vector3 d = tb.position - ta.position;
            float deg = horiz ? Mathf.Atan2(d.y, new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg
                              : Mathf.Atan2(new Vector2(d.x,d.z).magnitude, -d.y)*Mathf.Rad2Deg;
            Debug.Log($"  {label,-26} {deg,7:F1}°  {(deg<15f?"OK — это T":"*** НЕ T ***")}");
        }
        Debug.Log("=== ZeroPos: замер ===");
        Ang("плечо L -> кисть L", "L_Shoulder_jnt_035_54", "L_Wrist_jnt_037_56", true);
        Ang("плечо R -> кисть R", "R_Shoulder_jnt_051_79", "R_Wrist_jnt_037_56", true);
        Ang("бедро L -> ступня L", "L_UpperLeg_jnt_066_102", "L_Ankle_jnt_068_104", false);
        Ang("бедро R -> ступня R", "R_UpperLeg_jnt_072_111", "R_Ankle_jnt_074_113", false);

        var rs = go.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds; for(int i=1;i<rs.Length;i++) b.Encapsulate(rs[i].bounds);
        go.transform.localScale *= 1.75f/b.size.y; Physics.SyncTransforms();
        rs = go.GetComponentsInChildren<Renderer>(); b = rs[0].bounds;
        for(int i=1;i<rs.Length;i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0,-b.min.y,0); Physics.SyncTransforms();

        var sunGo = new GameObject("Sun"); var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.3f;
        sunGo.transform.rotation = Quaternion.Euler(45f,-30f,0f);
        var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView=40; cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(0.12f,0.13f,0.16f);
        camGo.transform.position=new Vector3(0,1.0f,3.9f);
        camGo.transform.LookAt(new Vector3(0,0.95f,0));
        const int W=1000,H=1100;
        var rt=new RenderTexture(W,H,24); cam.targetTexture=rt; cam.Render();
        RenderTexture.active=rt; var tex=new Texture2D(W,H,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,W,H),0,0); tex.Apply(); RenderTexture.active=null;
        File.WriteAllBytes("C:/SAIRON/Roxy/Docs/screens/ZEROPOS.png", tex.EncodeToPNG());
        Debug.Log("[ZeroShot] готово");
    }
}
