using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОДБОР РЕФЕРЕНСНОЙ ПОЗЫ СТОЙКИ: ЦМ должен быть на ~5 см ВПЕРЕДИ стоп.
///
/// ЗАМЕР (fall_cause): исходная поза даёт ЦМ на +0.6 см впереди стоп, поэтому
/// тело опрокидывается назад (vZ -0.88 м/с, корпус 60°). У человека спокойная
/// стойка — это ЦМ на ~5 см впереди оси голеностопа.
///
/// Здесь перебираем наклон бёдер вперёд (с компенсирующим дорсифлексом стопы)
/// и для каждого варианта:
///   1) считаем смещение ЦМ относительно центра стоп;
///   2) симулируем 5 секунд с тонусом и смотрим, сколько продержалась.
/// Выбираем вариант, где ЦМ ~+4..5 см и выживаемость максимальна.
/// </summary>
public static class RoxyPostureSweep
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\posture_sweep.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[POSTURE] " + s); }

    [MenuItem("Roxy/Подбор референсной позы стойки")]
    public static void Run()
    {
        R.Clear();
        L($"# ПОДБОР РЕФЕРЕНСНОЙ ПОЗЫ СТОЙКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        var hips = Find(root, "Hips");
        var chest = Find(root, "Chest");

        L($"{"бедро вперёд",12} | {"стопа, °",8} | {"ЦМ от стоп",11} | {"таз Y",7} | " +
          $"{"выжила, с",10} | {"наклон макс",11}");
        L(new string('-', 80));

        // Перебираем наклон ВПЕРЁД через голеностоп (дорсифлекс = ЦМ вперёд),
        // а не через бедро: наклон бедром вперёд садит таз (0.606 м) и
        // уводит ЦМ НАЗАД.
        foreach (float ankleDeg in new[] { 0f, -2f, -4f, -6f, -8f, -10f, -12f })
        {
            float hipFwd = 0f;
            float ankleFwd = ankleDeg;

            rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
            Physics.SyncTransforms();
            bal.SetStanceWidth(0.25f);
            foreach (var rb in rig.bodies)
                if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            Physics.SyncTransforms();

            // тонус + референсная поза
            foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
            for (int k = 0; k < 6; k++)
            {
                float side = k == 0 ? mus.StanceAbduction : (k == 1 ? -mus.StanceAbduction : 0f);
                float fwd = (k == 0 || k == 1) ? hipFwd : ((k == 4 || k == 5) ? ankleFwd : 0f);
                mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], fwd, side);
            }
            Physics.SyncTransforms();

            // даём позе устояться 0.3 с, затем мерим ЦМ
            for (int w = 0; w < 18; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
            bal.Step(0.0167f);
            Vector3 com = bal.com;
            Vector3 footC = ((lf != null ? lf.position : Vector3.zero) + (rf != null ? rf.position : Vector3.zero)) * 0.5f;
            float comOff = (com.z - footC.z) * 100f;

            float t = 0f, dt = 1f / 60f, maxTilt = 0f, y0 = hips != null ? hips.position.y : 0f;
            bool fell = false;
            for (int i = 0; i < 300; i++)   // 5 секунд
            {
                Physics.Simulate(dt);
                Physics.SyncTransforms();
                t += dt;
                float hy = hips != null ? hips.position.y : 0f;
                // НАКЛОН по вектору «таз→грудь»: pelvis.up у этого скелета
                // перевёрнут (даёт 180° в стойке), поэтому только геометрия.
                float tilt = 0f;
                if (hips != null && chest != null)
                {
                    Vector3 up = (chest.position - hips.position).normalized;
                    tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
                }
                if (tilt > maxTilt) maxTilt = tilt;
                if (hy < y0 - 0.25f || tilt > 40f) { fell = true; break; }
            }

            L($"{hipFwd,12:F0} | {ankleFwd,8:F1} | {comOff,11:F1} | " +
              $"{(hips != null ? hips.position.y : 0f),7:F3} | {t,10:F2} | {maxTilt,11:F1}" +
              (fell ? "  ПАДЕНИЕ" : "  ЖИВА"));
        }

        L("");
        L("ЦЕЛЬ: ЦМ от стоп +4..+5 см, выживаемость максимальна.");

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
