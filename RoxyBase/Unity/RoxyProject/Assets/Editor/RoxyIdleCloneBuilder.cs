using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyIdleCloneBuilder
{
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\idle_clone_build.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[ICB] " + s); }

    [MenuItem("Roxy/Собрать клон: только IDLE")]
    public static void Run()
    {
        R.Clear();
        try
        {
            Directory.CreateDirectory("Assets/Roxy/Animations/FBX");
            string fbx = "Assets/Roxy/Animations/FBX/H_Dwarf_Idle.fbx";
            if (!File.Exists(fbx)) File.Copy(@"C:\SAIRON\Roxy\Animations\T-Pose@Dwarf Idle.fbx", fbx, true);
            AssetDatabase.Refresh();

            // ВАЖНО: включить импорт анимации у FBX (иначе нет Animator и нет клипов)
            var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (imp != null)
            {
                imp.importAnimation = true;
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.SaveAndReimport();
                L("импортёр: importAnimation=on, type=Generic");
            }

            // 1) сцена-донор мастера
            EditorSceneManager.OpenScene("Assets/Scenes/Stage12_Master.unity", OpenSceneMode.Single);
            foreach (var pc in UnityEngine.Object.FindObjectsByType<RoxyPlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(pc);
            foreach (var pc in UnityEngine.Object.FindObjectsByType<RoxyAnimPlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(pc);
            var master = GameObject.Find("ROXY_MASTER");
            if (master == null) { L("нет ROXY_MASTER"); Finish(); return; }
            foreach (var an in master.GetComponentsInChildren<Animator>(true)) an.enabled = false;
            L($"мастер: костей {master.GetComponentsInChildren<Transform>(true).Length}");

            // 2) источник FBX (клон-источник человеческого IDLE)
            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (fbxAsset == null) { L("FBX не загрузился"); Finish(); return; }
            var src = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            src.name = "HUMAN_IDLE_SRC";
            src.transform.position = new Vector3(100f, 0f, 0f);
            var srcAnim = src.GetComponentInChildren<Animator>();
            if (srcAnim == null) srcAnim = src.AddComponent<Animator>();
            AnimationClip clip = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx))
            {
                var c = o as AnimationClip;
                if (c != null && !c.name.StartsWith("__preview")) { clip = c; break; }
            }
            if (clip == null) { L("нет клипа в FBX (проверь importAnimation)"); Finish(); return; }
            L($"клип: {clip.name} {clip.length:F2} с");
            var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPathWithClip(
                "Assets/Roxy/HUMAN_IDLE_ONLY.controller", clip);
            srcAnim.runtimeAnimatorController = ctrl;
            srcAnim.applyRootMotion = false;
            srcAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            srcAnim.enabled = true;

            // 3) ретаргет источник -> мастер
            var go = new GameObject("IdleRetarget");
            var rt = go.AddComponent<RetargetAnimator>();
            rt.sourceRig = src;
            rt.targetRig = master;
            rt.transferRoot = false;
            rt.enabledRetarget = true;
            rt.Build();
            L($"ретаргет: пар {rt.PairCount}; источник костей {src.GetComponentsInChildren<Transform>(true).Length}");

            // 4) сборка
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), "Assets/Scenes/CloneIdleOnly.unity");
            Directory.CreateDirectory(@"C:\SAIRON\RoxyBase\Players\ROXY_CLONE_IDLE");
            var opt = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/CloneIdleOnly.unity" },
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
    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
