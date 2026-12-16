using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРОВЕРКА: ИЗМЕНИЛАСЬ ЛИ ПОЗА ИЛИ ТОЛЬКО МЕТРИКА?
///
/// После замены postureSide с СУММЫ на МАКСИМУМ обучение показало
/// осанкаВбок 27.9° -> 11.4°. Но замер аудита дал ТЕ ЖЕ углы звеньев
/// (9.0 / 10.4 / 18.1), что и ДО переобучения.
///
/// max(6.5, 10.4, 11.1) = 11.1 ≈ 11.4. То есть поза могла НЕ измениться,
/// а цифра упала просто потому, что мы сменили формулу с суммы на максимум.
///
/// Это была бы подмена метрики, а не исправление осанки.
///
/// Здесь меряем ОБА числа (сумму и максимум) боковых углов на текущем
/// мозге и сравниваем с позой до правки.
/// </summary>
public static class RoxyPoseCompare
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/pose_compare.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    static RagdollRig rig;

    [MenuItem("Roxy/Сравнение позы: сумма vs максимум")]
    public static void Run()
    {
        R.Clear();
        Line($"# СРАВНЕНИЕ ПОЗЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        body.externalStep = true;
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = Joints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit(); cord.LoadBrain();

        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int w = 0; w < 5; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic)
            { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();
        cord.active = true;

        var pel = rig.pelvis;
        var sp = Find("Spine"); var ch = Find("Chest");
        var nk = Find("Neck"); var hd = Find("Head");

        Line($"{"t,с",4} | {"спина",7} | {"грудь",7} | {"шея",7} | {"СУММА",7} | {"ОТКЛ,см",8} | сдвиг головы");
        Line("-----|---------|---------|---------|---------|---------|-------------");

        for (int i = 0; i < 600; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            if (i % 60 == 0 || i == 599)
            {
                float s1 = SideAngle(sp, ch);
                float s2 = SideAngle(ch, nk);
                float s3 = SideAngle(nk, hd);
                float sum = s1 + s2 + s3;
                // ОТКЛОНЕНИЕ ГРУДИ ОТ ЛИНИИ ТАЗ->ГОЛОВА (та же формула, что в тренере)
                Vector3 lineV = hd.position - pel.position;
                Vector3 toCh = ch.position - pel.position;
                Vector3 lineF = new Vector3(lineV.x, 0f, lineV.z);
                Vector3 chF = new Vector3(toCh.x, 0f, toCh.z);
                float dev;
                if (lineF.sqrMagnitude > 1e-6f)
                {
                    Vector3 dir = lineF.normalized;
                    dev = (chF - dir * Vector3.Dot(chF, dir)).magnitude;
                }
                else dev = chF.magnitude;
                float off = Mathf.Abs(hd.position.x - pel.position.x) * 100f;
                Line($"{i / 60f,4:F0} | {s1,6:F1}° | {s2,6:F1}° | {s3,6:F1}° | {sum,6:F1}° | {dev * 100,7:F2} | {off,6:F1} см");
            }
        }

        Line("");
        Line("=== ЭТАЛОН (до замены суммы на максимум) ===");
        Line("  спина→грудь 6.5°  грудь→шея 10.4°  шея→голова 11.1°");
        Line("  СУММА 27.9°   МАКС 11.1°   сдвиг головы 0.2 см");
        Line("");
        Line("=== ЧТО ЧИТАТЬ ===");
        Line("  Если СУММА сейчас ~27° — поза НЕ изменилась, упала только цифра");
        Line("  (метрика стала максимумом). Это подмена метрики, не исправление.");
        Line("  Если СУММА упала до ~11° — поза реально выпрямилась.");

        Finish();
    }

    static float SideAngle(Transform a, Transform b)
    {
        if (a == null || b == null) return 0f;
        Vector3 v = b.position - a.position;
        return Mathf.Abs(Mathf.Atan2(v.x, Mathf.Abs(v.y) + 1e-6f) * Mathf.Rad2Deg);
    }

    static Transform Find(string name)
    {
        foreach (var b in rig.bones) if (b != null && b.name == name) return b;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}