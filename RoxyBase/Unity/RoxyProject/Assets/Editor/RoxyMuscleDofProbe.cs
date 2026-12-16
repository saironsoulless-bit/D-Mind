using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// МОГУТ ЛИ МЫШЦЫ ДВИГАТЬ СУСТАВЫ — опыт «повесить и двигать мышцами».
///
/// ЗАКАЗЧИК: «подвесить рокси полностью расслабленной и двигать именно
/// напряжением мышц, тогда мы смотрели суставы, теперь мышцы. И пересмотреть
/// силы мышц — не может лодыжка вибрируя двигать всё тело».
///
/// КАК УСТРОЕНО. Суставы НЕ телепортируются. Кукла висит: таз держится
/// кинематическим, гравитация выключена наполовину (тело висит на тазу, не
/// упираясь в пол). Дальше каждому суставу через RoxyMuscles задаётся
/// ЦЕЛЕВОЙ УГОЛ и максимальная активация (сила = ForceFor), и мы смотрим,
/// какой угол РЕАЛЬНО получился и насколько привод был насыщен.
///
/// Так видно: хватает ли силы мышцы на её анатомический предел и сколько
/// силы уходит впустую.
/// </summary>
public static class RoxyMuscleDofProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\muscle_dof.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[MDOF] " + s); }

    // сустав, ось, пределы из лимитов шарнира (для справки)
    static readonly string[] Joints =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Мышцы: степени свободы под нагрузкой")]
    public static void Run()
    {
        R.Clear();
        L($"# МЫШЦЫ И СТЕПЕНИ СВОБОДЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        L($"мышц в модели: {mus.Count}, групп: " +
          $"hip={RoxyMuscles.ForceFor("hip"):F0} knee={RoxyMuscles.ForceFor("knee"):F0} " +
          $"ankle={RoxyMuscles.ForceFor("ankle"):F0} torso={RoxyMuscles.ForceFor("torso"):F0} Н·м");
        L("");

        // подвешиваем: таз кинематический, тело висит
        var pelvisRb = rig.pelvis != null ? rig.pelvis.GetComponent<Rigidbody>() : null;
        if (pelvisRb != null) pelvisRb.isKinematic = true;

        L($"{"сустав",-12} | {"цель +",7} | {"факт +",7} | {"цель −",7} | {"факт −",7} | " +
          $"{"насыщение",10} | вердикт");
        L(new string('-', 92));

        foreach (var jn in Joints)
        {
            float plus, minus, satPlus, satMinus;

            Measure(root, rig, mus, jn, +35f, out plus, out satPlus);
            Measure(root, rig, mus, jn, -35f, out minus, out satMinus);

            float achieved = Mathf.Max(plus, minus);
            float sat = Mathf.Max(satPlus, satMinus);
            string verdict =
                achieved >= 30f ? "ДВИГАЕТ (полный диапазон)" :
                achieved >= 15f ? "двигает, но не весь диапазон" :
                achieved >= 5f ? "еле двигает — СИЛЫ МАЛО" :
                "НЕ ДВИГАЕТ — проверять привод";

            L($"{jn,-12} | {35f,7:F0} | {plus,7:F1} | {-35f,7:F0} | {minus,7:F1} | " +
              $"{sat,10:F2} | {verdict}");
        }

        L("");
        L("КАК ЧИТАТЬ:");
        L("  «факт» — угол, который мышца реально выставила при максимальной силе.");
        L("  «насыщение» — 1.0 значит привод на пределе силы (дальше не может).");
        L("  Если насыщение 1.0, а угол мал — мышце не хватает силы (ForceFor).");
        L("  Если насыщение мало, а угол мал — цель просто не доходит (лимиты/оси).");

        Finish();
    }

    static void Measure(GameObject root, RagdollRig rig, RoxyMuscles mus,
                        string joint, float target, out float achieved, out float saturation)
    {
        // сброс в стойку
        if (rig.frozen) rig.SetFrozen(false);
        rig.ResetPose();
        mus.PrepareForStance();
        Physics.SyncTransforms();

        var rb = FindBody(root, joint);
        Quaternion rest = rb != null ? rb.transform.localRotation : Quaternion.identity;

        // максимальная сила мышцы
        mus.SetActivation(joint, 1f);
        mus.SetTarget2D(joint, target, 0f);
        Physics.SyncTransforms();

        float satSum = 0f;
        int n = 0;
        for (int i = 0; i < 90; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            if (i > 45)
            {
                satSum += Mathf.Clamp01(mus.TorqueOf(joint) /
                    Mathf.Max(1f, RoxyMuscles.ForceFor(RoxyMuscles.GroupOf(joint))));
                n++;
            }
        }

        // фактический угол ОТ ПОЗЫ ПОКОЯ по оси привода
        achieved = 0f;
        var jt = rb != null ? rb.GetComponent<ConfigurableJoint>() : null;
        if (rb != null && jt != null)
        {
            Vector3 axis = jt.axis.normalized;
            Quaternion d = rb.transform.localRotation * Quaternion.Inverse(rest);
            float a = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(d.x, d.y, d.z), axis), d.w) * Mathf.Rad2Deg;
            if (a > 180f) a -= 360f;
            if (a < -180f) a += 360f;
            achieved = Mathf.Abs(a);
        }
        saturation = n > 0 ? satSum / n : 0f;
    }

    static Rigidbody FindBody(GameObject root, string name)
    {
        foreach (var rb in root.GetComponentsInChildren<Rigidbody>(true))
            if (rb.name == name) return rb;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
