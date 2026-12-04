using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
public static class TPostShot {
    public static void Run() {
        string p = "Assets/Roxy/Model/talking_roxy.glb";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var a in go.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController=null; a.enabled=false; }

        var clip = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>()
            .FirstOrDefault(c => c.name.ToLowerInvariant().Contains("tpost"));
        if (clip == null) { Debug.LogError("[TPost] нет клипа"); return; }
        Debug.Log($"[TPost] клип={clip.name} len={clip.length:F3} curves={AnimationUtility.GetCurveBindings(clip).Length}");

        clip.SampleAnimation(go, 0f);
        Physics.SyncTransforms();

        var all = go.GetComponentsInChildren<Transform>();
        Transform F(params string[] n) { foreach(var x in n){var t=all.FirstOrDefault(c=>c.name.Equals(x,System.StringComparison.OrdinalIgnoreCase)); if(t!=null)return t;} return null; }

        void Ang(string label, Transform a, Transform b, bool horiz) {
            if (a==null||b==null){ Debug.Log($"  {label}: нет костей"); return; }
            Vector3 d = b.position - a.position;
            float deg = horiz ? Mathf.Atan2(d.y, new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg
                              : Mathf.Atan2(new Vector2(d.x,d.z).magnitude, -d.y)*Mathf.Rad2Deg;
            Debug.Log($"  {label,-24} {deg,7:F1}°  {(Mathf.Abs(deg)<15f?"OK":"*** НЕ T ***")}");
        }
        Debug.Log("=== TPost: замер ===");
        Ang("плечо L -> кисть L", F("L_Shoulder_jnt_035_59"), F("L_Wrist_jnt_037_61"), true);
        Ang("плечо R -> кисть R", F("R_Shoulder_jnt_051_84"), F("R_Wrist_jnt_053_86"), true);
        Ang("бедро L -> ступня L", F("L_UpperLeg_jnt_066_107"), F("L_Ankle_jnt_068_109"), false);
        Ang("бедро R -> ступня R", F("R_UpperLeg_jnt_072_116"), F("R_Ankle_jnt_074_118"), false);

        var rs = go.GetComponentsInChildren<Renderer>();
        Bounds b2 = rs[0].bounds; for(int i=1;i<rs.Length;i++) b2.Encapsulate(rs[i].bounds);
        go.transform.localScale *= 1.75f/b2.size.y; Physics.SyncTransforms();
        rs = go.GetComponentsInChildren<Renderer>(); b2 = rs[0].bounds;
        for(int i=1;i<rs.Length;i++) b2.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0,-b2.min.y,0); Physics.SyncTransforms();

        var sunGo = new GameObject("Sun"); var sun = sunGo.AddComponent<Light>();
        sun.type=LightType.Directional; sun.intensity=1.3f;
        sunGo.transform.rotation=Quaternion.Euler(45f,-30f,0f);
        var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView=40; cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(0.12f,0.13f,0.16f);
        camGo.transform.position=new Vector3(0,1.0f,3.9f);
        camGo.transform.LookAt(new Vector3(0,0.95f,0));
        const int W=1000,H=1100;
        var rt=new RenderTexture(W,H,24); cam.targetTexture=rt; cam.Render();
        RenderTexture.active=rt; var tex=new Texture2D(W,H,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,W,H),0,0); tex.Apply(); RenderTexture.active=null;
        File.WriteAllBytes("C:/SAIRON/Roxy/Docs/screens/TPOST.png", tex.EncodeToPNG());
        Debug.Log("[TPost] рендер готов");
    }
}
