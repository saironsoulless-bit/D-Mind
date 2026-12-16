using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ОСАНКА: КРЕН ВЛЕВО, СПИНА И ШЕЯ.
///
/// ЗАКАЗЧИК: «её кренит влево, спина и шея не напряжены».
///
/// ЗАМЕР тренера (fUpright) считает tiltAbs = |tiltFwd| + |tiltSide|
/// СУММОЙ. Значит наклон вперёд и вбок взаимозаменяемы: сеть могла
/// выучить крен вбок и всё равно получить высокую награду.
///
/// Здесь меряем РАЗДЕЛЬНО и по костям:
///   • крен таза вбок (градусы и см)
///   • крен спины, груди, шеи, головы вбок и вперёд
///   • напряжение мышц каждой группы (активация 0..1)
///   • асимметрия веса на ногах
/// </summary>
public static class RoxyPostureAudit
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/posture_audit.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] Joints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    [MenuItem("Roxy/Аудит осанки")]
    public static void Run()
    {
        R.Clear();
        Line($"# АУДИТ ОСАНКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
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

        // подготовка стойки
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

        float h0 = rig.pelvis.position.y;
        cord.active = true;

        // 10 секунд на устоявшуюся позу
        const float DT = 1f / 60f;
        for (int i = 0; i < 600; i++)
        {
            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);
        }

        // ============ ГЕОМЕТРИЯ ВЕРТИКАЛИ ============
        Line("================ 1. КРЕН КОСТЕЙ (мир) ================");
        Line("");

        var pelvis = rig.pelvis;
        var spine = Find(rig, "Spine");
        var chest = Find(rig, "Chest");
        var neck = Find(rig, "Neck");
        var head = Find(rig, "Head");
        var lf = Find(rig, "Left Foot");
        var rf = Find(rig, "Right Foot");

        Line($"{"кость",-10} | {"от вертикали",12} | {"вбок X",8} | {"вперёд Z",9} | крен");
        Line("-----------|--------------|----------|-----------|--------");

        void Tilt(string name, Transform from, Transform to)
        {
            if (from == null || to == null) return;
            Vector3 v = to.position - from.position;
            float ang = Vector3.Angle(v, Vector3.up);
            // знак: куда отклоняется вбок
            Vector3 flat = new Vector3(v.x, 0f, v.z);
            float side = Mathf.Abs(flat.magnitude) > 1e-5f
                ? Mathf.Atan2(v.x, Mathf.Abs(v.z) + 1e-6f) * Mathf.Rad2Deg : 0f;
            string dir = Mathf.Abs(side) < 2f ? "ровно"
                       : side > 0 ? $"ВЛЕВО {Mathf.Abs(side):F1}°" : $"вправо {Mathf.Abs(side):F1}°";
            Line($"  {name,-9} | {ang,11:F1}° | {v.x * 100,7:F1} | {v.z * 100,8:F1} | {dir}");
        }

        Tilt("таз→спина", pelvis, spine);
        Tilt("спина→грудь", spine, chest);
        Tilt("грудь→шея", chest, neck);
        Tilt("шея→голова", neck, head);
        Tilt("таз→голова", pelvis, head);
        Line("");

        Line("=== ПОЛОЖЕНИЕ ВБОК (крен тела) ===");
        Line($"  таз X:    {pelvis.position.x,8:F4}");
        if (head != null) Line($"  голова X: {head.position.x,8:F4}   сдвиг от таза: {(head.position.x - pelvis.position.x) * 100:F1} см");
        if (chest != null) Line($"  грудь X:  {chest.position.x,8:F4}   сдвиг от таза: {(chest.position.x - pelvis.position.x) * 100:F1} см");
        Line($"  стопа Л X:{lf.position.x,8:F4}   стопа П X:{rf.position.x,8:F4}");
        Line($"  центр опоры X: {(lf.position.x + rf.position.x) * 0.5f:F4}");
        Line("");

        // ============ НАПРЯЖЕНИЕ МЫШЦ ============
        Line("================ 2. НАПРЯЖЕНИЕ МЫШЦ (активация 0..1) ================");
        Line("");

        var groups = new Dictionary<string, (float sum, int n)>();
        foreach (var m in mus.All)
        {
            var j = m.joint;
            if (j == null) continue;
            float act = j.slerpDrive.maximumForce > 1f
                ? Mathf.Clamp01(j.slerpDrive.maximumForce / Mathf.Max(1f, RoxyMuscles.ForceFor(m.group)))
                : 0f;
            string g = m.group ?? "?";
            if (!groups.ContainsKey(g)) groups[g] = (0f, 0);
            var cur = groups[g];
            groups[g] = (cur.sum + act, cur.n + 1);
        }

        Line($"{"группа",-12} | {"средняя активация",18} | мышц");
        Line("-------------|--------------------|-------");
        foreach (var kv in groups)
            Line($"  {kv.Key,-11} | {kv.Value.sum / Mathf.Max(1, kv.Value.n),17:F2} | {kv.Value.n}");

        Line("");
        Line("=== КОНКРЕТНО СПИНА / ШЕЯ / ГОЛОВА ===");
        foreach (var n in new[] { "Spine", "Chest", "Neck", "Head" })
        {
            var t = Find(rig, n);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            string g = RoxyMuscles.GroupOf(n) ?? "?";
            float maxF = RoxyMuscles.ForceFor(g);
            float curF = j.slerpDrive.maximumForce;
            float act = maxF > 1f ? Mathf.Clamp01(curF / maxF) : 0f;
            Line($"  {n,-8}: spring={j.slerpDrive.positionSpring,7:F0} " +
                 $"force={curF,6:F0}/{maxF:F0}  активация={act:F2}");
        }
        Line("");

        // ============ ВЕС ============
        Line("================ 3. ВЕС НА НОГАХ ================");
        Line("");
        skin.Sense();
        float wl = skin.weightLeft, wr = skin.weightRight;
        float sum = wl + wr;
        if (sum > 1f)
        {
            Line($"  левая:  {100f * wl / sum:F1}%");
            Line($"  правая: {100f * wr / sum:F1}%");
            Line($"  ПЕРЕКОС: {Mathf.Abs(100f * wl / sum - 50f):F1}% от идеала");
        }
        else Line("  контакта нет");
        Line("");

        // ============ ВЫВОД ============
        Line("================ 4. ВЫВОД ================");
        Line("");

        float pelvisTilt = pelvis != null && chest != null
            ? Mathf.Atan2((chest.position - pelvis.position).x,
                          Mathf.Abs((chest.position - pelvis.position).y) + 1e-6f) * Mathf.Rad2Deg : 0f;
        float headShift = head != null && pelvis != null ? (head.position.x - pelvis.position.x) * 100f : 0f;

        Line($"  крен таз→грудь вбок: {pelvisTilt:F1}°");
        Line($"  сдвиг головы от таза вбок: {headShift:F1} см");
        Line("");
        if (Mathf.Abs(pelvisTilt) > 3f)
            Line($"  ЕСТЬ КРЕН ВБОК: {Mathf.Abs(pelvisTilt):F1}° ({(pelvisTilt > 0 ? "ВЛЕВО" : "вправо")})");
        else
            Line("  крена вбок нет (<3°)");
        Line("");
        Line("  Тренер считал fUpright = exp(-(avgTiltAbs/3)^2), где");
        Line("  avgTiltAbs = |вперёд| + |вбок|. Наклон вбок и вперёд");
        Line("  ВЗАИМОЗАМЕНЯЕМЫ: сеть могла крениться вбок и получать ту же награду.");

        Finish();
    }

    static Transform Find(RagdollRig rig, string name)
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