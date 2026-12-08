using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ОСИ БЁДЕР: ЗАМЕР И ВЫРАВНИВАНИЕ.
///
/// ЗАМЕР (mobility): Left leg primary в мире = (-0.02, -1.00, -0.02) —
/// ВЕРТИКАЛЬНАЯ. Right leg = (-0.03, -0.54, -0.84) — наклонена на ~54°.
///
/// Это блокер обучения: один и тот же сигнал сети даёт РАЗНОЕ движение
/// для левой и правой ноги. Симметричный шаг невыучим, пока тело
/// асимметрично.
///
/// ЧТО ДЕЛАЕМ: ставим primary ОБЕИХ бёдер так, чтобы в МИРЕ она смотрела
/// по X (вбок). Тогда вращение вокруг неё сгибает ногу ВПЕРЁД.
///
/// Ось задаётся в ЛОКАЛЬНОЙ системе кости, поэтому переводим желаемое
/// мировое направление через rotation кости:
///     axisLocal = bone.rotation⁻¹ * желаемое мировое
///
/// Режимы:
///   -roxyHipFix 0 — только замер, ничего не менять
///   -roxyHipFix 1 — выровнять и сохранить сцену
/// </summary>
public static class RoxyHipAlign
{
    // ВАЖНО: правим ИСТОЧНИК, а не Stage15.
    //
    // ЗАМЕР: RoxyStage15.BuildSceneOnly открывает Stage12_Master и
    // ПЕРЕЗАПИСЫВАЕТ Stage15_Ragdoll. Поэтому правка осей в Stage15
    // стиралась при каждой пересборке сцены.
    // Оси надо менять в Stage12_Master — из него всё собирается.
    const string ScenePath = "Assets/Scenes/Stage12_Master.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/hip_align.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Оси бёдер: замер и выравнивание")]
    public static void Run()
    {
        bool fix = false;
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-roxyHipFix")
                fix = args[i + 1].Trim() == "1";

        R.Clear();
        Line($"# ОСИ БЁДЕР  {DateTime.Now:yyyy-MM-dd HH:mm:ss}  режим={(fix ? "ВЫРАВНИВАНИЕ" : "только замер")}");
        Line("");

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        rig.EnsureInit();

        Transform lh = null, rh = null;
        foreach (var b in rig.bones)
        {
            if (b == null) continue;
            if (b.name == "Left leg") lh = b;
            if (b.name == "Right leg") rh = b;
        }
        if (lh == null || rh == null) { Line("НЕ НАЙДЕНЫ бёдра"); Finish(); return; }

        var jl = lh.GetComponent<ConfigurableJoint>();
        var jr = rh.GetComponent<ConfigurableJoint>();

        Dump("ДО", lh, jl, "Left leg");
        Dump("ДО", rh, jr, "Right leg");

        if (fix)
        {
            // ЖЕЛАЕМАЯ ОСЬ В МИРЕ: по X (вбок, положительная).
            // Вращение вокруг неё (правило правой руки) наклоняет ногу
            // вперёд-назад в сагиттальной плоскости.
            Vector3 wantWorld = Vector3.right;

            ApplyAxis(lh, jl, wantWorld, "Left leg");
            ApplyAxis(rh, jr, wantWorld, "Right leg");

            Physics.SyncTransforms();

            Line("");
            Dump("ПОСЛЕ", lh, jl, "Left leg");
            Dump("ПОСЛЕ", rh, jr, "Right leg");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Line("");
            Line("СЦЕНА СОХРАНЕНА");
        }

        Line("");
        Line("=== КАК ЧИТАТЬ ===");
        Line("  'primary мир' — куда смотрит ось вращения в мировых координатах.");
        Line("  Для симметричного шага у ОБЕИХ ног она должна смотреть по X (вбок),");
        Line("  то есть (≈1, ≈0, ≈0). Тогда поворот вокруг неё гнёт ногу вперёд.");

        Finish();
    }

    static void Dump(string tag, Transform bone, ConfigurableJoint j, string name)
    {
        if (j == null) { Line($"  {tag} {name}: НЕТ ШАРНИРА"); return; }
        Vector3 wP = bone.TransformDirection(j.axis.normalized);
        Vector3 wS = bone.TransformDirection(j.secondaryAxis.normalized);
        Line($"  {tag} {name}:");
        Line($"    axis local      = ({j.axis.x,7:F3},{j.axis.y,7:F3},{j.axis.z,7:F3})");
        Line($"    axis в МИРЕ     = ({wP.x,7:F3},{wP.y,7:F3},{wP.z,7:F3})   |X|={Mathf.Abs(wP.x):F2}");
        Line($"    secondary МИРЕ  = ({wS.x,7:F3},{wS.y,7:F3},{wS.z,7:F3})");
        Line($"    предел X        = {j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}");
        Line($"    spring={j.slerpDrive.positionSpring:F0} force={j.slerpDrive.maximumForce:F0}");
    }

    static void ApplyAxis(Transform bone, ConfigurableJoint j, Vector3 wantWorld, string name)
    {
        if (j == null) return;

        // переводим желаемое МИРОВОЕ направление в ЛОКАЛЬНОЕ для кости
        Vector3 axisLocal = bone.InverseTransformDirection(wantWorld).normalized;

        // secondary — перпендикулярно axis; берём «вверх» в мире как опору,
        // чтобы получить стабильную ортогональную пару
        Vector3 upWorld = bone.InverseTransformDirection(Vector3.up).normalized;
        Vector3 secLocal = Vector3.Cross(axisLocal, upWorld).normalized;
        if (secLocal.sqrMagnitude < 0.01f)
            secLocal = Vector3.Cross(axisLocal, Vector3.forward).normalized;

        Line("");
        Line($"  ВЫРАВНИВАНИЕ {name}:");
        Line($"    новый axis local      = ({axisLocal.x:F4},{axisLocal.y:F4},{axisLocal.z:F4})");
        Line($"    новый secondary local = ({secLocal.x:F4},{secLocal.y:F4},{secLocal.z:F4})");

        j.axis = axisLocal;
        j.secondaryAxis = secLocal;

        // привод: Slerp, штатная сила бедра
        j.rotationDriveMode = RotationDriveMode.Slerp;
        var d = j.slerpDrive;
        d.positionSpring = RoxyMuscles.SpringFor("hip");
        d.positionDamper = RoxyMuscles.DamperFor("hip");
        d.maximumForce = RoxyMuscles.ForceFor("hip");
        j.slerpDrive = d;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}