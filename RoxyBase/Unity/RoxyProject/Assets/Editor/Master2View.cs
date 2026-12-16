using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class Master2View {
    [MenuItem("Roxy/Показать Master2")]
    public static void Run() {
        AssetDatabase.Refresh();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.3f;
        sun.transform.rotation = Quaternion.Euler(45f,-30f,0f);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Roxy/Model/Roxy_Master2.fbx");
        if (prefab == null) { Debug.LogError("[M2] FBX не импортирован"); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var a in go.GetComponentsInChildren<Animator>(true)) { a.enabled=false; a.runtimeAnimatorController=null; }

        var bones = go.GetComponentsInChildren<Transform>();
        Debug.Log($"[M2] костей={bones.Length}");
        foreach (var n in new[]{"Hips","Spine","Head","Left Arm","Left Hand","Left Index 1","Jaw","Tail 1","Back Hair 1","Left Foot"})
            Debug.Log($"  {n}: {(bones.Any(t=>t.name==n) ? "ЕСТЬ" : "НЕТ")}");

        var rs = go.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds; for(int i=1;i<rs.Length;i++) b.Encapsulate(rs[i].bounds);
        go.transform.localScale *= 1.75f/b.size.y; Physics.SyncTransforms();
        rs = go.GetComponentsInChildren<Renderer>(); b = rs[0].bounds;
        for(int i=1;i<rs.Length;i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0,-b.min.y,0); Physics.SyncTransforms();

        var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView=40; cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=new Color(0.12f,0.13f,0.16f);
        camGo.transform.position=new Vector3(0,1.0f,3.9f); camGo.transform.LookAt(new Vector3(0,0.95f,0));
        const int W=1000,H=1000; var rt=new RenderTexture(W,H,24); cam.targetTexture=rt; cam.Render();
        RenderTexture.active=rt; var tex=new Texture2D(W,H,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,W,H),0,0); tex.Apply(); RenderTexture.active=null;
        File.WriteAllBytes("C:/SAIRON/Roxy/Docs/screens/M2_front.png", tex.EncodeToPNG());
        Debug.Log("[M2] готово");
    }
}
