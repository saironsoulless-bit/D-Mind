using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
public static class UvCheck {
    const string Fbx = "Assets/Roxy/Model/T-Pose_UV.fbx";
    const string Glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    public static void Run() {
        AssetDatabase.ImportAsset(Fbx, ImportAssetOptions.ForceUpdate);
        var glb = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>(Glb));
        var tex = new System.Collections.Generic.Dictionary<string,Texture>();
        foreach (var s in glb.GetComponentsInChildren<SkinnedMeshRenderer>())
            foreach (var m in s.sharedMaterials)
                if (m!=null && m.mainTexture!=null) tex[Norm(m.name)] = m.mainTexture;
        Object.DestroyImmediate(glb);
        Debug.Log("[UC] textures: " + string.Join(", ", tex.Keys));

        var go = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
        if (go == null) { Debug.LogError("[UC] FBX не импортирован"); return; }
        foreach (var a in go.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController=null; a.Rebind(); a.enabled=false; }
        Physics.SyncTransforms();

        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) {
            var mats = smr.sharedMaterials;
            for (int i=0;i<mats.Length;i++) {
                if (mats[i]==null) continue;
                string k = Norm(mats[i].name);
                if (!tex.ContainsKey(k)) { Debug.Log($"[UC] нет текстуры для {k}"); continue; }
                var nm = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                nm.mainTexture = tex[k]; nm.color = Color.white;
                mats[i] = nm;
                Debug.Log($"[UC] {smr.name}[{i}] {k}");
            }
            smr.sharedMaterials = mats;
        }

        var rs = go.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds; for(int i=1;i<rs.Length;i++) b.Encapsulate(rs[i].bounds);
        go.transform.localScale *= 1.75f/b.size.y; Physics.SyncTransforms();
        rs = go.GetComponentsInChildren<Renderer>(); b = rs[0].bounds;
        for(int i=1;i<rs.Length;i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0,-b.min.y,0); Physics.SyncTransforms();

        Shot("C:/SAIRON/Roxy/Docs/screens/UVCHK_front.png", new Vector3(0,1.0f,3.6f), new Vector3(0,0.95f,0));
        Shot("C:/SAIRON/Roxy/Docs/screens/UVCHK_head.png", new Vector3(0.4f,1.62f,1.1f), new Vector3(0,1.5f,0));
    }
    static string Norm(string n){ string s=n; int d=s.IndexOf('.'); if(d>0)s=s.Substring(0,d); return s.Replace(" ","").Replace("_","").ToLowerInvariant(); }
    static void Shot(string path, Vector3 pos, Vector3 look){
        var sunGo=new GameObject("Sun"); var sun=sunGo.AddComponent<Light>();
        sun.type=LightType.Directional; sun.intensity=1.3f;
        sunGo.transform.rotation=Quaternion.Euler(45f,-30f,0f);
        var camGo=new GameObject("Cam"); var cam=camGo.AddComponent<Camera>();
        cam.fieldOfView=38; cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(0.12f,0.13f,0.16f);
        camGo.transform.position=pos; camGo.transform.LookAt(look);
        const int W=1000,H=1100; var rt=new RenderTexture(W,H,24);
        cam.targetTexture=rt; cam.Render(); RenderTexture.active=rt;
        var t=new Texture2D(W,H,TextureFormat.RGB24,false);
        t.ReadPixels(new Rect(0,0,W,H),0,0); t.Apply(); RenderTexture.active=null;
        File.WriteAllBytes(path,t.EncodeToPNG()); Debug.Log($"[UC] {path}");
        cam.targetTexture=null; Object.DestroyImmediate(rt); Object.DestroyImmediate(t);
        Object.DestroyImmediate(camGo); Object.DestroyImmediate(sunGo);
    }
}
