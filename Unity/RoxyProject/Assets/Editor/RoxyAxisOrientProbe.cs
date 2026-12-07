using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ОРИЕНТАЦИЯ ТАЗА И ГОЛОВЫ: какая ось у них «вверх».
///
/// ЗАМЕР (обучение ходьбе): фитнес = 0 при эталоне 0.93, голове 0.98,
/// но ТАЗ 0.00. Формула: fWalkPelvis = 1 - avgPelvis/35, значит средний
/// наклон таза больше 35° ВСЕГДА — даже когда она стоит ровно.
///
/// Гипотеза: у кости таза локальная ось up НЕ совпадает с мировым up
/// (скелет из GLTF, там часто Z-up или иная ориентация). Тогда
/// Vector3.Angle(pv.up, Vector3.up) даёт ~90° постоянно, и метрика
/// всегда ноль, хотя тело вертикально.
///
/// Проверяем: печатаем мировые оси таза, головы и позвоночника в позе покоя.
/// </summary>
public static class RoxyAxisOrientProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/axis_orient.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Ориентация таза и головы")]
    public static void Run()
    {
        R.Clear();
        Line($"# ОРИЕНТАЦИЯ ТАЗА И ГОЛОВЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        // ПРОГРЕВ ПРОЦЕССА (иначе первый прогон врёт)
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        Line($"{"кость",-12} | {"up",-26} | {"угол up от вертикали",-20} | {"forward",-26} | угол forward от горизонт.");
        Line("-------------|----------------------------|----------------------|----------------------------|---------------------------");

        foreach (var nm in new[] { "Hips", "Spine", "Chest", "Head",
                                   "Left leg", "Left Knee", "Left Foot" })
        {
            Transform t = null;
            foreach (var x in root.GetComponentsInChildren<Transform>(true))
                if (x.name == nm) { t = x; break; }
            if (t == null) { Line($"{nm,-12} | НЕ НАЙДЕН"); continue; }

            Vector3 up = t.up;
            Vector3 fwd = t.forward;
            float upAngle = Vector3.Angle(up, Vector3.up);
            float fwdAngle = Vector3.Angle(fwd, Vector3.forward);

            Line($"{nm,-12} | ({up.x,6:F2},{up.y,6:F2},{up.z,6:F2}) | {upAngle,18:F1}° | " +
                 $"({fwd.x,6:F2},{fwd.y,6:F2},{fwd.z,6:F2}) | {fwdAngle,25:F1}°");
        }

        Line("");
        Line("=== ВЕРДИКТ ===");
        var hips = Find(root, "Hips");
        if (hips != null)
        {
            float a = Vector3.Angle(hips.up, Vector3.up);
            if (a > 20f)
            {
                Line($"у таза ось up отклонена от вертикали на {a:F0}°.");
                Line("Значит метрика fWalkPelvis через pv.up ВСЕГДА даёт ~0.");
                Line("Надо мерить вертикальность ИНАЧЕ: по мировому положению");
                Line("костей (таз->грудь->голова), а не по локальной оси up.");
            }
            else Line($"ось up таза вертикальна ({a:F0}°) — метрика корректна.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}