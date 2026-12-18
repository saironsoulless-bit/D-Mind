using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СТАДИЯ 12 — ПЛЕЕР НА МАСТЕР-СКЕЛЕТЕ (160 костей).
/// Модель: T-Pose.fbx + 59 доп. костей из GLB.
/// Анимации: 7 Mixamo (Humanoid, нативно).
/// </summary>
public static class RoxyStage12
{
    const string Fbx = "Assets/Roxy/Model/T-Pose_Tail.fbx";
    const string Glb = "Assets/Roxy/Animations/roxanne_wolf_with_all_of_her_animations.glb";
    const string MixamoDir = "Assets/Roxy/Animations/FBX";
    const string ScenePath = "Assets/Scenes/Stage12_Master.unity";
    const string CtrlPath = "Assets/Roxy/MASTER12.controller";
    const string OutputDir = @"C:\SAIRON\Roxy\Stage12_Master";
    const string ExeName = "RoxyMaster12.exe";

    static readonly string[] MixamoFiles =
    {
        "T-Pose@Dwarf Idle.fbx", "T-Pose@Walking.fbx", "T-Pose@Fast Run.fbx",
        "T-Pose@Jumping.fbx", "T-Pose@runJump.fbx",
        "T-Pose@Left Turn.fbx", "T-Pose@Right Turn.fbx",
    };

    [MenuItem("Roxy/Собрать стадию 12")]
    public static void Build()
    {
        int c = BuildInternal();
        if (Application.isBatchMode) EditorApplication.Exit(c);
    }

    public static int BuildInternal()
    {
        AssetDatabase.Refresh();

        var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Glb);
        if (fbxPrefab == null || glbPrefab == null) { Debug.LogError("[S12] нет префабов"); return 1; }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sunGo = new GameObject("Sun");
        var s = sunGo.AddComponent<Light>();
        s.type = LightType.Directional; s.intensity = 1.2f;
        sunGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Floor";
        floor.transform.localScale = Vector3.one * 8f;
        var fm = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        fm.color = new Color(0.2f, 0.22f, 0.25f);
        floor.GetComponent<Renderer>().sharedMaterial = fm;

