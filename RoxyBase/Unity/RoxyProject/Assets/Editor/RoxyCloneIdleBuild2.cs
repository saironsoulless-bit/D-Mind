using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyCloneIdleBuild2
{
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\clone_idle2.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[CIB] " + s); }

    [MenuItem("Roxy/Клон IDLE v2")]
    public static void Run()
    {
        R.Clear();
        try
        {
            const string clipPath = "Assets/Roxy/Animations/RuntimeBaked/R_Dwarf_Idle.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null) { L("нет клипа " + clipPath); Finish(); return; }
            L($"клип {clip.name} {clip.length:F2} с");

            // цикл: m_LoopTime
            var so = new SerializedObject(clip);
            var st = so.FindProperty("m_AnimationClipSettings");
            if (st != null)
            {
                var lt = st.FindPropertyRelative("m_LoopTime");
                if (lt != null) { lt.boolValue = true; so.ApplyModifiedProperties(); EditorUtility.SetDirty(clip); L("loopTime=true"); }
            }

            // контроллер с одним клипом
            const string ctrlPath = "Assets/Roxy/CLONE_IDLE_V2.controller";
            AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPathWithClip(ctrlPath, clip);
            var state = ctrl.layers[0].stateMachine.states[0].state;
            state.speed = 1f;
            L("контроллер: " + ctrlPath);

            // сцена: Stage15_Ragdoll, тело не трогаем — клон дублирует ROXY_MASTER
            EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
            var root = GameObject.Find("ROXY_MASTER");
            if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

            // клон = копия визуала: дублируем объект, убираем физику/скрипты
            var clone = UnityEngine.Object.Instantiate(root);
            clone.name = "ROXY_CLONE_IDLE";
            clone.transform.position = new Vector3(2.5f, 0f, 0f);
            foreach (var c in clone.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var rb in clone.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);
            foreach (var j in clone.GetComponentsInChildren<ConfigurableJoint>(true)) UnityEngine.Object.DestroyImmediate(j);
            foreach (var sc in clone.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(sc);

            // Animator на корне клона + контроллер
            var an = clone.GetComponent<Animator>();
            if (an == null) an = clone.AddComponent<Animator>();
            an.runtimeAnimatorController = ctrl;
            an.applyRootMotion = false;
            an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            an.enabled = true;
            var pl = clone.AddComponent<RoxyIdleClonePlayer>();
            pl.rigRoot = clone.transform;
            pl.idleClip = clip;
            pl.dumpPath = @"C:\SAIRON\RoxyBase\Docs\clone_hip.txt";
            L($"клон: костей {clone.GetComponentsInChildren<Transform>(true).Length}, Animator ok");

            // проверка: путь Armature/Hips есть?
            var hips = Find(clone.transform, "Hips");
            L("Hips найден: " + (hips != null));
            string path = ""; var t = hips; while (t != null && t != clone.transform) { path = t.name + "/" + path; t = t.parent; }
            L("путь от корня клона к Hips: " + path);

            foreach (var a in UnityEngine.Object.FindObjectsByType<RoxyStanceAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(a);
            foreach (var d in UnityEngine.Object.FindObjectsByType<Unity.MLAgents.DecisionRequester>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(d);
            var anim2 = root.GetComponentInChildren<Animator>(true); if (anim2 != null) anim2.enabled = false;
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), "Assets/Scenes/CloneIdleV2.unity");
            Directory.CreateDirectory(@"C:\SAIRON\RoxyBase\Players\ROXY_CLONE_IDLE");
            var opt = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/CloneIdleV2.unity" },
                locationPathName = @"C:\SAIRON\RoxyBase\Players\ROXY_CLONE_IDLE\RoxyCloneIdleOnly.exe",
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            var rep = BuildPipeline.BuildPlayer(opt);
            L($"сборка: {rep.summary.result}, {rep.summary.totalSize / (1024 * 1024)} МБ, ошибок {rep.summary.totalErrors}");
        }
        catch (Exception e) { L("ОШИБКА: " + e.Message); }
        Finish();
    }
    static Transform Find(Transform root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
