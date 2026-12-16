using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class TexCheck {
    [MenuItem("Roxy/Текстуры статично")]
    public static void Run() {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.3f;
        sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

        var master = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Model/T-Pose.fbx"));
        master.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var a in master.GetComponentsInChildren<Animator>(true)) { a.enabled = false; a.runtimeAnimatorController = null; }

        var mats = AssetDatabase.LoadAllAssetsAtPath("Assets/Roxy/Model/Roxy_Game_Textured.fbx")
            .OfType<Material>().ToList();
        var byBase = new System.Collections.Generic.Dictionary<string,Material>();
        foreach (var m in mats) { string b=m.name; int d=b.IndexOf('.'); if(d>0)b=b.Substring(0,d); if(!byBase.ContainsKey(b)) byBase[b]=m; }

        foreach (var smr in master.GetComponentsInChildren<SkinnedMeshRenderer>()) {
            var arr = smr.sharedMaterials;
            for (int i=0;i<arr.Length;i++) {
                string b = arr[i]!=null?arr[i].name:""; int d=b.IndexOf('.'); if(d>0)b=b.Substring(0,d);
                if (byBase.ContainsKey(b)) { arr[i]=byBase[b]; Debug.Log($"  [{i}] {b} -> {byBase[b].name} tex={(byBase[b].mainTexture!=null?byBase[b].mainTexture.name:"НЕТ")}"); }
                else Debug.Log($"  [{i}] нет пары для {b}");
            }
            smr.sharedMaterials = arr;
        }

        var rs = master.GetComponentsInChildren<Renderer>();
        Bounds bb = rs[0].bounds; for (int i=1;i<rs.Length;i++) bb.Encapsulate(rs[i].bounds);
        master.transform.localScale *= 1.75f/bb.size.y; Physics.SyncTransforms();
        rs = master.GetComponentsInChildren<Renderer>(); bb = rs[0].bounds;
        for (int i=1;i<rs.Length;i++) bb.Encapsulate(rs[i].bounds);
        master.transform.position += new Vector3(0,-bb.min.y,0); Physics.SyncTransforms();

        var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView=40; cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=new Color(0.12f,0.13f,0.16f);
        camGo.transform.position=new Vector3(0,1.0f,3.9f); camGo.transform.LookAt(new Vector3(0,0.95f,0));
        const int W=1000,H=1000; var rt=new RenderTexture(W,H,24); cam.targetTexture=rt; cam.Render();
        RenderTexture.active=rt; var tex=new Texture2D(W,H,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,W,H),0,0); tex.Apply(); RenderTexture.active=null;
        File.WriteAllBytes("C:/SAIRON/Roxy/Docs/screens/TEXCHECK.png", tex.EncodeToPNG());
        Debug.Log("[TexCheck] готово");
    }
}