        // ---- модель ----
        var model = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
        model.name = "ROXY_MASTER";
        model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var a in model.GetComponentsInChildren<Animator>(true))
        { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }

        // ---- порт доп. костей ----
        var glb = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
        glb.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var a in glb.GetComponentsInChildren<Animator>(true))
        { a.runtimeAnimatorController = null; a.Rebind(); a.enabled = false; }
        Physics.SyncTransforms();

        PortExtras(model, glb);
        // Префаб-инстанс нельзя перевешивать — распаковываем
        if (PrefabUtility.IsPartOfPrefabInstance(model))
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely,
                                               InteractionMode.AutomatedAction);

        // КОНЧИК: Tail 5_end — маркер конца из FBX, на нём сидит геометрия
        // кончика. Перевешиваем его на настоящий конец цепочки TailEND,
        // иначе он торчит вперёд.
        {
            var all = model.GetComponentsInChildren<Transform>();
            var tailEnd = all.FirstOrDefault(x => x.name.StartsWith("TailEND_jnt_085_128"));
            var tail5End = all.FirstOrDefault(x => x.name == "Tail 5_end");
            if (tailEnd != null && tail5End != null)
            {
                Vector3 wp = tail5End.position;
                tail5End.SetParent(tailEnd, true);
                tail5End.position = wp;
                tail5End.localRotation = Quaternion.identity;
                Physics.SyncTransforms();
                Debug.Log($"[S12] Tail 5_end перевешен под {tailEnd.name}, " +
                          $"позиция ({tail5End.position.x:F2},{tail5End.position.y:F2},{tail5End.position.z:F2})");
            }
            else Debug.Log($"[S12] кончик: tailEnd={(tailEnd != null)} tail5End={(tail5End != null)}");
        }
        Object.DestroyImmediate(glb);

        // ---- рост ----
        FitHeight(model, 1.75f);

        // ---- ПАЛИТРА (как в 4-й стадии): UV меша FBX не совпадают с атласом
        // GLB, поэтому красим слоты сплошными цветами Roxy ----
        ApplyTextures(model);
        // ---- аниматор ----
        var avatar = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Avatar>().FirstOrDefault();
        var animator = model.GetComponentInChildren<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();
        animator.avatar = null;   // клипы Generic
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var clips = LoadMixamo();
        ApplyLoops(clips);
        var ctrl = BuildController(clips);
        animator.runtimeAnimatorController = ctrl;
        animator.enabled = true;

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 45f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.11f, 0.12f, 0.15f);
        camGo.AddComponent<AudioListener>();

        var follow = camGo.AddComponent<FollowCamera>();
        follow.target = model.transform;
        follow.distance = 3.0f;
        follow.height = 0.2f;
        follow.lookHeight = 0.95f;

        var pg = new GameObject("RoxyController");
        var p = pg.AddComponent<RoxyPlayerController>();
        p.model = model;
        p.animator = animator;
        p.mode = RoxyPlayerController.Mode.Wolf;
        p.allowHumanForm = true;

        p.humanIdle = "R_Dwarf_Idle";
        p.humanWalk = "R_Walking";
        p.humanRun = "R_Fast_Run";
        p.humanJump = "R_Jumping";
        p.humanJumpRun = "R_runJump";
        p.humanTurnL = "R_Left_Turn";
        p.humanTurnR = "R_Right_Turn";
        p.jumpIdleClip = "R_Jumping";
        p.faceLayerName = "";
        p.faceClipName = "";

        // волчьих пока нет — ставим людские, чтобы не падало
        p.wolfIdle = "W_Roxy_Idle_LOOP";
        p.wolfWalk = "W_Roxy_Walk_LOOP";
        p.wolfRun = "W_Roxy_Run_LOOP";
        p.wolfDashClip = "W_Roxy_Run_LOOP";
        p.wolfVentJump = "W_Roxy_Vent_Jump";
        p.wolfVentLand = "W_Roxy_Vent_Land";
        p.wolfPounceAntic = "PounceAntic";
        p.wolfPounceIn = "PounceJump_In";
        p.wolfPounceLoop = "PounceJump_Loop";
        p.wolfPounceLand = "PounceLand";
        p.wolfTurnL = "W_Roxy_Walk_Look_L";
        p.wolfTurnR = "W_Roxy_Walk_Look_R";
        p.wolfStrafeWalkL = "R_Walking";
        p.wolfStrafeWalkR = "R_Walking";
        p.wolfStrafeL = "R_Walking";
        p.wolfStrafeR = "R_Walking";

        // рантайм-пекарь: снимает Mixamo по кадрам в билде
        var baker = pg.AddComponent<RuntimeBaker>();
        baker.animator = animator;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();

        Directory.CreateDirectory(OutputDir);
        var opt = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.Combine(OutputDir, ExeName),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };
        var rep = BuildPipeline.BuildPlayer(opt);
        Debug.Log($"[S12] result={rep.summary.result} size={rep.summary.totalSize / (1024 * 1024)}MB");
        return rep.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1;
    }

    /// <summary>Текстуры GLB на меш FBX. Открыт для Stage15.</summary>
    public static void ApplyTextures(GameObject go)
    {
        // текстуры из GLB
        var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Glb);
        var tex = new Dictionary<string, Texture>();
        if (glbPrefab != null)
        {
            var glbGo = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
            foreach (var s in glbGo.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (var m in s.sharedMaterials)
                    if (m != null && m.mainTexture != null) tex[Norm(m.name)] = m.mainTexture;
            Object.DestroyImmediate(glbGo);
        }

        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        int applied = 0;

        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            var outMats = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                string k = mats[i] != null ? Norm(mats[i].name) : "";
                if (!tex.TryGetValue(k, out var t)) { outMats[i] = mats[i]; continue; }

                var nm = new Material(shader);
                nm.name = (mats[i] != null ? mats[i].name : "mat" + i) + "_Tex";
                nm.color = Color.white;
                nm.mainTexture = t;

                // ключ: у меша FBX UV совпадают с атласом GLB,
                // но V отражён (расхождение конвенций glTF и FBX)
                if (true)   // отражение V нужно всем слотам, не только телу
                {
                    var sc = new Vector2(1f, -1f);
                    var of = new Vector2(0f, 1f);
                    nm.mainTextureScale = sc;
                    nm.mainTextureOffset = of;
                    if (nm.HasProperty("_BaseMap")) { nm.SetTextureScale("_BaseMap", sc); nm.SetTextureOffset("_BaseMap", of); }
                }
                outMats[i] = nm;
                applied++;
            }
            r.sharedMaterials = outMats;
        }
        Debug.Log($"[S12] текстур назначено: {applied}");
    }

    static string Norm(string n)
    {
        string s = n; int d = s.IndexOf('.');
        if (d > 0) s = s.Substring(0, d);
        return s.Replace(" ", "").Replace("_", "").ToLowerInvariant();
    }
    static void ApplyPalette(GameObject go)
    {
        var body = new Color(0.52f, 0.56f, 0.66f);
        var hair = new Color(0.72f, 0.68f, 0.86f);
        var eye = new Color(0.78f, 0.95f, 0.30f);

        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        int applied = 0;

        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            var outMats = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                string name = mats[i] != null ? mats[i].name.ToLowerInvariant() : "";
                string kind = name.Contains("hair") ? "hair"
                            : (name.Contains("eye") || name.Contains("emissive")) ? "eye"
                            : "body";
                var col = kind == "hair" ? hair : kind == "eye" ? eye : body;

                var nm = new Material(shader);
                nm.name = (mats[i] != null ? mats[i].name : "mat" + i) + "_Solid";
                nm.color = col;
                if (nm.HasProperty("_BaseColor")) nm.SetColor("_BaseColor", col);
                if (nm.HasProperty("_Smoothness")) nm.SetFloat("_Smoothness", kind == "eye" ? 0.8f : 0.25f);
                if (nm.HasProperty("_Glossiness")) nm.SetFloat("_Glossiness", kind == "eye" ? 0.8f : 0.25f);

                if (kind == "eye")
                {
                    nm.EnableKeyword("_EMISSION");
                    if (nm.HasProperty("_EmissionColor")) nm.SetColor("_EmissionColor", col * 0.6f);
                }
                outMats[i] = nm;
                applied++;
            }
            r.sharedMaterials = outMats;
        }
        Debug.Log($"[S12] палитра применена к слотам: {applied}");
    }
    /// <summary>Портирование доп. костей GLB на мастер. Открыт для Stage15.</summary>
    public static void PortExtras(GameObject fbx, GameObject glb)
    {
        var fbxMap = Index(fbx);
        var glbMap = Index(glb);

        float hF = H(fbx), hG = H(glb);
        float scale = (hF > 0.01f && hG > 0.01f) ? hF / hG : 1f;

        var fbxToGlb = new Dictionary<Transform, Transform>();
        foreach (var kv in RoxyBoneMap.FbxToGlb)
        {
            if (!fbxMap.TryGetValue(kv.Key, out var f)) continue;
            if (!glbMap.TryGetValue(kv.Value, out var g)) continue;
            fbxToGlb[f] = g;
        }
        var glbToFbx = new Dictionary<Transform, Transform>();
        foreach (var kv in fbxToGlb)
            if (!glbToFbx.ContainsKey(kv.Value)) glbToFbx[kv.Value] = kv.Key;

        int ported = 0;
        var created = new Dictionary<string, Transform>();

        foreach (var kv in RoxyBoneMap.GlbExtraBones)
        {
            if (!glbMap.TryGetValue(kv.Key, out var g)) continue;
            if (fbxMap.ContainsKey(kv.Key)) continue;

            Transform aG = g.parent, aF = null;
            while (aG != null)
            {
                if (created.TryGetValue(aG.name, out var cr)) { aF = cr; break; }
                if (glbToFbx.TryGetValue(aG, out var found)) { aF = found; break; }
                aG = aG.parent;
            }
            if (aF == null) continue;

            Vector3 off = (g.position - aG.position) * scale;
            var bone = new GameObject(kv.Key);
            bone.transform.SetParent(aF, false);
            bone.transform.position = aF.position + off;
            bone.transform.rotation = aF.rotation;
            created[kv.Key] = bone.transform;
            ported++;
        }
        Physics.SyncTransforms();
        Debug.Log($"[S12] порт: {ported} доп. костей, всего " +
                  $"{fbx.GetComponentsInChildren<Transform>().Length}");
    }

    static List<AnimationClip> LoadMixamo()
    {
        // клипы, запечённые В БИЛДЕ (там игровой цикл продвигает время)
        var list = new List<AnimationClip>();
        foreach (var g in AssetDatabase.FindAssets("t:AnimationClip",
                     new[] { "Assets/Roxy/Animations/RuntimeBaked", "Assets/Roxy/Animations/WolfMaster" }))
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(g));
            if (c != null) list.Add(c);
        }
        return list.OrderBy(c => c.name).ToList();
    }
    static void ApplyLoops(List<AnimationClip> clips)
    {
        foreach (var f in MixamoFiles)
        {
            string p = Path.Combine(MixamoDir, f).Replace('\\', '/');
            var mi = AssetImporter.GetAtPath(p) as ModelImporter;
            if (mi == null) continue;

            string n = f.ToLowerInvariant();
            bool loop = n.Contains("idle") || n.Contains("walk") || n.Contains("run") || n.Contains("turn");
            if (n.Contains("jump")) loop = false;

            var arr = mi.clipAnimations;
            if (arr == null || arr.Length == 0) arr = mi.defaultClipAnimations;
            if (arr == null) continue;

            bool changed = false;
            foreach (var ca in arr)
            {
                if (ca.loopTime != loop) { ca.loopTime = loop; changed = true; }

                // root motion ДОЛЖЕН создаваться — снимаем все фиксации
                if (ca.lockRootPositionXZ) { ca.lockRootPositionXZ = false; changed = true; }
                if (ca.keepOriginalPositionXZ) { ca.keepOriginalPositionXZ = false; changed = true; }
                if (ca.lockRootHeightY) { ca.lockRootHeightY = false; changed = true; }
                if (ca.keepOriginalPositionY) { ca.keepOriginalPositionY = false; changed = true; }
                if (ca.lockRootRotation) { ca.lockRootRotation = false; changed = true; }
                if (ca.keepOriginalOrientation) { ca.keepOriginalOrientation = false; changed = true; }
            }

            if (!changed) continue;
            mi.clipAnimations = arr;
            mi.SaveAndReimport();
            Debug.Log($"[S12] {f}: loop={loop}, root motion свободен");
        }

        foreach (var c in clips)
        {
            string n = c.name.ToLowerInvariant();
            bool loop = n.Contains("idle") || n.Contains("walk") || n.Contains("run") || n.Contains("turn");
            if (n.Contains("jump")) loop = false;
            c.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
        }
        AssetDatabase.SaveAssets();
    }
    static AnimatorController BuildController(List<AnimationClip> clips)
    {
        AssetDatabase.DeleteAsset(CtrlPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);
        var sm = ctrl.layers[0].stateMachine;
        foreach (var st in sm.states) Object.DestroyImmediate(st.state, true);
        AnimatorState first = null;
        foreach (var c in clips)
        {
            var st = sm.AddState(c.name);
            st.motion = c;
            if (first == null) first = st;

            string nn = c.name.ToLowerInvariant();
            bool lp = nn.Contains("idle") || nn.Contains("walk") || nn.Contains("run") || nn.Contains("turn");
            if (nn.Contains("jump")) lp = false;
            if (lp) { var tr = st.AddTransition(st); tr.hasExitTime = true; tr.exitTime = 1f; tr.duration = 0f; tr.hasFixedDuration = true; }
        }
        if (first != null) sm.defaultState = first;
        AssetDatabase.SaveAssets();
        return ctrl;
    }

    /// <summary>Нормировка роста. Открыта для Stage15.</summary>
    public static void FitHeight(GameObject go, float h)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        if (b.size.y < 1e-4f) return;
        go.transform.localScale *= h / b.size.y;
        Physics.SyncTransforms();
        rs = go.GetComponentsInChildren<Renderer>();
        b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        go.transform.position += new Vector3(0f, -b.min.y, 0f);
        Physics.SyncTransforms();
    }

    static float H(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 0f;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b.size.y;
    }

    static Dictionary<string, Transform> Index(GameObject g)
    {
        var d = new Dictionary<string, Transform>();
        foreach (var t in g.GetComponentsInChildren<Transform>())
            if (!d.ContainsKey(t.name)) d[t.name] = t;
        return d;
    }
}
