using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАМЕР ОСАНКИ ПО ОРИЕНТАЦИИ КОСТЕЙ, А НЕ ПО ПОЗИЦИЯМ.
///
/// ПРОБЛЕМА: замер по вектору «позиция A → позиция B» даёт артефакт,
/// когда кость короткая. У модели Neck→Head всего ~2 см, и сдвиг 1 см
/// даёт 27° «наклона» при реальной оси головы 1°.
///
/// ПРАВИЛЬНО: Orientation.up каждой кости — это её собственный наклон
/// от вертикали, не зависящий от длины.
/// </summary>
public static class RoxyPoseOrientation
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/pose_orient.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    static RagdollRig rig;

    [MenuItem("Roxy/Осанка по ориентации")]
    public static void Run()
    {
        R.Clear();
        Line($"# ОСАНКА ПО ОРИЕНТАЦИИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        // длины костей — чтобы понять, где замер позицией врёт
        Line("=== ДЛИНЫ КОСТЕЙ (где замер позицией врёт) ===");
        foreach (var pair in new[] {
            ("Spine","Chest"), ("Chest","Neck"), ("Neck","Head") })
        {
            var a = F(pair.Item1); var b = F(pair.Item2);
            if (a == null || b == null) continue;
            float d = Vector3.Distance(a.position, b.position);
            Line($"  {pair.Item1}→{pair.Item2}: {d * 100:F1} см  " +
                 (d < 0.06f ? "КОРОТКАЯ — замер позицией врёт" : "норма"));
        }
        Line("");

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

        for (int i = 0; i < 600; i++) { cord.Think(1f / 60f); Physics.Simulate(1f / 60f); Physics.SyncTransforms(); body.Step(1f / 60f); }

        Line("=== ОРИЕНТАЦИЯ КОСТЕЙ (честный наклон) ===");
        Line($"{"кость",-16} | {"вбок",7} | {"вперёд",8} | {"сумма",7}");
        Line("-----------------|--------|----------|--------");

        float sumOrient = 0f;
        foreach (var n in new[] { "Spine", "Chest", "Neck", "Head" })
        {
            var t = F(n);
            if (t == null) continue;
            Vector3 u = t.up;
            float side = Mathf.Atan2(u.x, Mathf.Abs(u.y) + 1e-6f) * Mathf.Rad2Deg;
            float fwd = Mathf.Atan2(u.z, Mathf.Abs(u.y) + 1e-6f) * Mathf.Rad2Deg;
            float m = Mathf.Abs(side) + Mathf.Abs(fwd);
            sumOrient += m;
            Line($"  {n,-15} | {side,6:F1}° | {fwd,7:F1}° | {m,6:F1}°");
        }
        Line("");
        Line($"  СУММА ПО ОРИЕНТАЦИИ: {sumOrient:F1}°   (порог <15)");
        Line("");

        // ЗИГЗАГ: чередуются ли знаки наклона по звеньям.
        // Мерим ОРИЕНТАЦИЕЙ, а не позициями (позиции врут на коротких костях).
        int zs = 0, zf = 0, prev = 0;
        foreach (var n in new[] { "Spine", "Chest", "Neck", "Head" })
        {
            var t2 = F(n);
            if (t2 == null) continue;
            float sd = Mathf.Atan2(t2.up.x, Mathf.Abs(t2.up.y) + 1e-6f) * Mathf.Rad2Deg;
            int sg = Mathf.Abs(sd) < 2f ? 0 : System.Math.Sign(sd);
            if (prev != 0 && sg != 0 && sg != prev) zs++;
            if (sg != 0) prev = sg;
        }
        Line($"  ЗИГЗАГ (по ориентации): {zs}   (порог 0)");
        Line("");

        var pel = rig.pelvis;
        var hd = F("Head");
        var lsh = F("Left Shoulder"); var rsh = F("Right Shoulder");
        Line("=== СИММЕТРИЯ ===");
        if (lsh != null && rsh != null)
            Line($"  перекос плеч: {((lsh.position.y - rsh.position.y) * 100):+0.00;-0.00} см  (порог <1.5)");
        if (hd != null)
            Line($"  сдвиг головы от таза: {((hd.position.x - pel.position.x) * 100):+0.00;-0.00} см  (порог <1.5)");
        Line($"  высота таза: {(pel.position.y / 0.862f * 100):F0}%  (порог >95)");
        Line($"  ЦМ: {body.comError * 100:F1} см  (порог <4)");

        Finish();
    }

    static Transform F(string name)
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