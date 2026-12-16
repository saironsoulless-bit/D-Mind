using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ЕСЛИ ЗАДАТЬ ЧЕЛОВЕЧЕСКУЮ ПОЗУ СТОЙКИ: ЦМ на 5 см к НОСКУ.
///
/// ЗАМЕРЫ:
///   • ЦМ относительно центра опоры — 0.8 см к носку; у человека +5 см.
///     Значит тело балансирует «на пятке», и любое отклонение назад нечем ловить.
///   • Простой перебор наклона бёдра/стопы ЦМ почти не выносил (0.4-2.8 см),
///     потому что смещает лишь часть массы.
///
/// Здесь задаём позу АКТИВНО: голеностоп дорсифлексия (голень вперёд, ЦМ вперёд)
/// + необязательный наклон корпуса, и смотрим:
///   1) куда уходит ЦМ (см к носку);
///   2) сколько секунд держится стойка.
/// Это не изменение физики — только референсные углы суставов.
/// </summary>
public static class RoxyLeanProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\lean_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[LEAN] " + s); }

    [MenuItem("Roxy/Наклон вперёд: ЦМ к носку и выживаемость")]
    public static void Run()
    {
        R.Clear();
        L($"# НАКЛОН ВПЕРЁД: ЦМ К НОСКУ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        mus.StanceAbduction = 20f;

        var hips = Find(root, "Hips");
        var chest = Find(root, "Chest");

        L($"{"стопа",6} | {"бедро",6} | {"корпус",6} | {"ЦМ к носку",11} | {"таз min",8} | {"наклон",7} | {"выжила, с",10}");
        L(new string('-', 78));

        foreach (float ankle in new[] { 0f, 6f, 12f })
            foreach (float hip in new[] { 6f, 12f, 18f })
                foreach (float spine in new[] { 0f, 8f })
                {
                    rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
                    Physics.SyncTransforms();
                    bal.SetStanceWidth(0.25f);
                    foreach (var rb in rig.bodies)
                        if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                    Physics.SyncTransforms();

                    // тонус
                    foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);

                    // поза
                    for (int k = 0; k < 6; k++)
                    {
                        float side = k == 0 ? mus.StanceAbduction : (k == 1 ? -mus.StanceAbduction : 0f);
                        float fwd = 0f;
                        if (k == 4 || k == 5) fwd = ankle;      // стопа: дорсифлекс при минусе
                        if (k == 0 || k == 1) fwd = hip;
                        mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], fwd, side);
                    }
                    mus.SetTarget2D("Spine", spine, 0f);
                    Physics.SyncTransforms();

                    // ЦЕЛИ ПРИМЕНЯЮТСЯ НЕ МГНОВЕННО: даём позе устояться 0.33 с,
                    // и только потом меряем ЦМ (иначе он всегда 0.6 см).
                    for (int w = 0; w < 20; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
                    bal.Step(0.0167f);
                    Vector3 com = bal.com, sup = bal.supportCenter;
                    float comFwd = (com.z - sup.z) * 100f;   // носок в +Z

                    float hmin = 9f, maxTilt = 0f, t = 0f, dt = 1f / 60f;
                    for (int i = 0; i < 300; i++)
                    {
                        Physics.Simulate(dt);
                        Physics.SyncTransforms();
                        t += dt;
                        float hy = hips != null ? hips.position.y : 0f;
                        hmin = Mathf.Min(hmin, hy);
                        if (hips != null && chest != null)
                        {
                            Vector3 up = (chest.position - hips.position).normalized;
                            float tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
                            if (tilt > maxTilt) maxTilt = tilt;
                        }
                        if (hy < 0.65f || maxTilt > 40f) break;
                    }

                    L($"{ankle,6:F0} | {hip,6:F0} | {spine,6:F0} | {comFwd,11:F1} | {hmin,8:F3} | " +
                      $"{maxTilt,7:F1} | {t,10:F2}");
                }

        L("");
        L("ЦЕЛЬ: ЦМ +4..+5 см к носку. Смотрим, удаётся ли это позой.");

        Finish();
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}