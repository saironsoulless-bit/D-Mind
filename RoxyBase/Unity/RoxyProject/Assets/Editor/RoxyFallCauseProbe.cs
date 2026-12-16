using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ИМЕННО ВАЛИТ СТОЙКУ ЗА 1.5 СЕКУНДЫ.
///
/// ПОЧЕМУ ЭТО НУЖНО. На честной физике (полная коллизия, человеческие мышцы,
/// ширина стойки 0.25 м) ЛЮБАЯ политика падает за ~1.5 с, наклон 40°, таз
/// 0.77 м. Kill-критерий требует разобраться в среде, а не крутить ручки.
/// Здесь: при нулевых действиях (тонус мышц) через каждые 0.2 с печатаем
/// наклон по частям — таз, грудь, голова, колени, стопы — и скорости таза.
/// Видно, какой сегмент уходит первым и куда.
/// </summary>
public static class RoxyFallCauseProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\fall_cause.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[FALL] " + s); }

    [MenuItem("Roxy/Почему падает стойка")]
    public static void Run()
    {
        R.Clear();
        L($"# ПОЧЕМУ ПАДАЕТ СТОЙКА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.25f);
        Physics.SyncTransforms();
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        var hips = Find(root, "Hips");
        var chest = Find(root, "Chest");
        var head = Find(root, "Head");
        var lk = Find(root, "Left Knee");
        var rk = Find(root, "Right Knee");
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        var hipsRb = hips != null ? hips.GetComponent<Rigidbody>() : null;

        // ЦМ и опора: у человека ЦМ на 5 см ВПЕРЕДИ голеностопа.
        // ЗАМЕР: если у нас ЦМ позади стоп — она будет падать НАЗАД, как мы и видим.
        if (bal != null)
        {
            bal.Step(0.0167f);
            Vector3 com0 = bal.com;
            Vector3 footC = ((lf != null ? lf.position : Vector3.zero) + (rf != null ? rf.position : Vector3.zero)) * 0.5f;
            L($"ЦМ = ({com0.x:F3}, {com0.y:F3}, {com0.z:F3}); центр стоп = ({footC.x:F3}, {footC.y:F3}, {footC.z:F3}); " +
              $"смещение ЦМ от стоп по Z = {(com0.z - footC.z) * 100f:F1} см (у человека +5 см ВПЕРЕДИ)");
        }
        L($"{"t,с",5} | {"таз Y",6} | {"наклон таз",10} | {"наклон корп",11} | {"накл. головы",12} | " +
          $"{$"L/R колено",11} | {"L/R стопа",11} | {"vX/vZ",11} | {"ω",7}");
        L(new string('-', 110));

        float t = 0f, dt = 1f / 60f;
        float y0 = hips != null ? hips.position.y : 0f;

        for (int i = 0; i <= 180; i++)
        {
            if (i % 12 == 0)
            {
                float ty = hips != null ? hips.position.y - y0 : 0f;
                float hipsTilt = Tilt(hips);
                float chestTilt = hips != null && chest != null
                    ? Vector3.Angle(chest.position - hips.position, Vector3.up) : 0f;
                float headTilt = hips != null && head != null
                    ? Vector3.Angle(head.position - hips.position, Vector3.up) : 0f;
                float kL = KneeAngle(hips, lk, lf), kR = KneeAngle(hips, rk, rf);
                float fL = lf != null ? lf.position.y : 0f, fR = rf != null ? rf.position.y : 0f;
                Vector3 v = hipsRb != null ? hipsRb.linearVelocity : Vector3.zero;
                float w = hipsRb != null ? hipsRb.angularVelocity.magnitude : 0f;
                L($"{t,5:F1} | {ty,6:F3} | {hipsTilt,10:F1} | {chestTilt,11:F1} | {headTilt,12:F1} | " +
                  $"{kL,5:F0}/{kR,4:F0} | {fL,5:F2}/{fR,5:F2} | {v.x,5:F2}/{v.z,5:F2} | {w,7:F2}");
            }

            // ТОНУС КАЖДЫЙ КАДР, как в реальном агенте (SetActivation 0)
            if (i == 0)
                foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
            // те же целевые углы, что ставит агент в стойке (с отведением бёдер)
            for (int k = 0; k < 6; k++)
            {
                float side = 0f;
                if (k == 0) side = mus.StanceAbduction;
                else if (k == 1) side = -mus.StanceAbduction;
                // НАКЛОН ТЕЛА ВПЕРЁД, как у человека (ЦМ на 5 см впереди стоп):
                // бедро чуть согнуто вперёд, стопа чуть дорсифлектирована.
                float fwdPosture = 0f;
                if (k == 0 || k == 1) fwdPosture = 5f;       // бёдра вперёд
                else if (k == 4 || k == 5) fwdPosture = -4f; // стопа компенсирует
                mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], fwdPosture, side);
            }
            Physics.Simulate(dt);
            Physics.SyncTransforms();
            t += dt;
        }

        L("");
        L("ЧТО ИСКАТЬ: если быстрее всего растёт наклон таза/корпуса при почти");
        L("нулевой скорости ног — дело в мышцах корпуса или в ширине опоры;");
        L("если колени разъезжаются или стопы уезжают — дело в ногах/коллизии.");

        Finish();

        void SetTarget2D_Dummy() { }
    }

    static float Tilt(Transform t)
    {
        if (t == null) return 0f;
        Vector3 up = t.forward; up.y = 0f;
        return Mathf.Acos(Mathf.Clamp(Vector3.Dot(t.up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
    }

    static float KneeAngle(Transform hips, Transform knee, Transform foot)
    {
        if (knee == null || foot == null) return 0f;
        Vector3 a = knee.position - (hips != null ? hips.position : knee.position);
        Vector3 b = foot.position - knee.position;
        if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) return 0f;
        return Vector3.Angle(a, b);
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
