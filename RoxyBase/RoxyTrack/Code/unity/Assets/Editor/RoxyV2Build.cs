using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// RoxyTrack v2: собирает standalone-плеер на сцене StageStance_Measure (только ROXY_MASTER + RoxyV2Viewer).
public static class RoxyV2Build
{
    const string OUT = "D:/Mind/SAIRON/RoxyBase/RoxyTrack/Player/RoxyTrackV2.exe";
    const string LOG = "D:/Mind/SAIRON/RoxyBase/RoxyTrack/Viewer/build_v2.log";
    const string SCENE = "Assets/Scenes/RoxyTrackV2.unity";

    public static void Build()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/StageStance_Measure.unity", OpenSceneMode.Single);
            var master = GameObject.Find("ROXY_MASTER");
            if (master == null) { File.WriteAllText(LOG, "ROXY_MASTER not found"); return; }
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (go != master) Object.DestroyImmediate(go);
            foreach (var mb in master.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            foreach (var an in master.GetComponentsInChildren<Animator>(true)) an.enabled = false;
            var pgo = new GameObject("RoxyV2Viewer");
            pgo.AddComponent<RoxyV2Viewer>();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), SCENE);

            Directory.CreateDirectory(Path.GetDirectoryName(OUT));
            var rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { SCENE },
                locationPathName = OUT,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            var s = rep.summary;
            File.WriteAllText(LOG, "result=" + s.result + " errors=" + s.totalErrors + " warnings=" + s.totalWarnings + " size=" + s.totalSize + " time=" + s.totalTime + "\n");
        }
        catch (System.Exception e) { File.WriteAllText(LOG, "EXCEPTION " + e); }
    }
}
