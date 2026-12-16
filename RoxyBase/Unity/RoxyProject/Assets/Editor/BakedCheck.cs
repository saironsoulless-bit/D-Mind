using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
public static class BakedCheck {
    const string Fbx = "Assets/Roxy/Model/T-Pose_Baked.fbx";
    public static void Run() {
        AssetDatabase.ImportAsset(Fbx, ImportAssetOptions.ForceUpdate);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
        if (go == null) { Debug.LogError("[BC] не импортирован"); return; }
        foreach (var a in go.GetComponentsInChildren<Animator>(true)) { a.runtimeAnimatorController=null; a.Rebind(); a.enabled=false; }
        Physics.SyncTransforms();
        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            for (int i=0;i<smr.sharedMaterials.Length;i++) {
                var m = smr.sharedMaterials[i];
                Debug.Log($"[BC] {smr.name}[{i}] mat={(m!=null?m.name:"NULL")} tex={(m!=null&&m.mainTexture!=null?m.mainTexture.name:"НЕТ")}");
            }
        var rs = go.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds; for(int i=1;i<rs.Length;i++) b.Encapsulate(rs[i].bounds);
        go.transform.localScale *= 1.75f/b.size.y; Physics.SyncTransforms();
        rs = go.GetComponentsInChildren<Renderer>(); b = rs[0].bounds;
        for(int i=1;i<rs.Length;i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0,-b.min.y,0); Physics.SyncTransforms();
        Shot("C:/SAIRON/Roxy/Docs/screens/BAKED_front.png", new Vector3(0,1.0f,3.6f), new Vector3(0,0.95f,0));
        Shot("C:/SAIRON/Roxy/Docs/screens/BAKED_head.png", new Vector3(0.4f,1.62f,1.1f), new Vector3(0,1.5f,0));
    }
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
        File.WriteAllBytes(path,t.EncodeToPNG()); Debug.Log($"[BC] {path}");
        cam.targetTexture=null; Object.DestroyImmediate(rt); Object.DestroyImmediate(t);
        Object.DestroyImmediate(camGo); Object.DestroyImmediate(sunGo);
    }
}
