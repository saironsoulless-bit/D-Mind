using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// ПРОВЕРКА: двигаются ли кости под Humanoid-клипом.
///
/// Берём модель с Humanoid-аватаром, играем волчий клип и снимаем позиции
/// костей в двух моментах времени. Если позиции совпадают — клип не работает
/// (статичная поза), и причина в аватаре.
/// </summary>
public static class HumanoidMotionTest
{
    const string ModelFbx = "Assets/Roxy/Model/Roxy_Game_Textured.fbx";
    const string CtrlPath = "Assets/Roxy/_MotionTest.controller";

    [MenuItem("Roxy/Проверить движение под Humanoid")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ДВИЖЕНИЕ ПОД HUMANOID ===");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFbx);
        var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelFbx).OfType<Avatar>().FirstOrDefault();
        if (avatar == null) { Debug.LogError("нет аватара"); return; }

        sb.AppendLine($"аватар: {avatar.name} valid={avatar.isValid} human={avatar.isHuman}");

        // T-поза аватара: смотрим скелет
        var hd = avatar.humanDescription;
        sb.AppendLine($"скелет в аватаре: {hd.skeleton.Length}");
        foreach (var sk in hd.skeleton.Take(5))
            sb.AppendLine($"  {sk.name,-30} pos=({sk.position.x:F3},{sk.position.y:F3},{sk.position.z:F3})");

        // клипы
        var clips = AssetDatabase.LoadAllAssetsAtPath(ModelFbx)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview"))
            .ToList();

        var idle = clips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("roxy_idle_loop"));
        sb.AppendLine($"клип для теста: {(idle != null ? idle.name : "НЕТ")}");
        if (idle == null) return;

        // контроллер
        AssetDatabase.DeleteAsset(CtrlPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);
        var sm = ctrl.layers[0].stateMachine;
        foreach (var st in sm.states) Object.DestroyImmediate(st.state, true);
        var state = sm.AddState("test");
        state.motion = idle;
        sm.defaultState = state;

        // модель
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        var anim = go.GetComponentInChildren<Animator>();
        if (anim == null) anim = go.AddComponent<Animator>();
        anim.avatar = avatar;
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        anim.enabled = true;

        Physics.SyncTransforms();
        anim.Play(state.name, 0, 0f);
        anim.Update(0.001f);

        string[] bones = { "Root_jnt_03_8", "Head_jnt_07_12", "L_Ankle_jnt_068_104",
                           "R_Ankle_jnt_068_104", "L_Wrist_jnt_037_56", "TailBase_jnt_079_122",
                           "HairB_jnt_028_45", "Jaw_jnt_08_13", "L_IndexA_jnt_043_65" };

        var a = Snapshot(go, bones);
        anim.Update(0.5f);
        var b = Snapshot(go, bones);
        anim.Update(0.5f);
        var c = Snapshot(go, bones);

        sb.AppendLine();
        sb.AppendLine("--- ПОЗИЦИИ t=0 / t=0.5 / t=1.0 ---");
        float moved = 0f;
        foreach (var name in bones)
        {
            if (!a.ContainsKey(name) || a[name] == Vector3.zero && !b.ContainsKey(name)) continue;
            Vector3 p0 = a[name], p1 = b[name], p2 = c[name];
            float d01 = Vector3.Distance(p0, p1);
            float d12 = Vector3.Distance(p1, p2);
            moved = Mathf.Max(moved, Mathf.Max(d01, d12));
            sb.AppendLine($"  {name,-26} d(0-0.5)={d01:F4} d(0.5-1.0)={d12:F4}  " +
                          $"{(Mathf.Max(d01, d12) > 0.005f ? "ДВИЖЕТСЯ" : "СТОИТ")}");
        }

        sb.AppendLine();
        sb.AppendLine($"макс. смещение: {moved:F4} м → " +
                      $"{(moved > 0.005f ? "АНИМАЦИЯ РАБОТАЕТ" : "*** СТАТИКА ***")}");

        Object.DestroyImmediate(go);
        AssetDatabase.DeleteAsset(CtrlPath);

        Debug.Log(sb.ToString());
    }

    static System.Collections.Generic.Dictionary<string, Vector3> Snapshot(
        GameObject go, string[] names)
    {
        var d = new System.Collections.Generic.Dictionary<string, Vector3>();
        var all = go.GetComponentsInChildren<Transform>();
        foreach (var n in names)
        {
            var t = all.FirstOrDefault(x => x.name == n);
            if (t != null) d[n] = t.position;
        }
        return d;
    }
}
